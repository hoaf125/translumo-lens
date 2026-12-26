using System;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Extensions.Logging;
using Translumo.Configuration;
using Translumo.Dialog;
using Translumo.MVVM.ViewModels;
using Translumo.Processing;
using Translumo.Processing.Exceptions;
using Translumo.Translation.Exceptions;
using Translumo.Utils;

namespace Translumo.Services
{
    /// <summary>
    /// Captures the screen or its region on demand and shows the translation in a popup
    /// </summary>
    public class CaptureTranslationService
    {
        // Closed windows stay on the screen for a while because of the system closing animation
        private const int WINDOW_CLOSING_DELAY_MS = 250;
        private const int OVERLAY_CLOSING_DELAY_MS = 60;
        private const int MIN_AREA_SIZE = 5;

        private readonly IProcessingService _processingService;
        private readonly DialogService _dialogService;
        private readonly ChatWindowConfiguration _windowConfiguration;
        private readonly ILogger _logger;

        private TranslationPopupWindow _popup;
        private CancellationTokenSource _cancellation;

        public CaptureTranslationService(IProcessingService processingService, DialogService dialogService,
            ChatWindowConfiguration windowConfiguration, ILogger<CaptureTranslationService> logger)
        {
            _processingService = processingService;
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
            CloseOwnWindows();
            var result = _dialogService.ShowWindowDialog<SelectionAreaWindow>(out var window);
            if (result != true)
            {
                return;
            }

            var area = Rectangle.Round(window.SelectedArea);
            if (area.Width < MIN_AREA_SIZE || area.Height < MIN_AREA_SIZE)
            {
                return;
            }

            await TranslateAsync(area, false, OVERLAY_CLOSING_DELAY_MS);
        }

        private async Task TranslateAsync(Rectangle area, bool isWholeScreen, int delayMs)
        {
            _cancellation?.Cancel();
            var cancellation = _cancellation = new CancellationTokenSource();
            TranslationPopupWindow popup = null;

            // The popup is shown only after capturing, otherwise it would be captured too
            TranslationPopupWindow GetPopup()
            {
                if (popup == null)
                {
                    popup = _popup = new TranslationPopupWindow(area, isWholeScreen, _windowConfiguration.FontSize);
                    popup.Closed += (_, _) => cancellation.Cancel();
                    popup.Show();
                    popup.Activate();
                }

                return popup;
            }

            void OnCaptured() => Application.Current.Dispatcher.InvokeAsync(() =>
            {
                if (!cancellation.IsCancellationRequested)
                {
                    GetPopup();
                }
            }, DispatcherPriority.Send);

            try
            {
                await Task.Delay(delayMs, cancellation.Token);

                // Text of the whole screen consists of unrelated lines, they can't be joined
                var result = await _processingService.TranslateOnceAsync(area, isWholeScreen ? true : null, OnCaptured, cancellation.Token);
                if (result.HasText)
                {
                    GetPopup().ShowResult(result.Translation);
                }
                else
                {
                    GetPopup().ShowError(LocalizationManager.GetValue("Str.Popup.NoText"));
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
                    GetPopup().ShowError(GetErrorMessage(ex));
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
