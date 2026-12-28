using System;
using System.Drawing;
using System.Windows;
using System.Windows.Interop;
using Translumo.Utils;

namespace Translumo
{
    /// <summary>
    /// Thin line around a region that is translated continuously. Clicks go through it
    /// </summary>
    public partial class RegionBorderWindow : Window
    {
        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_TRANSPARENT = 0x00000020;
        private const int WS_EX_TOOLWINDOW = 0x00000080;
        private const int WS_EX_NOACTIVATE = 0x08000000;

        private readonly Rectangle _area;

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
                Win32Interfaces.GetWindowLong(handle, GWL_EXSTYLE) | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE);
            MonitorHelper.ExcludeFromCapture(this);

            // Whole device pixels, otherwise the lines would be blurred
            var scale = PresentationSource.FromVisual(this).CompositionTarget.TransformToDevice.M11;
            var linePixels = Math.Max(1, (int)Math.Round(scale));
            OuterLine.BorderThickness = InnerLine.BorderThickness = new Thickness(linePixels / scale);
            MonitorHelper.SetBounds(this, Rectangle.Inflate(_area, 2 * linePixels, 2 * linePixels));
        }
    }
}
