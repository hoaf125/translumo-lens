using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Translumo.Utils;
using Brush = System.Windows.Media.Brush;
using Color = System.Windows.Media.Color;

namespace Translumo.Controls
{
    /// <summary>
    /// Invisible handles over the edges and corners of a card that fills a borderless window except for its margin.
    /// Has to be placed over the card with the same margin
    /// </summary>
    public class ResizeHandles : Grid
    {
        private const double THICKNESS = 8;
        private const double CORNER_SIZE = 14;

        // Clicks go through completely transparent pixels of a window
        private static readonly Brush HandleBrush = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0));

        private readonly CursorTracker _cursorTracker = new CursorTracker();
        private Rectangle _startBounds;
        private bool _isResized;

        public double MinCardWidth { get; set; } = 220;
        public double MinCardHeight { get; set; } = 80;

        /// <summary>
        /// Element of a canvas that is resized instead of the window. The canvas has to fill the window
        /// </summary>
        public FrameworkElement Target { get; set; }

        /// <summary>
        /// Edges move the window, only corners resize it. For windows that have nothing inside to drag
        /// </summary>
        public bool MoveByEdges
        {
            get => _moveByEdges;
            set
            {
                _moveByEdges = value;
                foreach (var (handle, resizeCursor) in _edgeHandles)
                {
                    handle.Cursor = value ? Cursors.SizeAll : resizeCursor;
                }
            }
        }

        private readonly List<(Thumb handle, Cursor resizeCursor)> _edgeHandles = new List<(Thumb handle, Cursor resizeCursor)>();
        private bool _moveByEdges;

        /// <summary>
        /// The user starts changing the size, so the window must stop sizing and placing itself
        /// </summary>
        public event EventHandler ResizeStarted;

        /// <summary>
        /// The user has moved or resized the window and released the mouse
        /// </summary>
        public event EventHandler BoundsChanged;

        public ResizeHandles()
        {
            AddHandle(-1, 0, Cursors.SizeWE);
            AddHandle(1, 0, Cursors.SizeWE);
            AddHandle(0, -1, Cursors.SizeNS);
            AddHandle(0, 1, Cursors.SizeNS);
            AddHandle(-1, -1, Cursors.SizeNWSE);
            AddHandle(1, 1, Cursors.SizeNWSE);
            AddHandle(1, -1, Cursors.SizeNESW);
            AddHandle(-1, 1, Cursors.SizeNESW);
        }

        /// <param name="horizontal">-1 moves the left edge, 1 the right one, 0 none of them</param>
        /// <param name="vertical">-1 moves the top edge, 1 the bottom one, 0 none of them</param>
        internal static Rectangle GetBounds(Rectangle start, int horizontal, int vertical, int offsetX, int offsetY, System.Drawing.Size minSize)
        {
            var width = Math.Max(minSize.Width, start.Width + horizontal * offsetX);
            var height = Math.Max(minSize.Height, start.Height + vertical * offsetY);

            // The opposite edge stays where it is
            return new Rectangle(
                horizontal < 0 ? start.Right - width : start.X,
                vertical < 0 ? start.Bottom - height : start.Y,
                width, height);
        }

        private void AddHandle(int horizontal, int vertical, Cursor cursor)
        {
            var isCorner = horizontal != 0 && vertical != 0;
            var size = isCorner ? CORNER_SIZE : THICKNESS;
            var content = new FrameworkElementFactory(typeof(Border));
            content.SetValue(Border.BackgroundProperty, HandleBrush);
            var handle = new Thumb()
            {
                Cursor = cursor,
                Template = new ControlTemplate(typeof(Thumb)) { VisualTree = content },
                HorizontalAlignment = GetAlignment<HorizontalAlignment>(horizontal),
                VerticalAlignment = GetAlignment<VerticalAlignment>(vertical),
                Width = horizontal == 0 ? double.NaN : size,
                Height = vertical == 0 ? double.NaN : size,
                // Half of the handle is outside of the card
                Margin = new Thickness(
                    horizontal < 0 ? -THICKNESS / 2 : 0, vertical < 0 ? -THICKNESS / 2 : 0,
                    horizontal > 0 ? -THICKNESS / 2 : 0, vertical > 0 ? -THICKNESS / 2 : 0)
            };
            handle.DragStarted += (_, _) =>
            {
                _startBounds = GetCurrentBounds();
                _isResized = false;
                _cursorTracker.Start((offsetX, offsetY) => Drag(horizontal, vertical, offsetX, offsetY));
            };
            handle.DragCompleted += (_, _) =>
            {
                _cursorTracker.Stop();
                if (_isResized)
                {
                    BoundsChanged?.Invoke(this, EventArgs.Empty);
                }
            };
            if (!isCorner)
            {
                _edgeHandles.Add((handle, cursor));
            }

            Children.Add(handle);
        }

        private void Drag(int horizontal, int vertical, int offsetX, int offsetY)
        {
            var window = Window.GetWindow(this);
            var source = PresentationSource.FromVisual(this);
            if (window == null || source == null)
            {
                // Closed while being dragged
                return;
            }

            if (!_isResized)
            {
                if (offsetX == 0 && offsetY == 0)
                {
                    return;
                }

                _isResized = true;
                ResizeStarted?.Invoke(this, EventArgs.Empty);
                if (Target == null)
                {
                    window.SizeToContent = SizeToContent.Manual;
                }
            }

            if (MoveByEdges && (horizontal == 0 || vertical == 0))
            {
                SetCurrentBounds(new Rectangle(_startBounds.X + offsetX, _startBounds.Y + offsetY, _startBounds.Width, _startBounds.Height));
                return;
            }

            var toDevice = source.CompositionTarget.TransformToDevice;
            var minSize = new System.Drawing.Size(
                (int)Math.Round((MinCardWidth + Margin.Left + Margin.Right) * toDevice.M11),
                (int)Math.Round((MinCardHeight + Margin.Top + Margin.Bottom) * toDevice.M22));
            SetCurrentBounds(GetBounds(_startBounds, horizontal, vertical, offsetX, offsetY, minSize));
        }

        // In device pixels, relative to the window if there is a target
        private Rectangle GetCurrentBounds()
        {
            if (Target == null)
            {
                return MonitorHelper.GetBounds(Window.GetWindow(this));
            }

            var toDevice = PresentationSource.FromVisual(this).CompositionTarget.TransformToDevice;

            return new Rectangle(
                (int)Math.Round(Canvas.GetLeft(Target) * toDevice.M11), (int)Math.Round(Canvas.GetTop(Target) * toDevice.M22),
                (int)Math.Round(Target.ActualWidth * toDevice.M11), (int)Math.Round(Target.ActualHeight * toDevice.M22));
        }

        private void SetCurrentBounds(Rectangle bounds)
        {
            if (Target == null)
            {
                MonitorHelper.SetBounds(Window.GetWindow(this), bounds);
                return;
            }

            var toDevice = PresentationSource.FromVisual(this).CompositionTarget.TransformToDevice;
            Canvas.SetLeft(Target, bounds.X / toDevice.M11);
            Canvas.SetTop(Target, bounds.Y / toDevice.M22);
            Target.Width = bounds.Width / toDevice.M11;
            Target.Height = bounds.Height / toDevice.M22;
        }

        // Both enums have the same order: start, center, end, stretch
        private static TAlignment GetAlignment<TAlignment>(int direction) where TAlignment : struct, Enum
        {
            return (TAlignment)Enum.ToObject(typeof(TAlignment), direction switch { < 0 => 0, > 0 => 2, _ => 3 });
        }
    }
}
