using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using OpenCvSharp;
using Translumo.Infrastructure;
using Translumo.OCR;
using Translumo.OCR.Configuration;
using Translumo.OCR.WindowsOCR;
using Translumo.Processing.Configuration;
using Translumo.Processing.Exceptions;
using Translumo.Processing.Interfaces;
using Translumo.Processing.TextProcessing;
using Translumo.Translation;
using Translumo.Translation.Configuration;
using Translumo.Translation.Exceptions;
using Translumo.TTS;
using Translumo.TTS.Engines;

namespace Translumo.Processing
{

    public class TranslationProcessingService : IProcessingService, IDisposable
    {
        public bool IsStarted => !_ctSource?.IsCancellationRequested ?? false;

        private readonly ICapturerFactory _capturerFactory;
        private readonly IChatTextMediator _chatTextMediator;
        private readonly OcrEnginesFactory _enginesFactory;
        private readonly TranslatorFactory _translatorFactory;
        private readonly TtsFactory _ttsFactory;
        private readonly TtsConfiguration _ttsConfiguration;
        private readonly TextDetectionProvider _textProvider;
        private readonly TextResultCacheService _textResultCacheService;
        private readonly ILogger _logger;
        private readonly object _obj = new object();
        private readonly object _ttsLock = new object();

        private ITTSEngine _ttsEngine;
        private volatile IOCREngine[] _engines;
        private volatile ITranslator _translator;
        private TranslationConfiguration _translationConfiguration;
        private OcrGeneralConfiguration _ocrGeneralConfiguration;
        private TextProcessingConfiguration _textProcessingConfiguration;

        private CancellationTokenSource _ctSource;
        private Task _processingTask = Task.CompletedTask;
        private IScreenCapturer _capturer;
        private IScreenCapturer _onceTimeCapturer;

        private long _lastTranslatedTextTicks;

        // Engines whose failure has been already shown, guarded by _obj
        private readonly HashSet<Type> _reportedFailedEngines = new HashSet<Type>();

        private const float MIN_SCORE_THRESHOLD = 2.1f;
        
        public TranslationProcessingService(ICapturerFactory capturerFactory, IChatTextMediator chatTextMediator, OcrEnginesFactory ocrEnginesFactory,
            TranslatorFactory translationFactory, TtsFactory ttsFactory, TtsConfiguration ttsConfiguration,
            TextDetectionProvider textProvider, TranslationConfiguration translationConfiguration, OcrGeneralConfiguration ocrConfiguration, 
            TextResultCacheService textResultCacheService, TextProcessingConfiguration textConfiguration, ILogger<TranslationProcessingService> logger)
        {
            _logger = logger;
            _chatTextMediator = chatTextMediator;
            _capturerFactory = capturerFactory;
            _translationConfiguration = translationConfiguration;
            _ocrGeneralConfiguration = ocrConfiguration;
            _enginesFactory = ocrEnginesFactory;
            _textProvider = textProvider;
            _textResultCacheService = textResultCacheService;
            _translatorFactory = translationFactory;
            _ttsFactory = ttsFactory;
            _ttsConfiguration = ttsConfiguration;
            _ttsEngine = ttsFactory.CreateTtsEngine(ttsConfiguration);
            _textProcessingConfiguration = textConfiguration;
            _engines = InitializeEngines();
            _translator = _translatorFactory.CreateTranslator(_translationConfiguration);
            _textProvider.Language = translationConfiguration.TranslateFromLang;

            _translationConfiguration.PropertyChanged += TranslationConfigurationOnPropertyChanged;
            _ocrGeneralConfiguration.PropertyChanged += OcrGeneralConfigurationOnPropertyChanged;
            _ttsConfiguration.PropertyChanged += TtsConfigurationOnPropertyChanged;
        }

        public void StartProcessing()
        {
            if (IsStarted)
            {
                return;
            }

            if (!_engines.Any())
            {
                _chatTextMediator.SendText("No OCR engine is selected!", false);
                return;
            }

            _lastTranslatedTextTicks = DateTime.UtcNow.Ticks;
            var ctSource = _ctSource = new CancellationTokenSource();
            // The previous loop can be still finishing its last iteration, and it uses the same capturer and cache
            _processingTask = _processingTask.ContinueWith(_ => TranslateInternal(ctSource), CancellationToken.None,
                TaskContinuationOptions.LongRunning, TaskScheduler.Default);

            _chatTextMediator.SendText("Translation started", TextTypes.Info);
        }

