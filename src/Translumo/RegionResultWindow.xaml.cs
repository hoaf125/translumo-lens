using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using MaterialDesignThemes.Wpf;
using Translumo.Utils;

namespace Translumo
{
    /// <summary>
    /// Shows recognized text of a region with its translation until the user closes it
    /// </summary>
    public partial class RegionResultWindow : Window, ICaptureResultWindow
    {
        private const double GAP = 8;
        private const double MIN_WIDTH = 320;
        private const double MAX_WIDTH = 900;
        private const double MAX_HEIGHT_RATIO = 0.8;
        private const int COPY_RESULT_DELAY_MS = 1500;

        private readonly Rectangle _capturedArea;

        // In device independent units
        private Rect _workArea = Rect.Empty;
        private Rect _targetArea;
        private bool _isMovedByUser;
        private bool _isTranslating = true;

        /// <summary>
        /// The user asks to translate the edited original text
        /// </summary>
        public event Action<string> TranslationRequested;

        /// <param name="capturedArea">Captured area in device pixels</param>
        public RegionResultWindow(Rectangle capturedArea, double fontSize)
        {
            InitializeComponent();

            _capturedArea = capturedArea;
            foreach (var textBox in new[] { OriginalText, TranslationText })
            {
                textBox.FontSize = fontSize;
                TextBlock.SetLineHeight(textBox, Math.Round(fontSize * 1.45));
            }
        }

        public void ShowOriginal(string text)
        {
            OriginalText.Text = text;
            OriginalHeader.Visibility = OriginalPanel.Visibility = Visibility.Visible;
        }

        public void ShowProgress()
        {
            _isTranslating = true;
            UpdateTranslateAgainButton();
            TranslationHeader.Visibility = TranslationText.Visibility = Visibility.Collapsed;
            ProgressPanel.Visibility = Visibility.Visible;
        }

        public void ShowTranslation(string text)
        {
            TranslationText.SetResourceReference(ForegroundProperty, "Ui.TextBrush");
            TranslationHeader.Visibility = Visibility.Visible;
            ShowText(text);
        }

        public void ShowError(string message)
        {
            TranslationText.SetResourceReference(ForegroundProperty, "Ui.ErrorBrush");
            ShowText(message);
        }

        private void ShowText(string text)
        {
            TranslationText.Text = text;
            ProgressPanel.Visibility = Visibility.Collapsed;
            TranslationText.Visibility = Visibility.Visible;
            _isTranslating = false;
            UpdateTranslateAgainButton();
        }

        private void UpdateTranslateAgainButton()
        {
            TranslateAgainButton.IsEnabled = !_isTranslating && !string.IsNullOrWhiteSpace(OriginalText.Text);
        }

        private void RequestTranslation()
        {
            if (TranslateAgainButton.IsEnabled)
            {
                TranslationRequested?.Invoke(OriginalText.Text.Trim());
            }
        }

        private void Window_OnSourceInitialized(object sender, EventArgs e)
        {
            var toDevice = PresentationSource.FromVisual(this).CompositionTarget.TransformToDevice;

            Rect ToUnits(Rectangle rect) => new Rect(
                rect.X / toDevice.M11, rect.Y / toDevice.M22, rect.Width / toDevice.M11, rect.Height / toDevice.M22);

            _workArea = ToUnits(MonitorHelper.GetWorkArea(_capturedArea));
            _targetArea = ToUnits(_capturedArea);

            var maxWidth = Math.Min(MAX_WIDTH, _workArea.Width - 2 * GAP);
            Card.MinWidth = Math.Min(MIN_WIDTH, maxWidth);
            Card.MaxWidth = Math.Clamp(_targetArea.Width, Card.MinWidth, maxWidth);
            Card.MaxHeight = _workArea.Height * MAX_HEIGHT_RATIO;
            Place(RenderSize);
        }

        private void Window_OnSizeChanged(object sender, SizeChangedEventArgs e)
        {
            Place(e.NewSize);
        }

        private void Place(System.Windows.Size size)
        {
            if (_workArea.IsEmpty || _isMovedByUser || size.Width == 0)
            {
                return;
            }

            // The window is bigger than the card, because it has space for the shadow
            var margin = Card.Margin;
            var cardSize = new System.Windows.Size(Math.Max(0, size.Width - margin.Left - margin.Right), Math.Max(0, size.Height - margin.Top - margin.Bottom));
            var position = MonitorHelper.GetPositionNextTo(_targetArea, _workArea, cardSize, GAP);
            Left = position.X - margin.Left;
            Top = position.Y - margin.Top;
        }

        private void Card_OnMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            _isMovedByUser = true;
            DragMove();
        }

        private void Scroll_OnPreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            // Text boxes would take the wheel for themselves
            Scroll.ScrollToVerticalOffset(Scroll.VerticalOffset - e.Delta);
            e.Handled = true;
        }

        private void Window_OnKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                Close();
            }
        }

        private void OriginalText_OnTextChanged(object sender, TextChangedEventArgs e) => UpdateTranslateAgainButton();

        private void OriginalText_OnPreviewKeyDown(object sender, KeyEventArgs e)
        {
            // Shift+Enter adds a line
            if (e.Key == Key.Enter && Keyboard.Modifiers != ModifierKeys.Shift)
            {
                RequestTranslation();
                e.Handled = true;
            }
        }

        private void TranslateAgain_OnClick(object sender, RoutedEventArgs e) => RequestTranslation();

        private void Close_OnClick(object sender, RoutedEventArgs e) => Close();

        private void CopyOriginal_OnClick(object sender, RoutedEventArgs e) => _ = CopyAsync(OriginalText.Text, CopyOriginalButton);

        private void CopyTranslation_OnClick(object sender, RoutedEventArgs e) => _ = CopyAsync(TranslationText.Text, CopyTranslationButton);

        private static async Task CopyAsync(string text, Button button)
        {
            var icon = (PackIcon)button.Content;
            try
            {
                Clipboard.SetDataObject(text, true);
                icon.Kind = PackIconKind.Check;
            }
            catch (ExternalException)
            {
                // Clipboard is locked by another app
                icon.Kind = PackIconKind.AlertCircleOutline;
            }

            await Task.Delay(COPY_RESULT_DELAY_MS);
            icon.Kind = PackIconKind.ContentCopy;
        }
    }
}
