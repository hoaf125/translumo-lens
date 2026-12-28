using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Threading;
using SharpDX.Direct3D11;
using SharpDX.DXGI;
using Translumo.Configuration;
using Translumo.Processing.Exceptions;
using Translumo.Processing.Interfaces;
using Translumo.Utils;

namespace Translumo.Services
{
    public class ScreenDXCapturer : IScreenCapturer
    {
        public int CaptureAttempts { get; set; } = 5;
        public int AttemptDelayMs { get; set; } = 250;

        private Factory1 _factory;
        private Adapter1 _adapter;
        private SharpDX.Direct3D11.Device _device;
        private Output _output;
        private Output1 _output1;
        private Texture2DDescription _textureDesc;
        private Texture2D _screenTexture;

        private OutputDuplication _duplicatedOutput;

        private int _width;
        private int _height;

        private bool _initialized = false;

        // _screenTexture holds a complete desktop image
        private bool _hasFrame;
        private byte[] _lastScreenshot;
        private Rectangle _lastArea;

        private readonly ScreenCaptureConfiguration _configuration;

        public ScreenDXCapturer(ScreenCaptureConfiguration configuration)
        {
            _configuration = configuration;
        }

        public void Initialize()
        {
            if (_initialized)
            {
                Dispose();
            }
            
            _factory = new Factory1();
            //Get first adapter
            _adapter = _factory.GetAdapter1(0);
            //Get device from adapter
            _device = new SharpDX.Direct3D11.Device(_adapter);
            //Get front buffer of the adapter
            _output = _adapter.GetOutput(0);
            _output1 = _output.QueryInterface<Output1>();
            if (_output.Description.DesktopBounds.Left != 0 || _output.Description.DesktopBounds.Top != 0)
            {
                throw new CaptureException("The first output is not the primary monitor");
            }

            // Width/Height of desktop to capture
            _width = _output.Description.DesktopBounds.Right;
            _height = _output.Description.DesktopBounds.Bottom;

            // Create Staging texture CPU-accessible
            _textureDesc = new Texture2DDescription
            {
                CpuAccessFlags = CpuAccessFlags.Read,
                BindFlags = BindFlags.None,
                Format = Format.B8G8R8A8_UNorm,
                Width = _width,
                Height = _height,
                OptionFlags = ResourceOptionFlags.None,
                MipLevels = 1,
                ArraySize = 1,
                SampleDescription = { Count = 1, Quality = 0 },
                Usage = ResourceUsage.Staging
            };
            _screenTexture = new Texture2D(_device, _textureDesc);
            _duplicatedOutput = _output1.DuplicateOutput(_device);

            _initialized = true;
        }

        public byte[] CaptureScreen()
        {
            try
            {
                if (_configuration.CaptureArea.IsEmpty)
                {
                    throw new CaptureException($"Capture area is not selected");
                }

                return MakeScreenshotInternal(_configuration.CaptureArea, 1);
            }
            catch (CaptureException)
            {
                throw;
            }
            catch (Exception ex)
            {
                throw new CaptureException("Failed to capture screen", ex);
            }
        }

        public byte[] CaptureScreen(RectangleF captureArea)
        {
            try
            {
                return MakeScreenshotInternal(captureArea, 1);
            }
            catch (CaptureException)
            {
                throw;
            }
            catch (Exception ex)
            {
                throw new CaptureException("Failed to capture screen", ex);
            }
        }

        public void Dispose()
        {
            _duplicatedOutput?.Dispose();
            _duplicatedOutput = null;
            _device?.Dispose();
            _device = null;
            _screenTexture?.Dispose();
            _screenTexture = null;
            _adapter?.Dispose();
            _adapter = null;
            _output?.Dispose();
            _output = null;
            _output1?.Dispose();
            _output1 = null;
            _factory?.Dispose();
            _factory = null;

            _hasFrame = false;
            _lastScreenshot = null;
            _initialized = false;
        }

        private byte[] MakeScreenshotInternal(RectangleF captureArea, int curAttempt)
        {
            try
            {
                var area = Rectangle.Intersect(Rectangle.Round(captureArea), new Rectangle(0, 0, _width, _height));
                // Another capturer can capture all monitors
                if (area != Rectangle.Round(captureArea) || area.IsEmpty)
                {
                    throw new CaptureException("Capture area is outside of the captured screen");
                }

                var frameUpdated = TryUpdateFrame();
                if (!frameUpdated && _lastScreenshot != null && area == _lastArea)
                {
                    return _lastScreenshot;
                }

                _lastScreenshot = ReadScreenshot(area);
                _lastArea = area;

                return _lastScreenshot;
            }
            catch (Exception)
            {
                if (curAttempt >= CaptureAttempts)
                {
                    throw;
                }

                Thread.Sleep(AttemptDelayMs);

                return MakeScreenshotInternal(captureArea, ++curAttempt);
            }
        }

        /// <summary>
        /// Copies the latest desktop image to <see cref="_screenTexture"/>
        /// </summary>
        /// <returns>False if desktop image has not changed since the last call</returns>
        private bool TryUpdateFrame()
        {
            // Frames are produced only when something changes on the screen, so there is nothing to wait for if we already have one
            var timeoutMs = _hasFrame ? 0 : 100;
            var resultAcquire = _duplicatedOutput.TryAcquireNextFrame(timeoutMs, out var frameInformation, out var screenResource);
            if (_hasFrame && resultAcquire == SharpDX.DXGI.ResultCode.WaitTimeout)
            {
                return false;
            }

            if (!resultAcquire.Success)
            {
                throw new CaptureException("Failed to acquire frame", resultAcquire.Code);
            }

            try
            {
                // Zero present time means that only mouse pointer has been updated
                var imagePresented = frameInformation.LastPresentTime != 0;
                if (_hasFrame && !imagePresented)
                {
                    return false;
                }

                using (var screenTexture2D = screenResource.QueryInterface<Texture2D>())
                {
                    _device.ImmediateContext.CopyResource(screenTexture2D, _screenTexture);
                }

                _hasFrame = imagePresented;

                return true;
            }
            finally
            {
                screenResource?.Dispose();
                _duplicatedOutput.ReleaseFrame();
            }
        }

        private byte[] ReadScreenshot(Rectangle area)
        {
            var mapSource = _device.ImmediateContext.MapSubresource(_screenTexture, 0, MapMode.Read,
                SharpDX.Direct3D11.MapFlags.None);
            try
            {
                const int BYTES_PER_PIXEL = 4;
                var areaPtr = IntPtr.Add(mapSource.DataPointer, area.Y * mapSource.RowPitch + area.X * BYTES_PER_PIXEL);

                // Bitmap is a view over the mapped memory, only the captured area is read
                using (var bitmap = new Bitmap(area.Width, area.Height, mapSource.RowPitch, PixelFormat.Format32bppArgb, areaPtr))
                {
                    return bitmap.ToBytes(ImageFormat.Tiff);
                }
            }
            finally
            {
                _device.ImmediateContext.UnmapSubresource(_screenTexture, 0);
            }
        }
    }
}
