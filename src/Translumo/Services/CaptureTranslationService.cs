using System;
using System.Drawing;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Extensions.Logging;
using Translumo.Configuration;
using Translumo.Dialog;
using Translumo.HotKeys;
using Translumo.MVVM.ViewModels;
using Translumo.Processing;
using Translumo.Processing.Exceptions;
using Translumo.Processing.Interfaces;
using Translumo.Translation.Exceptions;
using Translumo.Utils;

namespace Translumo.Services
{
    /// <summary>
    /// Captures a region on demand and shows its translation once or continuously, or copies its image to the clipboard
    /// </summary>
    public class CaptureTranslationService
    {
        // Closed windows stay on the screen for a while
        private const int OVERLAY_CLOSING_DELAY_MS = 60;
        private const int MIN_AREA_SIZE = 5;
        private const int SELECTION_ESCAPE_DELAY_MS = 300;

        private readonly IProcessingService _processingService;
        private readonly ICapturerFactory _capturerFactory;
        private readonly DialogService _dialogService;
        private readonly ChatWindowConfiguration _windowConfiguration;
        private readonly ScreenCaptureConfiguration _captureConfiguration;
        private readonly ILogger _logger;

        private TranslationPopupWindow _popup;
        // Unlike the popup, it stays opened until the user closes it or translates something else
        private RegionResultWindow _resultWindow;
        // Opened while continuous translation is running
        private ContinuousTranslationWindow _continuousWindow;
        private long _selectionClosedAt;
        private CancellationTokenSource _cancellation;

        public CaptureTranslationService(IProcessingService processingService, ICapturerFactory capturerFactory, DialogService dialogService,
            ChatWindowConfiguration windowConfiguration, ScreenCaptureConfiguration captureConfiguration, ChatUITextMediator textMediator,
            ILogger<CaptureTranslationService> logger)
        {
            _processingService = processingService;
            _capturerFactory = capturerFactory;
            _dialogService = dialogService;
            _windowConfiguration = windowConfiguration;
            _captureConfiguration = captureConfiguration;
            _logger = logger;

            textMediator.TextRaised += (_, e) => _continuousWindow?.AddText(e.Text, e.TextType);
            textMediator.ClearTextsRaised += (_, _) => _continuousWindow?.ClearTexts();
        }

        /// <summary>
        /// Starts translating the selected region every time its text changes, or stops if it is already running
        /// </summary>
        public void TranslateContinuously()
        {
            if (_continuousWindow != null)
            {
                _continuousWindow.Close();
                return;
            }

            if (!TrySelectRegion(out var area))
            {
                return;
            }

            _resultWindow?.Close();
            _resultWindow = null;
            _captureConfiguration.CaptureArea = area;
            var border = new RegionBorderWindow(area);
            _continuousWindow = new ContinuousTranslationWindow(area, _windowConfiguration.FontSize);
            EscapeKeyListener escapeListener = null;
            _continuousWindow.Closed += (_, _) =>
            {
                escapeListener?.Dispose();
                _continuousWindow = null;
                border.Close();
                if (_processingService.IsStarted)
                {
                    _processingService.StopProcessing();
                }
            };
            border.AreaChanged += newArea =>
            {
                _captureConfiguration.CaptureArea = newArea;
                _continuousWindow?.SetCapturedArea(newArea);
            };
            border.Show();
            _continuousWindow.Show();
            try
            {
                escapeListener = new EscapeKeyListener((HwndSource)PresentationSource.FromVisual(_continuousWindow), StopByEscape);
            }
            catch (Win32Exception ex)
            {
                // Translation can be still stopped by the shortcut or the close button
                _logger.LogError(ex, "Failed to listen for Esc");
            }

            _processingService.StartProcessing();
        }

