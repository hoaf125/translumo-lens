using System;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Extensions.Logging;
using Translumo.Configuration;
using Translumo.Dialog;
using Translumo.MVVM.ViewModels;
using Translumo.Processing;
using Translumo.Processing.Exceptions;
using Translumo.Processing.Interfaces;
using Translumo.Translation.Exceptions;
using Translumo.Utils;

namespace Translumo.Services
{
    /// <summary>
    /// Captures the screen or its region on demand and shows the translation in a popup or copies the image to the clipboard
    /// </summary>
    public class CaptureTranslationService
    {
        // Closed windows stay on the screen for a while because of the system closing animation
        private const int WINDOW_CLOSING_DELAY_MS = 250;
        private const int OVERLAY_CLOSING_DELAY_MS = 60;
        private const int MIN_AREA_SIZE = 5;

        private readonly IProcessingService _processingService;
        private readonly ICapturerFactory _capturerFactory;
        private readonly DialogService _dialogService;
        private readonly ChatWindowConfiguration _windowConfiguration;
        private readonly ILogger _logger;

        private TranslationPopupWindow _popup;
        // Unlike the popup, it stays opened until the user closes it or translates something else
        private RegionResultWindow _resultWindow;
        private CancellationTokenSource _cancellation;

        public CaptureTranslationService(IProcessingService processingService, ICapturerFactory capturerFactory, DialogService dialogService,
            ChatWindowConfiguration windowConfiguration, ILogger<CaptureTranslationService> logger)
        {
            _processingService = processingService;
            _capturerFactory = capturerFactory;
            _dialogService = dialogService;
            _windowConfiguration = windowConfiguration;
            _logger = logger;
        }

        public async void TranslateScreen()
        {
            if (_dialogService.WindowIsOpened<SelectionAreaWindow>())
            {
                return;
            }

            var area = MonitorHelper.GetMonitorUnderCursor();
            var delayMs = CloseOwnWindows();
            await TranslateAsync(area, true, delayMs);
        }

        public async void TranslateRegion()
        {
            if (TrySelectRegion(out var area))
            {
                await TranslateAsync(area, false, OVERLAY_CLOSING_DELAY_MS);
            }
        }

        /// <summary>
        /// Copies the selected region to the clipboard as an image, without recognition and translation
        /// </summary>
        public async void CopyRegion()
        {
            if (!TrySelectRegion(out var area))
            {
                return;
            }

            try
            {
                await Task.Delay(OVERLAY_CLOSING_DELAY_MS);
                var (png, dib) = await Task.Run(() => CaptureImage(area));

                // Clipboard.SetImage uses formats that some apps can't read
                var data = new DataObject();
                data.SetData("PNG", png, false);
                data.SetData(DataFormats.Dib, dib, false);
                Clipboard.SetDataObject(data, true);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to copy captured area");

                _popup?.Close();
                _popup = new TranslationPopupWindow(area, false, _windowConfiguration.FontSize);
                _popup.Show();
                _popup.Activate();
                _popup.ShowError(ex is CaptureException
                    ? GetErrorMessage(ex)
                    : string.Format(LocalizationManager.GetValue("Str.Popup.CopyFailed"), ex.Message));
            }
        }

        private (MemoryStream png, MemoryStream dib) CaptureImage(Rectangle area)
        {
            const int BMP_FILE_HEADER_SIZE = 14;

            using var capturer = _capturerFactory.CreateCapturer(true) ?? throw new CaptureException("Failed to initialize capturer");
            using var source = new MemoryStream(capturer.CaptureScreen(area));
            // Apps treat the alpha channel of a DIB differently, so it is dropped
            var image = new FormatConvertedBitmap(BitmapFrame.Create(source, BitmapCreateOptions.None, BitmapCacheOption.OnLoad), PixelFormats.Bgr24, null, 0);

            MemoryStream Encode(BitmapEncoder encoder)
            {
                var stream = new MemoryStream();
                encoder.Frames.Add(BitmapFrame.Create(image));
                encoder.Save(stream);

                return stream;
            }

            // DIB is BMP without the file header
            var bmp = Encode(new BmpBitmapEncoder());

            return (Encode(new PngBitmapEncoder()), new MemoryStream(bmp.ToArray()[BMP_FILE_HEADER_SIZE..]));
        }

