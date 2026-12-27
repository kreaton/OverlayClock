using System;
using System.Threading;

namespace OverlayClock.Services
{
    /// <summary>
    /// Lets only one clock run at a time: two would ring twice and overwrite each other's settings.
    /// Starting it again asks the one that is running to show itself.
    /// </summary>
    internal static class SingleInstance
    {
        private static EventWaitHandle? _showRequest;

        /// <summary>True if this is the only copy; otherwise tells the running one to show itself and returns false.</summary>
        public static bool TryClaim()
        {
            // Local: one for each signed-in user
            _showRequest = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\Kreaton.OverlayClock.Show", out bool isFirst);
            if (!isFirst) _showRequest.Set();
            return isFirst;
        }

        /// <summary>Calls <paramref name="show"/>, on a background thread, each time another copy is started.</summary>
        public static void OnShowRequested(Action show)
        {
            if (_showRequest != null)
                ThreadPool.RegisterWaitForSingleObject(_showRequest, (_, _) => show(), null, Timeout.Infinite, executeOnlyOnce: false);
        }
    }
}
