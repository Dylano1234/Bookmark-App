using System.Diagnostics;

namespace Bookmark_App.CloudSync
{
    public sealed class SyncDebounceScheduler : IDisposable
    {
        private readonly TimeSpan _debounceDelay;
        private readonly TimeSpan _maxWait;

        private readonly Func<CancellationToken, Task> _syncActionAsync;

        private readonly object _gate = new();

        private CancellationTokenSource? _debounceCts;
        private CancellationTokenSource? _maxWaitCts;
        private Stopwatch? _maxWaitStopwatch;
        private Task? _currentSyncTask;

        private bool _maxWaitRunning;
        private bool _syncInProgress;
        private bool _pendingChangeWhileSyncing;
        private long _debounceGeneration;
        private long _progressUpdateVersion;

        private bool _disposed;

        public event Action<double?, long>? DebounceProgressChanged;

        /// <summary>
        /// Exposed to allow callers to detect if a sync is currently running.
        /// </summary>
        public bool IsSyncInProgress
        {
            get
            {
                lock (_gate)
                {
                    return _syncInProgress;
                }
            }
        }

        public SyncDebounceScheduler(
            Func<CancellationToken, Task> syncActionAsync,
            TimeSpan? debounceDelay = null,
            TimeSpan? maxWait = null)
        {
            _syncActionAsync = syncActionAsync ?? throw new ArgumentNullException(nameof(syncActionAsync));
            _debounceDelay = debounceDelay ?? TimeSpan.FromSeconds(20);
            _maxWait = maxWait ?? TimeSpan.FromMinutes(2);
        }

        /// <summary>
        /// Call this after any successful INSERT/UPDATE/DELETE.
        /// Starts/Resets the 20s debounce timer.
        /// Starts the 2m max-wait timer if it wasn't already running.
        /// </summary>
        public void NotifyDbChanged()
        {
            ThrowIfDisposed();

            CancellationTokenSource debounceLocal;
            CancellationTokenSource? maxWaitLocalToStart = null;
            long debounceGeneration;

            lock (_gate)
            {
                // If a sync is currently running, just remember that new changes happened.
                if (_syncInProgress)
                {
                    _pendingChangeWhileSyncing = true;
                }

                // Reset debounce timer
                _debounceCts?.Cancel();
                _debounceCts?.Dispose();
                _debounceCts = new CancellationTokenSource();
                debounceLocal = _debounceCts;
                debounceGeneration = ++_debounceGeneration;

                // Start max-wait timer only once per "burst"
                if (!_maxWaitRunning)
                {
                    _maxWaitRunning = true;
                    _maxWaitCts?.Cancel();
                    _maxWaitCts?.Dispose();
                    _maxWaitCts = new CancellationTokenSource();
                    _maxWaitStopwatch = Stopwatch.StartNew();
                    maxWaitLocalToStart = _maxWaitCts;
                }
            }

            // Fire-and-forget timers (they call SyncAsync when they win).
            _ = DebounceTimerAsync(debounceLocal.Token, debounceGeneration);

            if (maxWaitLocalToStart != null)
                _ = MaxWaitTimerAsync(maxWaitLocalToStart.Token);
        }

        /// <summary>
        /// Manual "Sync now". Cancels timers and runs sync immediately.
        /// If a sync is already in progress, waits for it to complete.
        /// </summary>
        public async Task SyncNowAsync(CancellationToken ct = default)
        {
            ThrowIfDisposed();
            
            CancelTimers();

            // Wait for any ongoing sync to complete first
            Task? taskToAwait = null;
            lock (_gate)
            {
                if (_syncInProgress && _currentSyncTask != null)
                {
                    taskToAwait = _currentSyncTask;
                }
            }

            if (taskToAwait != null)
            {
                try
                {
                    await taskToAwait;
                }
                catch
                {
                    // Sync failed, but we still want to continue
                }
            }

            // Exit may have been cancelled while waiting for an existing upload.
            ct.ThrowIfCancellationRequested();
            await TriggerSyncAsync(ct);
        }

