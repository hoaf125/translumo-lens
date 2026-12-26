using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Translumo.Utils;

namespace Translumo.Controls
{
    public enum ImageEditorTool
    {
        Arrow,
        Line,
        Rectangle,
        Ellipse,
        Freehand,
        Blur
    }

    /// <summary>
    /// Shows an image in its real size and draws on it with the mouse. Coordinates of the drawings are pixels of the image
    /// </summary>
    public class ImageEditorCanvas : FrameworkElement
    {
        private const double PEN_WIDTH = 3;
        private const double ARROW_LENGTH = 14;
        private const double ARROW_WIDTH = 13;
        private const double SNAP_DISTANCE = 8;
        private const int BLUR_RADIUS = 8;

        // The image never changes, so to undo is to remove the last drawing
        private readonly List<Drawing> _drawings = new List<Drawing>();
        private readonly Stack<Drawing> _undone = new Stack<Drawing>();
        private readonly List<Point> _points = new List<Point>();

        private BitmapSource _image;
        private Drawing _preview;
        private Drawing _lastKept;

        public ImageEditorTool Tool { get; set; }

        public Color Color { get; set; } = Colors.Red;

        public bool CanUndo => _drawings.Count > 0;

        public bool CanRedo => _undone.Count > 0;

        public bool IsDrawing => _points.Count > 0;

        /// <summary>
        /// There are changes since the last call of <see cref="MarkAsKept"/>
        /// </summary>
        public bool HasChanges => _drawings.LastOrDefault() != _lastKept;

        public BitmapSource Image
        {
            get => _image;
            set
            {
                _image = value;
                InvalidateMeasure();
                InvalidateVisual();
            }
        }

        public ImageEditorCanvas()
        {
            ClipToBounds = true;
            Cursor = Cursors.Cross;
            Focusable = true;
            FocusVisualStyle = null;
            RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.NearestNeighbor);
        }

        public void Undo()
        {
            if (CanUndo && !IsDrawing)
            {
                _undone.Push(_drawings[^1]);
                _drawings.RemoveAt(_drawings.Count - 1);
                InvalidateVisual();
            }
        }

        public void Redo()
        {
            if (CanRedo && !IsDrawing)
            {
                _drawings.Add(_undone.Pop());
                InvalidateVisual();
            }
        }

        /// <summary>
        /// Remembers that the user copied or saved the current state
        /// </summary>
        public void MarkAsKept() => _lastKept = _drawings.LastOrDefault();

        public void CancelDrawing()
        {
            _points.Clear();
            _preview = null;
            ReleaseMouseCapture();
            InvalidateVisual();
        }

        /// <summary>
        /// Creates the image with everything that is drawn on it
        /// </summary>
        public BitmapSource Render()
        {
            var visual = new DrawingVisual();
            RenderOptions.SetBitmapScalingMode(visual, BitmapScalingMode.NearestNeighbor);
            using (var context = visual.RenderOpen())
            {
                DrawContent(context);
            }

            var result = new RenderTargetBitmap(_image.PixelWidth, _image.PixelHeight, 96, 96, PixelFormats.Pbgra32);
            result.Render(visual);
            result.Freeze();

            return result;
        }

        protected override Size MeasureOverride(Size availableSize)
        {
            if (_image == null)
            {
                return default;
            }

            var dpi = VisualTreeHelper.GetDpi(this);

            return new Size(_image.PixelWidth / dpi.DpiScaleX, _image.PixelHeight / dpi.DpiScaleY);
        }

        protected override void OnRender(DrawingContext context)
        {
            if (_image == null)
            {
                return;
            }

            var dpi = VisualTreeHelper.GetDpi(this);
            context.PushTransform(new ScaleTransform(1 / dpi.DpiScaleX, 1 / dpi.DpiScaleY));
            DrawContent(context);
            if (_preview != null)
            {
                context.DrawDrawing(_preview);
            }

            context.Pop();
        }

        protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
        {
            base.OnDpiChanged(oldDpi, newDpi);
            InvalidateMeasure();
            InvalidateVisual();
        }

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            Focus();
            _points.Clear();
            _points.Add(GetPosition(e));
            CaptureMouse();
            e.Handled = true;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (IsDrawing)
            {
                AddPoint(GetPosition(e));
                _preview = CreateDrawing(true);
                InvalidateVisual();
            }
        }

        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            if (!IsDrawing)
            {
                return;
            }

            AddPoint(GetPosition(e));
            var drawing = CreateDrawing(false);
            CancelDrawing();
            if (drawing != null)
            {
                _drawings.Add(drawing);
                _undone.Clear();
            }
        }

        protected override void OnLostMouseCapture(MouseEventArgs e)
        {
            // For example, another window has taken the focus
            if (IsDrawing)
            {
                CancelDrawing();
            }
        }

        private void DrawContent(DrawingContext context)
        {
            context.DrawImage(_image, new Rect(0, 0, _image.PixelWidth, _image.PixelHeight));
            foreach (var drawing in _drawings)
            {
                context.DrawDrawing(drawing);
            }
        }

        private Point GetPosition(MouseEventArgs e)
        {
            var position = e.GetPosition(this);
            var dpi = VisualTreeHelper.GetDpi(this);

            // The mouse is always on a whole pixel, the fraction is only a calculation error
            return new Point(Math.Round(position.X * dpi.DpiScaleX), Math.Round(position.Y * dpi.DpiScaleY));
        }

        private void AddPoint(Point point)
        {
            if (point != _points[^1])
            {
                _points.Add(point);
            }
        }

        /// <returns>Null if there is nothing to draw, for example after a click without moving</returns>
        private Drawing CreateDrawing(bool isPreview)
        {
            if (_points.Count < 2)
            {
                return null;
            }

            var start = _points[0];
            var end = new Point(Snap(_points[^1].X, _image.PixelWidth), Snap(_points[^1].Y, _image.PixelHeight));
            if (Tool != ImageEditorTool.Freehand && start == end)
            {
                return null;
            }

            var brush = new SolidColorBrush(Color);
            var pen = new Pen(brush, PEN_WIDTH) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
            var drawing = Tool switch
            {
                ImageEditorTool.Arrow => CreateArrow(start, end, brush, pen),
                ImageEditorTool.Line => new GeometryDrawing(null, pen, new LineGeometry(start, end)),
                ImageEditorTool.Rectangle => new GeometryDrawing(null, new Pen(brush, PEN_WIDTH), new RectangleGeometry(GetOutline(start, end))),
                ImageEditorTool.Ellipse => new GeometryDrawing(null, pen, new EllipseGeometry(GetOutline(start, end))),
                ImageEditorTool.Freehand => new GeometryDrawing(null, pen, CreatePath(_points, false)),
                ImageEditorTool.Blur => isPreview ? CreateBlurPreview(new Rect(start, end)) : CreateBlur(new Rect(start, end)),
                _ => throw new NotSupportedException()
            };
            drawing?.Freeze();

            return drawing;
        }

        /// <summary>
        /// Attracts the position to the edges and the middle of the image
        /// </summary>
        private static double Snap(double value, int size)
        {
            foreach (var target in new[] { 0, size / 2, size })
            {
                if (Math.Abs(value - target) <= SNAP_DISTANCE)
                {
                    return target;
                }
            }

            return value;
        }

        /// <summary>
        /// The line goes inside the area, so it is fully visible at the edges of the image
        /// </summary>
        private static Rect GetOutline(Point start, Point end)
        {
            var area = new Rect(start, end);
            area.Inflate(-Math.Min(PEN_WIDTH, area.Width) / 2, -Math.Min(PEN_WIDTH, area.Height) / 2);

            return area;
        }

        private static Drawing CreateArrow(Point start, Point end, Brush brush, Pen pen)
        {
            var direction = end - start;
            var length = direction.Length;
            direction.Normalize();
            var side = new Vector(-direction.Y, direction.X) * (ARROW_WIDTH / 2);
            var headBase = end - direction * ARROW_LENGTH;

            var arrow = new DrawingGroup();
            if (length > ARROW_LENGTH)
            {
                arrow.Children.Add(new GeometryDrawing(null, pen, new LineGeometry(start, headBase)));
            }

            arrow.Children.Add(new GeometryDrawing(brush, null, CreatePath(new[] { end, headBase + side, headBase - side }, true)));

            return arrow;
        }

        private static Geometry CreatePath(IReadOnlyList<Point> points, bool isFilled)
        {
            var geometry = new StreamGeometry();
            using (var context = geometry.Open())
            {
                context.BeginFigure(points[0], isFilled, isFilled);
                context.PolyLineTo(points.Skip(1).ToArray(), true, true);
            }

            return geometry;
        }

        private static Drawing CreateBlurPreview(Rect area)
        {
            // Two colors are visible on any background
            var dashes = new Pen(Brushes.White, 1) { DashStyle = new DashStyle(new double[] { 4, 4 }, 0) };
            var preview = new DrawingGroup();
            preview.Children.Add(new GeometryDrawing(null, new Pen(Brushes.Black, 1), new RectangleGeometry(area)));
            preview.Children.Add(new GeometryDrawing(null, dashes, new RectangleGeometry(area)));

            return preview;
        }

        private Drawing CreateBlur(Rect area)
        {
            area.Intersect(new Rect(0, 0, _image.PixelWidth, _image.PixelHeight));
            if (area.IsEmpty || area.Width < 1 || area.Height < 1)
            {
                return null;
            }

            // The result includes earlier drawings, so they are blurred too
            var source = new CroppedBitmap(Render(), new Int32Rect((int)area.X, (int)area.Y, (int)area.Width, (int)area.Height));

            return new ImageDrawing(source.Blur(BLUR_RADIUS), area);
        }
    }
}
