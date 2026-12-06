// SPDX-License-Identifier: BSD-2-Clause

using System;
using System.Threading;
using System.Threading.Tasks;

namespace RuneUO.Game.UI.Gumps
{
    // Requests and result consumption belong to the game thread. The worker only prepares data.
    internal sealed class WorldMapLoadQueue<T>
    {
        private Task<T> _work;
        private int _generation;
        private bool _pending;

        public bool IsLoading => _pending;

        public void Start(Func<Func<bool>, T> prepare)
        {
            int generation = Interlocked.Increment(ref _generation);
            bool IsCurrent() => Volatile.Read(ref _generation) == generation;
            Task<T> previous = _work;
            _work = Task.Run(async () =>
            {
                if (previous != null)
                {
                    try { await previous.ConfigureAwait(false); }
                    catch (Exception) { /* Superseded: its outcome cannot be published. */ }
                }
                return IsCurrent() ? prepare(IsCurrent) : default;
            });
            _pending = true;
        }

        public void Cancel()
        {
            Interlocked.Increment(ref _generation);
            _pending = false;
        }

        public Task<T> TakeCompleted()
        {
            if (!_pending || !_work.IsCompleted)
                return null;

            _pending = false;
            Task<T> completed = _work;
            _work = null;
            return completed;
        }
    }
}