        private async Task DebounceTimerAsync(CancellationToken ct, long debounceGeneration)
        {
            var stopwatch = Stopwatch.StartNew();
            var updateInterval = TimeSpan.FromMilliseconds(50);

            try
            {
                while (stopwatch.Elapsed < _debounceDelay)
                {
                    var remaining = _debounceDelay - stopwatch.Elapsed;
                    lock (_gate)
                    {
                        if (_maxWaitStopwatch is not null)
                        {
                            var maxWaitRemaining = _maxWait - _maxWaitStopwatch.Elapsed;
                            if (maxWaitRemaining < remaining)
                            {
                                remaining = maxWaitRemaining;
                            }
                        }
                    }

                    var progress = 1 - remaining.TotalMilliseconds / _debounceDelay.TotalMilliseconds;
                    PublishDebounceProgress(Math.Clamp(progress, 0, 1), debounceGeneration, ct);

                    var debounceRemaining = _debounceDelay - stopwatch.Elapsed;
                    await Task.Delay(debounceRemaining < updateInterval ? debounceRemaining : updateInterval, ct);
                }

                await TriggerSyncAsync(CancellationToken.None, debounceGeneration);
            }
            catch (OperationCanceledException) { }
        }

        private async Task MaxWaitTimerAsync(CancellationToken ct)
        {
            try
            {
                await Task.Delay(_maxWait, ct);
                await TriggerSyncAsync(CancellationToken.None);
            }
            catch (OperationCanceledException) { }
        }

        private async Task TriggerSyncAsync(CancellationToken externalCt, long? expectedDebounceGeneration = null)
        {
            // Ensure only one sync runs at a time.
            lock (_gate)
            {
                if ((expectedDebounceGeneration.HasValue && expectedDebounceGeneration.Value != _debounceGeneration) || _syncInProgress)
                    return;

                _syncInProgress = true;
            }

            try
            {
                // Cancel timers for this burst
                CancelTimers();

                // Create a task for the sync and store it
                var syncTask = _syncActionAsync(externalCt);
                lock (_gate)
                {
                    _currentSyncTask = syncTask;
                }

                // Run actual sync (snapshot+manifest+upload)
                await syncTask;
            }
            finally
            {
                bool runAgain = false;

                lock (_gate)
                {
                    _syncInProgress = false;
                    _currentSyncTask = null;

                    // If changes happened while syncing, schedule another burst.
                    if (_pendingChangeWhileSyncing)
                    {
                        _pendingChangeWhileSyncing = false;
                        runAgain = true;
                        _maxWaitRunning = false; // allow a new max-wait window
                    }
                }

                if (runAgain)
                {
                    // Start new burst immediately with a normal Notify call
                    NotifyDbChanged();
                }
                else
                {
                    // Burst completed
                    lock (_gate)
                    {
                        _maxWaitRunning = false;
                    }
                }
            }
        }

        private void CancelTimers()
        {
            long progressUpdateVersion;
            lock (_gate)
            {
                _debounceGeneration++;
                progressUpdateVersion = ++_progressUpdateVersion;
                _debounceCts?.Cancel();
                _debounceCts?.Dispose();
                _debounceCts = null;

                _maxWaitCts?.Cancel();
                _maxWaitCts?.Dispose();
                _maxWaitCts = null;
                _maxWaitStopwatch = null;

                _maxWaitRunning = false;
            }

            DebounceProgressChanged?.Invoke(null, progressUpdateVersion);
        }

        private void PublishDebounceProgress(double progress, long debounceGeneration, CancellationToken ct)
        {
            long progressUpdateVersion;
            lock (_gate)
            {
                if (ct.IsCancellationRequested || debounceGeneration != _debounceGeneration)
                {
                    return;
                }

                progressUpdateVersion = ++_progressUpdateVersion;
            }

            DebounceProgressChanged?.Invoke(progress, progressUpdateVersion);
        }

        private void ThrowIfDisposed()
        {
            if (_disposed) throw new ObjectDisposedException(nameof(SyncDebounceScheduler));
        }

        public void Dispose()
        {
            lock (_gate)
            {
                if (_disposed)
                    return;

                _disposed = true;
                _debounceCts?.Dispose();
                _maxWaitCts?.Dispose();
            }
        }
    }
}
