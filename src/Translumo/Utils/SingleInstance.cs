using System;
using System.Threading;

namespace Translumo.Utils
{
    /// <summary>
    /// Lets only one copy of the app run, because the second one can't use the same hotkeys
    /// </summary>
    internal sealed class SingleInstance : IDisposable
    {
        private const string EVENT_NAME = @"Local\Translumo.ShowSettings";

        private readonly EventWaitHandle _event;
        private RegisteredWaitHandle _registration;

        public bool IsFirst { get; }

        public SingleInstance()
        {
            _event = new EventWaitHandle(false, EventResetMode.AutoReset, EVENT_NAME, out var isFirst);
            IsFirst = isFirst;
        }

        public void NotifyFirst()
        {
            _event.Set();
        }

        /// <param name="callback">Invoked from a background thread</param>
        public void OnNextStarted(Action callback)
        {
            _registration = ThreadPool.RegisterWaitForSingleObject(_event, (_, _) => callback(), null, Timeout.Infinite, false);
        }

        public void Dispose()
        {
            _registration?.Unregister(null);
            _event.Dispose();
        }
    }
}
