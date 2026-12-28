using System;
using System.Drawing;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using Translumo.Infrastructure;
using Translumo.Utils;

namespace Translumo
{
    /// <summary>
    /// Shows translations of a region while it is translated continuously. The last one is highlighted.
    /// It never takes the focus, because the user keeps playing or watching
    /// </summary>
    public partial class ContinuousTranslationWindow : Window
    {
        private const int MAX_TEXTS = 50;
        private const double GAP = 8;
        private const double MIN_WIDTH = 320;
        private const double MAX_WIDTH = 900;
        private const double MAX_HEIGHT = 240;
        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_NOACTIVATE = 0x08000000;

        private readonly Rectangle _capturedArea;
        private readonly double _textSize;

        // In device independent units
        private Rect _workArea = Rect.Empty;
        private Rect _targetArea;
        private bool _isMovedByUser;

        /// <param name="capturedArea">Captured area in device pixels</param>
        public ContinuousTranslationWindow(Rectangle capturedArea, double fontSize)
        {
            InitializeComponent();

            _capturedArea = capturedArea;
            _textSize = fontSize;
        }

        public void AddText(string text, TextTypes textType)
        {
            // The window itself shows that translation is running
            if (textType == TextTypes.Info || string.IsNullOrWhiteSpace(text))
            {
                return;
            }

            var last = Texts.Children.OfType<TextBlock>().LastOrDefault();
            var isError = textType == TextTypes.Error;
            if (last != null)
            {
                // The same error can be raised for every new text
                if (isError && last.Text == text)
                {
                    return;
                }

                last.SetResourceReference(TextBlock.ForegroundProperty, "Ui.MutedTextBrush");
            }

            var block = new TextBlock()
            {
                Text = text,
                TextWrapping = TextWrapping.Wrap,
                FontSize = _textSize,
                LineHeight = Math.Round(_textSize * 1.45),
                Margin = new Thickness(0, last == null ? 0 : 6, 0, 0)
            };
            block.SetResourceReference(TextBlock.ForegroundProperty, isError ? "Ui.ErrorBrush" : "Ui.TextBrush");
            Texts.Children.Add(block);
            if (Texts.Children.Count > MAX_TEXTS)
            {
                Texts.Children.RemoveAt(0);
            }

            WaitingText.Visibility = Visibility.Collapsed;
            Scroll.ScrollToEnd();
        }

        public void ClearTexts()
        {
            Texts.Children.Clear();
            WaitingText.Visibility = Visibility.Visible;
        }

        private void Window_OnSourceInitialized(object sender, EventArgs e)
        {
            var handle = new WindowInteropHelper(this).Handle;
            Win32Interfaces.SetWindowLong(handle, GWL_EXSTYLE, Win32Interfaces.GetWindowLong(handle, GWL_EXSTYLE) | WS_EX_NOACTIVATE);
            // The user can move the window over the captured area
            MonitorHelper.ExcludeFromCapture(this);

            var toDevice = PresentationSource.FromVisual(this).CompositionTarget.TransformToDevice;

            Rect ToUnits(Rectangle rect) => new Rect(
                rect.X / toDevice.M11, rect.Y / toDevice.M22, rect.Width / toDevice.M11, rect.Height / toDevice.M22);

            _workArea = ToUnits(MonitorHelper.GetWorkArea(_capturedArea));
            _targetArea = ToUnits(_capturedArea);

            // The width is constant, otherwise the window would jump with every text
            var maxWidth = Math.Min(MAX_WIDTH, _workArea.Width - 2 * GAP);
            Card.Width = Math.Clamp(_targetArea.Width, Math.Min(MIN_WIDTH, maxWidth), maxWidth);
            Card.MaxHeight = MAX_HEIGHT;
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

        private void Close_OnClick(object sender, RoutedEventArgs e) => Close();
    }
}
