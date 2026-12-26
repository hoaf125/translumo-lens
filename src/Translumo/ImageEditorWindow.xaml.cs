using System;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using MaterialDesignThemes.Wpf;
using Microsoft.Win32;
using Translumo.Controls;
using Translumo.Utils;
using Color = System.Windows.Media.Color;

namespace Translumo
{
    /// <summary>
    /// Lets the user draw on a captured image, then copy or save it
    /// </summary>
    public partial class ImageEditorWindow : Window
    {
        private const double MAX_WORK_AREA_RATIO = 0.95;
        private const int COPY_RESULT_DELAY_MS = 1500;

        private static readonly Color[] ColorSamples =
        {
            Color.FromRgb(0xFF, 0x00, 0x00), Color.FromRgb(0xFF, 0x8C, 0x00), Color.FromRgb(0xFF, 0xD6, 0x00),
            Color.FromRgb(0x1D, 0xB9, 0x54), Color.FromRgb(0x00, 0xB8, 0xD9), Color.FromRgb(0x1E, 0x6B, 0xFF),
            Color.FromRgb(0x8E, 0x44, 0xEC), Color.FromRgb(0xFF, 0x3D, 0xA5), Color.FromRgb(0x00, 0x00, 0x00),
            Color.FromRgb(0x80, 0x80, 0x80), Color.FromRgb(0xFF, 0xFF, 0xFF)
        };

        // The next image is opened with the same tool and color
        private static ImageEditorTool _lastTool = ImageEditorTool.Arrow;
        private static Color _lastColor = ColorSamples[0];

        // In device independent units
        private readonly Rect _workArea;

        /// <param name="image">Frozen image</param>
        /// <param name="capturedArea">Captured area in device pixels</param>
        public ImageEditorWindow(BitmapSource image, Rectangle capturedArea)
        {
            InitializeComponent();

            // The window opens in the size of the image, but not bigger than the monitor
            var dpi = VisualTreeHelper.GetDpi(this);
            var workArea = MonitorHelper.GetWorkArea(capturedArea);
            _workArea = new Rect(workArea.X / dpi.DpiScaleX, workArea.Y / dpi.DpiScaleY, workArea.Width / dpi.DpiScaleX, workArea.Height / dpi.DpiScaleY);
            MaxWidth = _workArea.Width * MAX_WORK_AREA_RATIO;
            MaxHeight = _workArea.Height * MAX_WORK_AREA_RATIO;

            Canvas.Image = image;
            foreach (var color in ColorSamples)
            {
                Colors.Children.Add(new Button()
                {
                    Background = new SolidColorBrush(color),
                    Style = (Style)Resources["ColorButton"]
                });
            }

            SetColor(_lastColor);
            Tools.Children.OfType<RadioButton>().First(button => _lastTool.Equals(button.Tag)).IsChecked = true;
        }

        private void SetColor(Color color)
        {
            Canvas.Color = _lastColor = color;
            ColorSample.Fill = new SolidColorBrush(color);
        }

        private void Window_OnLoaded(object sender, RoutedEventArgs e)
        {
            // Now the user can change the size freely
            SizeToContent = SizeToContent.Manual;
            MaxWidth = MaxHeight = double.PositiveInfinity;
            Left = _workArea.X + (_workArea.Width - ActualWidth) / 2;
            Top = _workArea.Y + (_workArea.Height - ActualHeight) / 2;
        }

        private void Window_OnKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Escape)
            {
                return;
            }

            if (Canvas.IsDrawing)
            {
                Canvas.CancelDrawing();
            }
            else
            {
                Close();
            }
        }

        private void Window_OnClosing(object sender, CancelEventArgs e)
        {
            if (Canvas.HasChanges)
            {
                e.Cancel = MessageBox.Show(this, LocalizationManager.GetValue("Str.Editor.CloseQuestion"), Title,
                    MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes;
            }
        }

        private void Tool_OnChecked(object sender, RoutedEventArgs e)
        {
            Canvas.Tool = _lastTool = (ImageEditorTool)((RadioButton)e.OriginalSource).Tag;
        }

        private void Color_OnClick(object sender, RoutedEventArgs e)
        {
            ColorPicker.Color = Canvas.Color;
            ColorPopup.IsOpen = true;
        }

        private void ColorSample_OnClick(object sender, RoutedEventArgs e)
        {
            SetColor(((SolidColorBrush)((Button)e.OriginalSource).Background).Color);
            ColorPopup.IsOpen = false;
        }

        private void ColorPicker_OnColorChanged(object sender, RoutedPropertyChangedEventArgs<Color> e)
        {
            if (ColorPopup.IsOpen)
            {
                SetColor(e.NewValue);
            }
        }

        // Buttons ask it for the first time when the canvas isn't created yet
        private void Undo_OnCanExecute(object sender, CanExecuteRoutedEventArgs e) => e.CanExecute = Canvas?.CanUndo == true;

        private void Undo_OnExecuted(object sender, ExecutedRoutedEventArgs e) => Canvas.Undo();

        private void Redo_OnCanExecute(object sender, CanExecuteRoutedEventArgs e) => e.CanExecute = Canvas?.CanRedo == true;

        private void Redo_OnExecuted(object sender, ExecutedRoutedEventArgs e) => Canvas.Redo();

        private async void Copy_OnExecuted(object sender, ExecutedRoutedEventArgs e)
        {
            try
            {
                await Canvas.Render().CopyToClipboardAsync();
                Canvas.MarkAsKept();
                CopyIcon.Kind = PackIconKind.Check;
            }
            catch (ExternalException)
            {
                // Clipboard is locked by another app
                CopyIcon.Kind = PackIconKind.AlertCircleOutline;
            }

            await Task.Delay(COPY_RESULT_DELAY_MS);
            CopyIcon.Kind = PackIconKind.ContentCopy;
        }

        private void Save_OnExecuted(object sender, ExecutedRoutedEventArgs e)
        {
            var dialog = new SaveFileDialog()
            {
                DefaultExt = ".png",
                FileName = $"Translumo_{DateTime.Now:yyyyMMdd_HHmmss}.png",
                Filter = "PNG|*.png"
            };
            if (dialog.ShowDialog(this) != true)
            {
                return;
            }

            try
            {
                Canvas.Render().SaveAsPng(dialog.FileName);
                Canvas.MarkAsKept();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                MessageBox.Show(this, string.Format(LocalizationManager.GetValue("Str.Editor.SaveFailed"), ex.Message), Title,
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}
