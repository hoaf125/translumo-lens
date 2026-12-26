using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Extensions.Logging;

namespace Translumo.Services
{
    /// <summary>
    /// Returns memory to Windows while the app is idle. EasyOCR loads about 1 GB, but needs only a small part of it for recognition.
    /// Windows brings the rest back by itself if it is used again
    /// </summary>
    public sealed class IdleMemoryTrimmer : IDisposable
    {
        private const long MIN_GROWTH_BYTES = 100 * 1024 * 1024;
        private const double MAX_IDLE_CPU_SHARE = 0.02;

        private static readonly TimeSpan CheckInterval = TimeSpan.FromSeconds(30);

        private readonly ILogger _logger;

        private Timer _timer;
        private long _checkedAt;
        private TimeSpan _checkedCpuTime;
        private long _trimmedSize;

        public IdleMemoryTrimmer(ILogger<IdleMemoryTrimmer> logger)
        {
            _logger = logger;
        }

        public void Start()
        {
            _timer ??= new Timer(_ => Check(), null, CheckInterval, Timeout.InfiniteTimeSpan);
        }

        public void Dispose()
        {
            _timer?.Dispose();
        }

        private void Check()
        {
            try
            {
                using var process = Process.GetCurrentProcess();
                var cpuTime = process.TotalProcessorTime;
                var isIdle = _checkedAt != 0
                    && cpuTime - _checkedCpuTime < Stopwatch.GetElapsedTime(_checkedAt) * MAX_IDLE_CPU_SHARE;
                _checkedAt = Stopwatch.GetTimestamp();
                _checkedCpuTime = cpuTime;

                if (isIdle && process.WorkingSet64 > _trimmedSize + MIN_GROWTH_BYTES)
                {
                    var size = process.WorkingSet64;
                    GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, true, true);
                    EmptyWorkingSet(process.Handle);
                    process.Refresh();
                    _trimmedSize = process.WorkingSet64;
                    _logger.LogTrace("Memory is trimmed from {Before} MB to {After} MB", size >> 20, _trimmedSize >> 20);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to trim memory");
            }

            try
            {
                // Checks never overlap, because the next one is planned only now
                _timer.Change(CheckInterval, Timeout.InfiniteTimeSpan);
            }
            catch (ObjectDisposedException)
            {
                // The app is closing
            }
        }

        [DllImport("kernel32.dll", EntryPoint = "K32EmptyWorkingSet")]
        private static extern bool EmptyWorkingSet(IntPtr process);
    }
}
