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
    public partial class TranslationPopupWindow : Window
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

        public void ShowResult(string text)
        {
            ResultText.Text = text;
            ProgressPanel.Visibility = Visibility.Collapsed;
            ResultPanel.Visibility = Visibility.Visible;
        }

        public void ShowError(string message)
        {
            ResultText.SetResourceReference(TextBlock.ForegroundProperty, "Ui.ErrorBrush");
            ShowResult(message);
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

            double left, top;
            if (_isWholeScreen)
            {
                left = _workArea.X + (_workArea.Width - size.Width) / 2;
                top = _workArea.Y + (_workArea.Height - size.Height) / 2;
            }
            else
            {
                left = _targetArea.X;
                top = _targetArea.Bottom + GAP;
                if (top + size.Height > _workArea.Bottom - GAP && _targetArea.Y - GAP - size.Height >= _workArea.Y + GAP)
                {
                    top = _targetArea.Y - GAP - size.Height;
                }
            }

            // If there is no room next to the captured area, the card covers it
            Canvas.SetLeft(Card, Math.Max(_workArea.X + GAP, Math.Min(left, _workArea.Right - GAP - size.Width)));
            Canvas.SetTop(Card, Math.Max(_workArea.Y + GAP, Math.Min(top, _workArea.Bottom - GAP - size.Height)));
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
