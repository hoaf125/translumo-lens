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
        /// <param name="keepLineBreaks">Overrides configured value if specified</param>
        /// <param name="onCaptured">Invoked from a background thread right after the area is captured, before recognition</param>
        Task<OnceTranslationResult> TranslateOnceAsync(RectangleF captureArea, bool? keepLineBreaks, Action onCaptured, CancellationToken cancellationToken);

        void StopProcessing();
    }
}
