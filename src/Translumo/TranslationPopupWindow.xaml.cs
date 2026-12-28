using System;
using System.Drawing;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Translumo.Utils;

namespace Translumo
{
    /// <summary>
    /// Shows translation progress and then its result, closes on click at any place of the screen except for the result, which can be selected, copied and resized
    /// </summary>
    public partial class TranslationPopupWindow : Window, ICaptureResultWindow
    {
        private const double GAP = 8;
        private const double MIN_WIDTH = 280;
        private const double MAX_WIDTH = 900;
        private const double MAX_HEIGHT_RATIO = 0.8;

        private readonly Rectangle _capturedArea;

        // In device independent units, relative to the window
        private Rect _workArea = Rect.Empty;
        private Rect _targetArea;
        private bool _isResizedByUser;

        /// <param name="capturedArea">Captured area in device pixels</param>
        public TranslationPopupWindow(Rectangle capturedArea, double fontSize)
        {
            InitializeComponent();

            _capturedArea = capturedArea;
            Handles.Target = CardHost;
            ResultText.FontSize = fontSize;
            TextBlock.SetLineHeight(ResultText, Math.Round(fontSize * 1.45));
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
            Handles.Visibility = Visibility.Visible;
        }

        public void ShowError(string message)
        {
            ResultText.SetResourceReference(ForegroundProperty, "Ui.ErrorBrush");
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
            Card.MaxWidth = Math.Clamp(_targetArea.Width, Math.Min(MIN_WIDTH, maxWidth), maxWidth);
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
            if (_workArea.IsEmpty || _isResizedByUser || size.Width == 0)
            {
                return;
            }

            var position = MonitorHelper.GetPositionNextTo(_targetArea, _workArea, size, GAP);
            Canvas.SetLeft(CardHost, position.X);
            Canvas.SetTop(CardHost, position.Y);
            Card.Visibility = Visibility.Visible;
        }

        private void Handles_OnResizeStarted(object sender, EventArgs e)
        {
            _isResizedByUser = true;
            Card.MaxWidth = Card.MaxHeight = double.PositiveInfinity;
        }

        private void Window_OnPreviewMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (ResultPanel.IsVisible && CardHost.IsMouseOver)
            {
                return;
            }

            e.Handled = true;
            Close();
        }

        private void ResultPanel_OnPreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            // The text box would take the wheel for itself
            ResultPanel.ScrollToVerticalOffset(ResultPanel.VerticalOffset - e.Delta);
            e.Handled = true;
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
