using System;
using System.Drawing;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Translumo.Utils;

namespace Translumo
{
    /// <summary>
    /// Shows translation progress and then its result, closes on click at any place of the screen
    /// </summary>
    public partial class TranslationPopupWindow : Window, ICaptureResultWindow
    {
        private const double GAP = 8;
        private const double MIN_WIDTH = 280;
        private const double MAX_WIDTH = 900;
        private const double MAX_HEIGHT_RATIO = 0.8;

        private readonly Rectangle _capturedArea;
        private readonly bool _isWholeScreen;

        // In device independent units, relative to the window
        private Rect _workArea = Rect.Empty;
        private Rect _targetArea;

        /// <param name="capturedArea">Captured area in device pixels</param>
        public TranslationPopupWindow(Rectangle capturedArea, bool isWholeScreen, double fontSize)
        {
            InitializeComponent();

            _capturedArea = capturedArea;
            _isWholeScreen = isWholeScreen;
            ResultText.FontSize = fontSize;
            ResultText.LineHeight = Math.Round(fontSize * 1.45);
        }

        public void ShowOriginal(string text)
        {
            // Only the translation is shown
        }

        public void ShowTranslation(string text)
        {
            ResultText.Text = text;
            ProgressPanel.Visibility = Visibility.Collapsed;
            ResultPanel.Visibility = Visibility.Visible;
        }

        public void ShowError(string message)
        {
            ResultText.SetResourceReference(TextBlock.ForegroundProperty, "Ui.ErrorBrush");
            ShowTranslation(message);
        }

        private void Window_OnSourceInitialized(object sender, EventArgs e)
        {
            var toDevice = PresentationSource.FromVisual(this).CompositionTarget.TransformToDevice;
            var origin = toDevice.Transform(new System.Windows.Point(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop));
            var size = toDevice.Transform(new System.Windows.Point(SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight));
            var screen = new Rectangle((int)Math.Round(origin.X), (int)Math.Round(origin.Y), (int)Math.Round(size.X), (int)Math.Round(size.Y));

            Rect ToLocal(Rectangle rect) => new Rect(
                (rect.X - screen.X) / toDevice.M11, (rect.Y - screen.Y) / toDevice.M22, rect.Width / toDevice.M11, rect.Height / toDevice.M22);

            _workArea = ToLocal(MonitorHelper.GetWorkArea(_capturedArea));
            _targetArea = ToLocal(_capturedArea);

            var maxWidth = Math.Min(MAX_WIDTH, _workArea.Width - 2 * GAP);
            Card.MaxWidth = _isWholeScreen ? maxWidth : Math.Clamp(_targetArea.Width, Math.Min(MIN_WIDTH, maxWidth), maxWidth);
            Card.MaxHeight = _workArea.Height * MAX_HEIGHT_RATIO;

            MonitorHelper.SetBounds(this, screen);
            // The first layout has been already done without known areas
            PlaceCard(Card.RenderSize);
        }

        private void Card_OnSizeChanged(object sender, SizeChangedEventArgs e)
        {
            PlaceCard(e.NewSize);
        }

        private void PlaceCard(System.Windows.Size size)
        {
            if (_workArea.IsEmpty || size.Width == 0)
            {
                return;
            }

            var position = _isWholeScreen
                ? new System.Windows.Point(
                    Math.Max(_workArea.X + GAP, _workArea.X + (_workArea.Width - size.Width) / 2),
                    Math.Max(_workArea.Y + GAP, _workArea.Y + (_workArea.Height - size.Height) / 2))
                : MonitorHelper.GetPositionNextTo(_targetArea, _workArea, size, GAP);
            Canvas.SetLeft(Card, position.X);
            Canvas.SetTop(Card, position.Y);
            Card.Visibility = Visibility.Visible;
        }

        private void Window_OnPreviewMouseDown(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            Close();
        }

        private void Window_OnPreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                Close();
            }
        }
    }
}
