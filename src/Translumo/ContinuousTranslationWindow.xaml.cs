using System;
using System.Drawing;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using Translumo.Controls;
using Translumo.Infrastructure;
using Translumo.Utils;

namespace Translumo
{
    /// <summary>
    /// Shows translations of a region while it is translated continuously. The last one is highlighted.
    /// It takes the focus only when the user clicks the text to select it, because otherwise the user keeps playing or watching
    /// </summary>
    public partial class ContinuousTranslationWindow : Window
    {
        private const int MAX_TEXTS = 50;
        private const double GAP = 8;
        private const double MIN_WIDTH = 320;
        private const double MAX_WIDTH = 900;
        private const double MAX_HEIGHT = 264;
        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_NOACTIVATE = 0x08000000;

        private Rectangle _capturedArea;
        private readonly double _textSize;

        // In device independent units
        private Rect _workArea = Rect.Empty;
        private Rect _targetArea;
        private bool _isMovedByUser;
        private string _lastText;
        private readonly CursorTracker _cursorTracker = new CursorTracker();
        private Rectangle _moveStartBounds;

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

            var blocks = Texts.Document.Blocks;
            var isError = textType == TextTypes.Error;
            // The same error can be raised for every new text
            if (isError && blocks.Count > 0 && text == _lastText)
            {
                return;
            }

            blocks.LastBlock?.SetResourceReference(TextElement.ForegroundProperty, "Ui.MutedTextBrush");
            var paragraph = new Paragraph(new Run(text))
            {
                FontSize = _textSize,
                LineHeight = Math.Round(_textSize * 1.45),
                Margin = new Thickness(0, blocks.Count == 0 ? 0 : 6, 0, 0)
            };
            paragraph.SetResourceReference(TextElement.ForegroundProperty, isError ? "Ui.ErrorBrush" : "Ui.TextBrush");
            blocks.Add(paragraph);
            _lastText = text;
            if (blocks.Count > MAX_TEXTS)
            {
                blocks.Remove(blocks.FirstBlock);
            }

            WaitingText.Visibility = Visibility.Collapsed;
            Texts.Visibility = Visibility.Visible;
            CopyButton.IsEnabled = true;
            ScrollToLast();
        }

        /// <summary>
        /// Follows the captured area, unless the user has already chosen another place for the window
        /// </summary>
        public void SetCapturedArea(Rectangle capturedArea)
        {
            _capturedArea = capturedArea;
            UpdateAreas();
            Place(RenderSize);
        }

        public void ClearTexts()
        {
            Texts.Document.Blocks.Clear();
            Texts.Visibility = Visibility.Collapsed;
            WaitingText.Visibility = Visibility.Visible;
            CopyButton.IsEnabled = false;
        }

        private void Window_OnSourceInitialized(object sender, EventArgs e)
        {
            SetCanActivate(false);
            // The user can move the window over the captured area
            MonitorHelper.ExcludeFromCapture(this);

            UpdateAreas();
            // The width is constant, otherwise the window would jump with every text
            var maxWidth = Math.Min(MAX_WIDTH, _workArea.Width - 2 * GAP);
            Card.Width = Math.Clamp(_targetArea.Width, Math.Min(MIN_WIDTH, maxWidth), maxWidth);
            Card.MaxHeight = MAX_HEIGHT;
            Place(RenderSize);
        }

        private void SetCanActivate(bool canActivate)
        {
            var handle = new WindowInteropHelper(this).Handle;
            var style = Win32Interfaces.GetWindowLong(handle, GWL_EXSTYLE);
            Win32Interfaces.SetWindowLong(handle, GWL_EXSTYLE, canActivate ? style & ~WS_EX_NOACTIVATE : style | WS_EX_NOACTIVATE);
        }

        private void Texts_OnPreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            // Without the focus Ctrl+C would go to the game or video
            SetCanActivate(true);
            Activate();
        }

        private void Window_OnDeactivated(object sender, EventArgs e) => SetCanActivate(false);

        private void Window_OnKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                Close();
            }
        }

        private void Copy_OnClick(object sender, RoutedEventArgs e) => _ = ClipboardHelper.CopyAsync(GetSelectedOrAllText(), CopyButton);

        private string GetSelectedOrAllText()
        {
            var range = Texts.Selection.IsEmpty ? new TextRange(Texts.Document.ContentStart, Texts.Document.ContentEnd) : Texts.Selection;

            return range.Text.Trim();
        }

        private void UpdateAreas()
        {
            var toDevice = PresentationSource.FromVisual(this).CompositionTarget.TransformToDevice;

            Rect ToUnits(Rectangle rect) => new Rect(
                rect.X / toDevice.M11, rect.Y / toDevice.M22, rect.Width / toDevice.M11, rect.Height / toDevice.M22);

            _workArea = ToUnits(MonitorHelper.GetWorkArea(_capturedArea));
            _targetArea = ToUnits(_capturedArea);
        }

        private void Window_OnSizeChanged(object sender, SizeChangedEventArgs e)
        {
            Place(e.NewSize);
            // The last text must stay visible when the window gets smaller
            ScrollToLast();
        }

        private void ScrollToLast()
        {
            // Selected text must not move away from the user
            if (Texts.Selection.IsEmpty)
            {
                Texts.ScrollToEnd();
            }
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

        private void ResizeHandles_OnResizeStarted(object sender, EventArgs e)
        {
            _isMovedByUser = true;
            // The card fills the window from now on
            Card.Width = double.NaN;
            Card.MinWidth = 0;
            Card.MaxWidth = Card.MaxHeight = double.PositiveInfinity;
        }

        private void Card_OnMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            // DragMove can't be used: Windows shows a window that can't be activated at the new place only after the button is released
            if (Card.CaptureMouse())
            {
                _moveStartBounds = MonitorHelper.GetBounds(this);
                _cursorTracker.Start(Move);
            }
        }

        private void Move(int offsetX, int offsetY)
        {
            _isMovedByUser = true;
            // A new text can change the size meanwhile
            var size = MonitorHelper.GetBounds(this).Size;
            MonitorHelper.SetBounds(this, new Rectangle(new System.Drawing.Point(_moveStartBounds.X + offsetX, _moveStartBounds.Y + offsetY), size));
        }

        private void Card_OnMouseLeftButtonUp(object sender, MouseButtonEventArgs e) => Card.ReleaseMouseCapture();

        private void Card_OnLostMouseCapture(object sender, MouseEventArgs e) => _cursorTracker.Stop();

        private void Close_OnClick(object sender, RoutedEventArgs e) => Close();
    }
}
