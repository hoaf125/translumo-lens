using System;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;

namespace Translumo.Processing
{
    public interface IProcessingService
    {
        bool IsStarted { get; }

        void StartProcessing();

        /// <summary>
        /// Captures the area once and translates its text
        /// </summary>
        /// <param name="keepLineBreaks">Lines are joined into a single text if false</param>
        /// <param name="onCaptured">Invoked from a background thread right after the area is captured, before recognition</param>
        /// <param name="onRecognized">Invoked from a background thread with the found text, before translation</param>
        Task<OnceTranslationResult> TranslateOnceAsync(RectangleF captureArea, bool keepLineBreaks, Action onCaptured, Action<string> onRecognized,
            CancellationToken cancellationToken);

        /// <summary>
        /// Translates the text without capturing anything
        /// </summary>
        Task<string> TranslateOnceAsync(string text, CancellationToken cancellationToken);

        void StopProcessing();
    }
}