        private void StopByEscape()
        {
            // Esc closes the selection or another window of the app first. The selection can be already closed when this is called
            if (_dialogService.WindowIsOpened<SelectionAreaWindow>()
                || Environment.TickCount64 - _selectionClosedAt < SELECTION_ESCAPE_DELAY_MS
                || Application.Current.Windows.OfType<Window>().Any(window => window.IsActive))
            {
                return;
            }

            // The window can't be closed while it is handling a message
            var continuousWindow = _continuousWindow;
            Application.Current.Dispatcher.InvokeAsync(() =>
            {
                if (continuousWindow != null && continuousWindow == _continuousWindow)
                {
                    continuousWindow.Close();
                }
            });
        }

        public async void TranslateRegion()
        {
            if (TrySelectRegion(out var area))
            {
                await TranslateAsync(area);
            }
        }

        /// <summary>
        /// Copies the selected region to the clipboard as an image, without recognition and translation, and opens it in the editor,
        /// where the user can copy the edited image instead
        /// </summary>
        public async void CopyRegion()
        {
            if (!TrySelectRegion(out var area))
            {
                return;
            }

            var isCopied = false;
            try
            {
                await Task.Delay(OVERLAY_CLOSING_DELAY_MS);
                var image = await Task.Run(() => CaptureImage(area));
                await image.CopyToClipboardAsync();
                isCopied = true;

                var editor = new ImageEditorWindow(image, area);
                ShowWindow(editor);
                editor.Activate();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to copy or edit captured area");

                _popup?.Close();
                _popup = new TranslationPopupWindow(area, _windowConfiguration.FontSize);
                ShowWindow(_popup);
                _popup.Activate();
                _popup.ShowError(ex is CaptureException
                    ? GetErrorMessage(ex)
                    : string.Format(LocalizationManager.GetValue(isCopied ? "Str.Popup.EditorFailed" : "Str.Popup.CopyFailed"), ex.Message));
            }
        }

        private BitmapSource CaptureImage(Rectangle area)
        {
            using var capturer = _capturerFactory.CreateCapturer(true) ?? throw new CaptureException("Failed to initialize capturer");
            using var source = new MemoryStream(capturer.CaptureScreen(area));

            var image = new FormatConvertedBitmap(BitmapFrame.Create(source, BitmapCreateOptions.None, BitmapCacheOption.OnLoad), PixelFormats.Bgr24, null, 0);
            // Other threads can't use it otherwise
            image.Freeze();

            return image;
        }

        private bool TrySelectRegion(out Rectangle area)
        {
            area = Rectangle.Empty;
            CloseOwnWindows();
            var isSelected = _dialogService.ShowWindowDialog<SelectionAreaWindow>(out var window) == true;
            _selectionClosedAt = Environment.TickCount64;
            if (!isSelected)
            {
                return false;
            }

            area = Rectangle.Round(window.SelectedArea);

            return area.Width >= MIN_AREA_SIZE && area.Height >= MIN_AREA_SIZE;
        }

        private async Task TranslateAsync(Rectangle area)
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
                    Window created = _windowConfiguration.KeepRegionResult
                        ? _resultWindow = CreateResultWindow(area, cancellation.Token)
                        : _popup = new TranslationPopupWindow(area, _windowConfiguration.FontSize);
                    created.Closed += (_, _) => cancellation.Cancel();
                    ShowWindow(created);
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
                await Task.Delay(OVERLAY_CLOSING_DELAY_MS, cancellation.Token);

                var result = await _processingService.TranslateOnceAsync(area, () => InvokeIfActual(() => GetWindow()),
                    text => InvokeIfActual(() => GetWindow().ShowOriginal(text)), cancellation.Token);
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

        private void ShowWindow(Window window)
        {
            // Otherwise continuous translation would translate also the text of this window
            if (_continuousWindow != null)
            {
                window.SourceInitialized += (_, _) => MonitorHelper.ExcludeFromCapture(window);
            }

            window.Show();
        }

        private void CloseOwnWindows()
        {
            _popup?.Close();
            _popup = null;
            _dialogService.CloseWindow<SettingsViewModel>();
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
