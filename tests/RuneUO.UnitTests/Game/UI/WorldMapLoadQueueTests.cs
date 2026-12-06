// SPDX-License-Identifier: BSD-2-Clause

using System;
using System.Threading;
using System.Threading.Tasks;
using RuneUO.Game.UI.Gumps;
using Xunit;

namespace RuneUO.UnitTests.Game.UI
{
    public class WorldMapLoadQueueTests
    {
        private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

        [Fact]
        public async Task RapidFacetChangesPublishOnlyTheNewestRequest()
        {
            var queue = new WorldMapLoadQueue<string>();
            var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var allowFirstToFinish = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            bool obsoleteWorkerRan = false;
            bool firstSawCancellation = false;

            queue.Start(isCurrent =>
            {
                started.SetResult();
                allowFirstToFinish.Task.WaitAsync(Timeout).GetAwaiter().GetResult();
                firstSawCancellation = !isCurrent();
                return "first";
            });
            await started.Task.WaitAsync(Timeout);

            queue.Start(_ =>
            {
                obsoleteWorkerRan = true;
                return "second";
            });
            queue.Start(_ => "third");

            Assert.True(queue.IsLoading);
            Assert.Null(queue.TakeCompleted());
            allowFirstToFinish.SetResult();

            Assert.Equal("third", await TakeResult(queue));
            Assert.True(firstSawCancellation);
            Assert.False(obsoleteWorkerRan);
            Assert.False(queue.IsLoading);
            Assert.Null(queue.TakeCompleted());
        }

        [Fact]
        public async Task ClosingTheGumpSuppressesItsPendingResult()
        {
            var queue = new WorldMapLoadQueue<string>();
            var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var allowFirstToFinish = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            queue.Start(_ =>
            {
                started.SetResult();
                allowFirstToFinish.Task.WaitAsync(Timeout).GetAwaiter().GetResult();
                return "closed";
            });
            await started.Task.WaitAsync(Timeout);
            queue.Cancel();
            allowFirstToFinish.SetResult();

            Assert.False(queue.IsLoading);
            Assert.Null(queue.TakeCompleted());
            queue.Start(_ => "reopened");
            Assert.Equal("reopened", await TakeResult(queue));
        }

        [Fact]
        public async Task FailureInAnObsoleteRequestDoesNotBlockTheNextRequest()
        {
            var queue = new WorldMapLoadQueue<string>();
            queue.Start(_ => throw new InvalidOperationException());
            queue.Start(_ => "latest");
            Assert.Equal("latest", await TakeResult(queue));
        }

        private static async Task<string> TakeResult(WorldMapLoadQueue<string> queue)
        {
            using var timeout = new CancellationTokenSource(Timeout);
            while (!timeout.IsCancellationRequested)
            {
                if (queue.TakeCompleted() is { } result)
                    return await result;

                await Task.Delay(1, timeout.Token);
            }

            throw new TimeoutException();
        }
    }
}
