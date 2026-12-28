using System;
using System.Drawing;
using System.Windows.Media;
using Translumo.Utils;

namespace Translumo.Controls
{
    /// <summary>
    /// Follows the cursor while the user drags a window or its edge. Mouse events are not enough: the window moves together with the cursor,
    /// and WPF skips events with the same position inside of the window
    /// </summary>
    internal sealed class CursorTracker
    {
        private Point _start;
        private Point _last;
        private Action<int, int> _onMoved;

        /// <param name="onMoved">Gets the distance from the start in device pixels</param>
        public void Start(Action<int, int> onMoved)
        {
            Stop();
            _start = _last = MonitorHelper.GetCursorPosition();
            _onMoved = onMoved;
            CompositionTarget.Rendering += OnRendering;
        }

        public void Stop()
        {
            if (_onMoved == null)
            {
                return;
            }

            CompositionTarget.Rendering -= OnRendering;
            // The button could be released after the last frame
            Update();
            _onMoved = null;
        }

        private void OnRendering(object sender, EventArgs e) => Update();

        private void Update()
        {
            var cursor = MonitorHelper.GetCursorPosition();
            if (cursor != _last)
            {
                _last = cursor;
                _onMoved(cursor.X - _start.X, cursor.Y - _start.Y);
            }
        }
    }
}
