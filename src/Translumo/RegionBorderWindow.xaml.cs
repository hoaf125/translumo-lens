using System;
using System.Drawing;
using System.Windows;
using System.Windows.Interop;
using Translumo.Utils;

namespace Translumo
{
    /// <summary>
    /// Thin line around a region that is translated continuously. The user can move the region by the line and resize it by the corners
    /// </summary>
    public partial class RegionBorderWindow : Window
    {
        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_TOOLWINDOW = 0x00000080;
        private const int WS_EX_NOACTIVATE = 0x08000000;

        // Space for the outer half of the handles
        private const double PADDING = 8;

        private readonly Rectangle _area;
        private int _areaOffset;

        /// <summary>
        /// The user has moved or resized the region. It is in device pixels
        /// </summary>
        public event Action<Rectangle> AreaChanged;

        /// <param name="area">Region in device pixels, the line is drawn outside of it</param>
        public RegionBorderWindow(Rectangle area)
        {
            InitializeComponent();

            _area = area;
        }

        private void Window_OnSourceInitialized(object sender, EventArgs e)
        {
            var handle = new WindowInteropHelper(this).Handle;
            Win32Interfaces.SetWindowLong(handle, GWL_EXSTYLE,
                Win32Interfaces.GetWindowLong(handle, GWL_EXSTYLE) | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE);
            MonitorHelper.ExcludeFromCapture(this);

            // Whole device pixels, otherwise the lines would be blurred
            var scale = PresentationSource.FromVisual(this).CompositionTarget.TransformToDevice.M11;
            var linePixels = Math.Max(1, (int)Math.Round(scale));
            OuterLine.BorderThickness = InnerLine.BorderThickness = new Thickness(linePixels / scale);
            var paddingPixels = (int)Math.Round(PADDING * scale);
            OuterLine.Margin = Handles.Margin = new Thickness(paddingPixels / scale);
            _areaOffset = paddingPixels + 2 * linePixels;
            MonitorHelper.SetBounds(this, Rectangle.Inflate(_area, _areaOffset, _areaOffset));
        }

        private void Handles_OnBoundsChanged(object sender, EventArgs e)
        {
            AreaChanged?.Invoke(Rectangle.Inflate(MonitorHelper.GetBounds(this), -_areaOffset, -_areaOffset));
        }
    }
}