        public async Task<OnceTranslationResult> TranslateOnceAsync(RectangleF captureArea, Action onCaptured, Action<string> onRecognized,
            CancellationToken cancellationToken)
        {
            var text = await Task.Run(() => RecognizeOnce(captureArea, onCaptured, cancellationToken), cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            if (string.IsNullOrWhiteSpace(text))
            {
                return OnceTranslationResult.NoText;
            }

            onRecognized?.Invoke(text);

            return new OnceTranslationResult(text, await TranslateOnceAsync(text, cancellationToken).ConfigureAwait(false));
        }

        public async Task<string> TranslateOnceAsync(string text, CancellationToken cancellationToken)
        {
            var translation = await _translator.TranslateTextAsync(text).WaitAsync(cancellationToken).ConfigureAwait(false);
            lock (_ttsLock)
            {
                _ttsEngine.SpeechText(translation);
            }

            return translation;
        }

        public void StopProcessing()
        {
            _ctSource.Cancel();

            _chatTextMediator.SendText("Translation finished", TextTypes.Info);
        }

        private void TranslateInternal(CancellationTokenSource ctSource)
        {
            var cancellationToken = ctSource.Token;
            const int MAX_TRANSLATE_TASK_POOL = 4;
            const int SEQUENTIAL_DIFF_LETTERS = 3;

            IOCREngine[] appliedEngines = null;
            IOCREngine primaryOcr = null;
            IOCREngine[] otherOcr = null;
            var activeTranslationTasks = new List<Task>();
            Mat cachedImg = null;
            byte[] lastScreenshot = null;
            bool lastScreenshotHasText = false;
            Guid iterationId;
            IterationType lastIterationType = IterationType.None;
            bool sequentialText = false;
            bool wasCaptured = false;
            bool useReliableCapturer = false;
            int clearTextDelayMs = _textProcessingConfiguration.AutoClearTexts
                ? (int)_textProcessingConfiguration.AutoClearTextsDelayMs * -1
                : int.MaxValue * -1;

            TextDetectionResult GetSecondaryCheckText(byte[] screen)
            {
                Mat grayScaleScreen = ImageHelper.ToGrayScale(screen);
                if (cachedImg != null && cachedImg.Size() != grayScaleScreen.Size())
                {
                    // The user has resized the captured area
                    cachedImg.Dispose();
                    cachedImg = null;
                }

                if (cachedImg != null)
                {
                    var unitedScreen = ImageHelper.UnionImages(cachedImg, grayScaleScreen);

                    cachedImg?.Dispose();
                    cachedImg = grayScaleScreen;

                    return _textProvider.GetText(primaryOcr, unitedScreen);
                }

                cachedImg = grayScaleScreen;

                return null;
            }

            bool EnginesEnsureActual()
            {
                var actualEngines = _engines;
                if (!ReferenceEquals(actualEngines, appliedEngines))
                {
                    appliedEngines = actualEngines;
                    primaryOcr = actualEngines.OrderByDescending(e => e.PrimaryPriority).FirstOrDefault();
                    otherOcr = primaryOcr == null
                        ? Array.Empty<IOCREngine>()
                        : actualEngines.Except(new[] { primaryOcr }).ToArray();
                    lastScreenshot = null;
                    _reportedFailedEngines.Clear();
                    cachedImg?.Dispose();
                    cachedImg = null;
                }

                return primaryOcr != null;
            }

            void CapturerEnsureInitialized()
            {
                lock (_obj)
                {
                    if (_capturer == null)
                    {
                        _capturer = _capturerFactory.CreateCapturer(useReliableCapturer);
                        if (_capturer == null)
                        {
                            _chatTextMediator.SendText("Failed to initialize capturer. Please check logs for details", false);
                            ctSource.Cancel();
                        }
                    }
                }
            }

            CapturerEnsureInitialized();
            while (!cancellationToken.IsCancellationRequested)
            {
                try
                {
                    Thread.Sleep(GetIterationDelayMs(lastIterationType, sequentialText));
                    lock (_obj)
                    {
                        if (!EnginesEnsureActual())
                        {
                            continue;
                        }

                        if (Interlocked.Read(ref _lastTranslatedTextTicks) < DateTime.UtcNow.AddMilliseconds(clearTextDelayMs).Ticks
                            && !cancellationToken.IsCancellationRequested)
                        {
                            _chatTextMediator.ClearTexts();
                        }

                        _textResultCacheService.EndIteration();

                        var faultedTask = activeTranslationTasks.FirstOrDefault(t => t.IsFaulted);
                        activeTranslationTasks.RemoveAll(task => task.IsCompleted);
                        if (faultedTask != null)
                        {
                            throw faultedTask.Exception.InnerException;
                        }

                        if (activeTranslationTasks.Count >= MAX_TRANSLATE_TASK_POOL)
                        {
                            continue;
                        }

                        byte[] screenshot = _capturer.CaptureScreen();
                        wasCaptured = true;
                        lastIterationType = IterationType.Short;
                        // The same image gives the same (already handled) text, unless its repeated check is requested
                        if (!sequentialText && lastScreenshot != null && screenshot.AsSpan().SequenceEqual(lastScreenshot))
                        {
                            // Cache has to expire when text is not on the screen, to translate it again if it reappears
                            if (lastScreenshotHasText)
                            {
                                _textResultCacheService.KeepAlive();
                            }

                            continue;
                        }

                        var primaryDetected = _textProvider.GetText(primaryOcr, screenshot);
                        lastScreenshot = screenshot;
                        lastScreenshotHasText = primaryDetected.ValidityScore != 0;
                        if (primaryDetected.ValidityScore == 0 || _textResultCacheService.IsCached(primaryDetected.Text, sequentialText))
                        {
                            continue;
                        }

                        if (primaryOcr.SecondaryPrimaryCheck)
                        {
                            var res = GetSecondaryCheckText(screenshot);
                            if (res != null && _textResultCacheService.IsCached(res.Text, false))
                            {
                                if (primaryDetected.Text.Length - res.Text.Length > SEQUENTIAL_DIFF_LETTERS)
                                {
                                    sequentialText = true;
                                }

                                continue;
                            }
                        }

                        var detectionTasks = otherOcr
                            .Select(engine => _textProvider.GetTextAsync(engine, screenshot))
                            .Append(Task.FromResult(primaryDetected))
                            .ToArray();
                        lastIterationType = IterationType.Full;

                        TextDetectionResult bestDetected = GetBestDetectionResult(WaitDetectionResults(detectionTasks), 3);
                        if (bestDetected.ValidityScore <= MIN_SCORE_THRESHOLD)
                        {
                            sequentialText = false;
                            continue;
                        }

                        if (_textResultCacheService.IsCached(bestDetected.Text, bestDetected.ValidityScore, sequentialText, 
                                bestDetected.Language.Asian, out iterationId))
                        {
                            sequentialText = false;
                            continue;
                        }

                        sequentialText = false;
                        //resultLogger.LogResults(detectedResults.Select(res => res.Result), screenshot);
                        activeTranslationTasks.Add(TranslateTextAsync(bestDetected.Text, iterationId, cancellationToken));
                    }
                }
                catch (CaptureException ex)
                {
                    // DirectX captures only the primary monitor, so the other capturer is tried before reporting
                    var isFallbackAvailable = !wasCaptured && !useReliableCapturer;
                    useReliableCapturer |= isFallbackAvailable;
                    // The user can move the area to another monitor, so the second failure in a row changes the capturer too
                    wasCaptured = false;
                    if (lastIterationType == IterationType.None && !isFallbackAvailable)
                    {
                        _chatTextMediator.SendText($"Failed to capture screen ({ex.Message})", false);
                        lastIterationType = IterationType.Short;
                    }

                    _logger.LogError(ex, $"Screen capture failed (code: {ex.ErrorCode})");
                    
                    _capturer.Dispose();
                    _capturer = null;
                    CapturerEnsureInitialized();
                }
                catch (TranslationException ex)
                {
                    _chatTextMediator.SendText(ex.Message, false);
                }
                catch (TextDetectionException ex)
                {
                    lastIterationType = IterationType.Short;
                    ReportDetectionFailure(ex);
                }
                catch (Exception ex)
                {
                    _chatTextMediator.SendText($"{_translator.GetType().Name} failed: {ex.Message}. Try to change translator or switch VPN location.", false);
                    _logger.LogError(ex, $"Processing iteration failed due to unknown error");
                }
            }

            lock (_obj)
            {
                // The next area can be on another monitor and need another capturer
                _capturer?.Dispose();
                _capturer = null;
                cachedImg?.Dispose();
            }

            _textResultCacheService.Reset();
            _logger.LogTrace("Translation finished");
        }

        private string RecognizeOnce(RectangleF captureArea, Action onCaptured, CancellationToken cancellationToken)
        {
            lock (_obj)
            {
                var engines = _engines;
                if (engines.Length == 0)
                {
                    throw new OcrEngineNotSelectedException();
                }

                _onceTimeCapturer ??= _capturerFactory.CreateCapturer(true)
                                      ?? throw new CaptureException("Failed to initialize capturer");

                byte[] screenshot = _onceTimeCapturer.CaptureScreen(captureArea);
                onCaptured?.Invoke();
                cancellationToken.ThrowIfCancellationRequested();

                // Lines of a region are parts of the same sentences, so they are translated together
                const bool KEEP_LINE_BREAKS = false;
                // TODO: sometimes one of task (win tts) is not complete long time and translation is not working
                var detectionTasks = engines.Select(engine => _textProvider.GetTextAsync(engine, screenshot, KEEP_LINE_BREAKS)).ToList();
                var cleanedText = OutlinedTextCleaner.TryClean(screenshot);
                if (cleanedText == null)
                {
                    return GetMostCompleteResult(WaitDetectionResults(detectionTasks.ToArray())).Text;
                }

                TextDetectionResult GetCleanedText(IOCREngine engine, byte[] image) =>
                    _textProvider.GetText(engine, image, KEEP_LINE_BREAKS, cleanedText.IsOnlyCapitals);

                // The original is kept too, because it can be read better when the outline is thin.
                // The cleaned image is already black and white, there is nothing to preprocess.
                // An engine can't read two images at once
                var cleanedTasks = new List<Task<TextDetectionResult>>();
                foreach (var (engine, detectionTask) in engines.Zip(detectionTasks).Where(pair => pair.First is not WinOCREngineWithPreprocess))
                {
                    var cleanedTask = detectionTask.ContinueWith(_ => GetCleanedText(engine, cleanedText.Image), TaskScheduler.Default);
                    cleanedTasks.Add(cleanedTask);
                    if (engine is WindowsOCREngine)
                    {
                        cleanedTasks.Add(cleanedTask.ContinueWith(_ => GetCleanedText(engine, cleanedText.SmallerImage), TaskScheduler.Default));
                    }
                }

                var results = WaitDetectionResults(detectionTasks.Concat(cleanedTasks).ToArray());
                var cleanedResults = cleanedTasks.Where(task => task.IsCompletedSuccessfully).Select(task => task.Result).ToArray();
                RaiseScoreOfCompleteResults(cleanedResults);
                if (!cleanedText.IsOnlyCapitals)
                {
                    return GetMostCompleteResult(results).Text;
                }

                ReduceScoreOfMisreadCapitals(results.Except(cleanedResults), cleanedResults);

                return CapitalTextCorrector.ReplaceMisreadDigits(GetMostCompleteResult(results).Text, results.Select(result => result.Text).ToArray());
            }
        }

        private async Task TranslateTextAsync(string text, Guid iterationId, CancellationToken cancellationToken)
        {
            var translation = await _translator.TranslateTextAsync(text).ConfigureAwait(false);
            if (cancellationToken.IsCancellationRequested)
            {
                return;
            }

            if (!string.IsNullOrWhiteSpace(translation) && !_textResultCacheService.IsTranslatedCached(translation, iterationId))
            {
                Interlocked.Exchange(ref _lastTranslatedTextTicks, DateTime.UtcNow.Ticks);
                _chatTextMediator.SendText(translation, true);
                lock (_ttsLock)
                {
                    _ttsEngine.SpeechText(translation);
                }

                try
                {
                    _chatTextMediator.SendText(text, translation);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to raise translated-with-original event");
                }
            }
        }

        private int GetIterationDelayMs(IterationType lastIterationType, bool withSequentialText)
        {
            if (withSequentialText)
            {
                return 620;
            }

            switch (lastIterationType)
            {
                case IterationType.Full:
                    return 320;
                case IterationType.Short:
                    return 115;
                default:
                    return 0;
            }
        }

        /// <summary>
        /// Waits for all engines and returns results of those that succeeded, so one broken engine doesn't affect the others
        /// </summary>
        private TextDetectionResult[] WaitDetectionResults(Task<TextDetectionResult>[] detectionTasks)
        {
            try
            {
                Task.WaitAll(detectionTasks);
            }
            catch (AggregateException ex)
            {
                var failures = ex.InnerExceptions.OfType<TextDetectionException>().ToArray();
                if (failures.Length == detectionTasks.Length)
                {
                    throw failures[0];
                }

                foreach (var failure in failures)
                {
                    ReportDetectionFailure(failure);
                }
            }

            return detectionTasks
                .Where(task => task.IsCompletedSuccessfully)
                .Select(task => task.Result)
                .ToArray();
        }

        private void ReportDetectionFailure(TextDetectionException ex)
        {
            lock (_obj)
            {
                if (!_reportedFailedEngines.Add(ex.SourceOCREngineType))
                {
                    return;
                }
            }

            _chatTextMediator.SendText($"Text detection is failed ({ex.SourceOCREngineType.Name}). Turn this engine off and on in the settings to check its installation", false);
            _logger.LogError(ex, $"Unexpected error during text detection ({ex.SourceOCREngineType})");
        }

        /// <summary>
        /// Engines skip words silently. If another result has the same text with something more, it is at least as good.
        /// It is not true for original images, where the rest is often noise
        /// </summary>
        private static void RaiseScoreOfCompleteResults(TextDetectionResult[] results)
        {
            const float MAX_SCORE_DIFFERENCE = 1f;
            const double MIN_COMMON_TEXT = 0.9;
            const int MIN_EXTRA_LETTERS = 2;

            var items = results
                .Select(result => (result, letters: string.Concat(result.Text.Where(char.IsLetterOrDigit)).ToUpperInvariant()))
                .Where(item => item.letters.Length > 0)
                .OrderBy(item => item.letters.Length)
                .ToArray();
            for (var i = 0; i < items.Length; i++)
            {
                var (partial, partialLetters) = items[i];
                foreach (var (complete, completeLetters) in items.Skip(i + 1))
                {
                    if (completeLetters.Length >= partialLetters.Length + MIN_EXTRA_LETTERS
                        && complete.ValidityScore < partial.ValidityScore
                        && complete.ValidityScore >= partial.ValidityScore - MAX_SCORE_DIFFERENCE
                        && GetCommonLength(partialLetters, completeLetters) >= partialLetters.Length * MIN_COMMON_TEXT)
                    {
                        // Slightly more, otherwise the partial one could be still chosen
                        complete.ValidityScore = partial.ValidityScore + 0.01f;
                    }
                }
            }
        }

        /// <summary>
        /// Original images can contain also other text, which was not cleaned and can have small letters
        /// </summary>
        private static void ReduceScoreOfMisreadCapitals(IEnumerable<TextDetectionResult> originalResults, TextDetectionResult[] cleanedResults)
        {
            const double MAX_LENGTH_RATIO = 1.25;

            var cleanedLength = cleanedResults.Select(result => result.Text.Count(char.IsLetterOrDigit)).DefaultIfEmpty().Max();
            foreach (var result in originalResults.Where(result => result.Text.Count(char.IsLetterOrDigit) <= cleanedLength * MAX_LENGTH_RATIO))
            {
                result.ValidityScore *= TextDetectionProvider.GetCapitalsScoreRatio(result.Text);
            }
        }

        /// <summary>
        /// Length of the longest common subsequence
        /// </summary>
        private static int GetCommonLength(string first, string second)
        {
            var previous = new int[second.Length + 1];
            var current = new int[second.Length + 1];
            foreach (var character in first)
            {
                for (var i = 0; i < second.Length; i++)
                {
                    current[i + 1] = character == second[i] ? previous[i] + 1 : Math.Max(previous[i + 1], current[i]);
                }

                (previous, current) = (current, previous);
            }

            return previous[second.Length];
        }

        /// <summary>
        /// Score doesn't take missing lines into account, so a noticeably longer text is preferred if its score is almost as good
        /// </summary>
        private TextDetectionResult GetMostCompleteResult(TextDetectionResult[] results)
        {
            const float SCORE_TOLERANCE = 0.5f;
            const double MIN_LENGTH_RATIO = 1.25;
            const int MIN_COUNT_SAME_RESULTS = 3;

            int GetLength(TextDetectionResult result) => result.Text.Count(char.IsLetterOrDigit);

            var best = GetBestDetectionResult(results, MIN_COUNT_SAME_RESULTS);
            var longerResults = results
                .Where(result => result.ValidityScore >= best.ValidityScore - SCORE_TOLERANCE && GetLength(result) >= GetLength(best) * MIN_LENGTH_RATIO)
                .ToArray();

            return longerResults.Length == 0 ? best : GetBestDetectionResult(longerResults, MIN_COUNT_SAME_RESULTS);
        }

        private TextDetectionResult GetBestDetectionResult(TextDetectionResult[] results, int minCountSameResults)
        {
            var maxScoreIndex = 0;
            for (var i = 0; i < results.Length; i++)
            {
                maxScoreIndex = results[maxScoreIndex].CompareTo(results[i]) > 0 ? maxScoreIndex : i;
                if (i > results.Length - minCountSameResults || results[i].ValidityScore == 0)
                {
                    continue;
                }

                var intRowCount = 1;
                var inRowIndex = i;
                for (var j = i + 1; j < results.Length; j++)
                {
                    if (results[i].ValidatedText == results[j].ValidatedText)
                    {
                        intRowCount++;
                        inRowIndex = results[inRowIndex].SourceEngine.Confidence > results[j].SourceEngine.Confidence
                            ? inRowIndex
                            : j;
                    }
                }
                //If array contains multiple (=minCountSameResults) same results, consider it as the best
                if (intRowCount >= minCountSameResults)
                {
                    results[inRowIndex].ValidityScore = float.MaxValue;
                    return results[inRowIndex];
                }
            }

            return results[maxScoreIndex];
        }

        private void TranslationConfigurationOnPropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(_translationConfiguration.TranslateFromLang))
            {
                _engines = InitializeEngines();
                _textProvider.Language = _translationConfiguration.TranslateFromLang;
            }

            _translator = _translatorFactory.CreateTranslator(_translationConfiguration);
        }

        private void TtsConfigurationOnPropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(_ttsConfiguration.TtsLanguage)
                || e.PropertyName == nameof(_ttsConfiguration.TtsSystem))
            {
                var newTtsEngine = _ttsFactory.CreateTtsEngine(_ttsConfiguration);
                lock (_ttsLock)
                {
                    _ttsEngine.Dispose();
                    _ttsEngine = newTtsEngine;
                }
            }
        }

        private void OcrGeneralConfigurationOnPropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            _engines = InitializeEngines();
        }

        private IOCREngine[] InitializeEngines()
        {
            return _enginesFactory
                .GetEngines(_ocrGeneralConfiguration.OcrConfigurations, _translationConfiguration.TranslateFromLang)
                .ToArray();
        }

        public void Dispose()
        {
            lock (_ttsLock)
            {
                _ttsEngine.Dispose();
            }

            _textProvider.Dispose();
            _capturer?.Dispose();
            _onceTimeCapturer?.Dispose();
        }

        private enum IterationType : byte
        {
            None = 0,
            Full = 1,
            Short = 2
        }
    }
}