        private bool TrySelectRegion(out Rectangle area)
        {
            area = Rectangle.Empty;
            CloseOwnWindows();
            if (_dialogService.ShowWindowDialog<SelectionAreaWindow>(out var window) != true)
            {
                return false;
            }

            area = Rectangle.Round(window.SelectedArea);

            return area.Width >= MIN_AREA_SIZE && area.Height >= MIN_AREA_SIZE;
        }

        private async Task TranslateAsync(Rectangle area, bool isWholeScreen, int delayMs)
        {
            _cancellation?.Cancel();
            var cancellation = _cancellation = new CancellationTokenSource();
            _resultWindow?.Close();
            _resultWindow = null;
            ICaptureResultWindow window = null;

            // The window is shown only after capturing, otherwise it would be captured too
            ICaptureResultWindow GetWindow()
            {
                if (window == null)
                {
                    Window created = !isWholeScreen && _windowConfiguration.KeepRegionResult
                        ? _resultWindow = CreateResultWindow(area, cancellation.Token)
                        : _popup = new TranslationPopupWindow(area, isWholeScreen, _windowConfiguration.FontSize);
                    created.Closed += (_, _) => cancellation.Cancel();
                    created.Show();
                    created.Activate();
                    window = (ICaptureResultWindow)created;
                }

                return window;
            }

            void InvokeIfActual(Action action) => Application.Current.Dispatcher.InvokeAsync(() =>
            {
                if (!cancellation.IsCancellationRequested)
                {
                    action();
                }
            }, DispatcherPriority.Send);

            try
            {
                await Task.Delay(delayMs, cancellation.Token);

                // Lines of a region are parts of the same sentences, so they are translated together. Lines of the whole screen are unrelated
                var result = await _processingService.TranslateOnceAsync(area, isWholeScreen,
                    () => InvokeIfActual(() => GetWindow()), text => InvokeIfActual(() => GetWindow().ShowOriginal(text)), cancellation.Token);
                if (result.HasText)
                {
                    GetWindow().ShowTranslation(result.Translation);
                }
                else
                {
                    GetWindow().ShowError(LocalizationManager.GetValue("Str.Popup.NoText"));
                }
            }
            catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
            {
                // Closed by user
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to translate captured area");
                if (!cancellation.IsCancellationRequested)
                {
                    GetWindow().ShowError(GetErrorMessage(ex));
                }
            }
        }

        /// <param name="cancellationToken">Cancelled when the window is closed</param>
        private RegionResultWindow CreateResultWindow(Rectangle area, CancellationToken cancellationToken)
        {
            var window = new RegionResultWindow(area, _windowConfiguration.FontSize);
            window.TranslationRequested += text => _ = TranslateAgainAsync(window, text, cancellationToken);

            return window;
        }

        private async Task TranslateAgainAsync(RegionResultWindow window, string text, CancellationToken cancellationToken)
        {
            window.ShowProgress();
            try
            {
                var translation = await _processingService.TranslateOnceAsync(text, cancellationToken);
                window.ShowTranslation(translation);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                // Closed by user
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to translate edited text");
                if (!cancellationToken.IsCancellationRequested)
                {
                    window.ShowError(GetErrorMessage(ex));
                }
            }
        }

        private int CloseOwnWindows()
        {
            _popup?.Close();
            _popup = null;

            return _dialogService.CloseWindow<SettingsViewModel>() ? WINDOW_CLOSING_DELAY_MS : OVERLAY_CLOSING_DELAY_MS;
        }

        private static string GetErrorMessage(Exception exception)
        {
            return exception switch
            {
                TextDetectionException ex => string.Format(LocalizationManager.GetValue("Str.Popup.RecognitionFailed"), ex.SourceOCREngineType.Name),
                CaptureException ex => string.Format(LocalizationManager.GetValue("Str.Popup.CaptureFailed"), ex.Message),
                OcrEngineNotSelectedException => LocalizationManager.GetValue("Str.Popup.NoOcrEngine"),
                TranslationException ex => ex.Message,
                _ => string.Format(LocalizationManager.GetValue("Str.Popup.UnexpectedError"), exception.Message)
            };
        }
    }
}
