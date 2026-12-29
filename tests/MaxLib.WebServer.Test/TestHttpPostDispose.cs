using System;
using System.IO;
using System.Threading.Tasks;
using MaxLib.WebServer.IO;
using MaxLib.WebServer.Post;
using Microsoft.VisualStudio.TestTools.UnitTesting;

#nullable enable

namespace MaxLib.WebServer.Test
{
    [TestClass]
    public class TestHttpPostDispose
    {
        private sealed class TrackingMemoryStream(byte[] buffer) : MemoryStream(buffer)
        {
            public bool IsDisposed { get; private set; }

            protected override void Dispose(bool disposing)
            {
                IsDisposed = true;
                base.Dispose(disposing);
            }
        }

        private sealed class FaultingPostData : IPostData
        {
            public string MimeType => "application/x-maxlib-faulting-test";

            public Task SetAsync(WebProgressTask task, ContentStream content, string args)
                => Task.FromException(new InvalidDataException("simulated parse failure"));

            public void Dispose()
            {
            }
        }

        private sealed class ThrowingDisposePostData : IPostData, IAsyncDisposable
        {
            public string MimeType => "application/x-maxlib-throwing-dispose-test";

            public Task SetAsync(WebProgressTask task, ContentStream content, string args)
                => Task.CompletedTask;

            public void Dispose()
                => throw new InvalidOperationException("simulated sync data dispose failure");

            public ValueTask DisposeAsync()
                => ValueTask.FromException(new InvalidOperationException("simulated async data dispose failure"));
        }

        [TestMethod]
        public async Task TestDisposeAsyncDisposesContentAndSwallowsReobservedParseFault()
        {
            const string mime = "application/x-maxlib-faulting-async";
            HttpPost.DataHandler[mime] = () => new FaultingPostData();
            try
            {
                var backing = new TrackingMemoryStream([1, 2, 3, 4]);
                var content = new ContentStream(new NetworkReader(backing), 4, TimeSpan.FromSeconds(30));
                var timeoutToken = content.TimeoutToken;
                var post = new HttpPost(new WebProgressTask(), content, mime);

                await Assert.ThrowsExactlyAsync<InvalidDataException>(() => post.DataAsync!).ConfigureAwait(false);

                await post.DisposeAsync().ConfigureAwait(false);

                Assert.IsTrue(backing.IsDisposed, "ContentStream reader must be disposed even when LazyData faulted");
                Assert.ThrowsExactly<ObjectDisposedException>(() => _ = timeoutToken.WaitHandle);
            }
            finally
            {
                HttpPost.DataHandler.Remove(mime);
            }
        }

        [TestMethod]
        public async Task TestDisposeDisposesContentAndSwallowsReobservedParseFault()
        {
            const string mime = "application/x-maxlib-faulting-sync";
            HttpPost.DataHandler[mime] = () => new FaultingPostData();
            try
            {
                var backing = new TrackingMemoryStream([1, 2, 3, 4]);
                var content = new ContentStream(new NetworkReader(backing), 4, TimeSpan.FromSeconds(30));
                var timeoutToken = content.TimeoutToken;
                var post = new HttpPost(new WebProgressTask(), content, mime);

                await Assert.ThrowsExactlyAsync<InvalidDataException>(() => post.DataAsync!).ConfigureAwait(false);

                post.Dispose();

                Assert.IsTrue(backing.IsDisposed, "ContentStream reader must be disposed even when LazyData faulted");
                Assert.ThrowsExactly<ObjectDisposedException>(() => _ = timeoutToken.WaitHandle);
            }
            finally
            {
                HttpPost.DataHandler.Remove(mime);
            }
        }

        [TestMethod]
        public async Task TestDisposeAsyncDisposesContentBeforePropagatingDataDisposalException()
        {
            const string mime = "application/x-maxlib-throwing-dispose-async";
            HttpPost.DataHandler[mime] = () => new ThrowingDisposePostData();
            try
            {
                var backing = new TrackingMemoryStream([1, 2, 3, 4]);
                var content = new ContentStream(new NetworkReader(backing), 4, TimeSpan.FromSeconds(30));
                var timeoutToken = content.TimeoutToken;
                var post = new HttpPost(new WebProgressTask(), content, mime);

                _ = await post.DataAsync!.ConfigureAwait(false);

                var ex = await Assert.ThrowsExactlyAsync<InvalidOperationException>(
                    () => post.DisposeAsync().AsTask()
                ).ConfigureAwait(false);

                Assert.AreEqual("simulated async data dispose failure", ex.Message);
                Assert.IsTrue(backing.IsDisposed, "ContentStream must still be disposed when IPostData.DisposeAsync throws");
                Assert.ThrowsExactly<ObjectDisposedException>(() => _ = timeoutToken.WaitHandle);
            }
            finally
            {
                HttpPost.DataHandler.Remove(mime);
            }
        }

        [TestMethod]
        public async Task TestDisposeDisposesContentBeforePropagatingDataDisposalException()
        {
            const string mime = "application/x-maxlib-throwing-dispose-sync";
            HttpPost.DataHandler[mime] = () => new ThrowingDisposePostData();
            try
            {
                var backing = new TrackingMemoryStream([1, 2, 3, 4]);
                var content = new ContentStream(new NetworkReader(backing), 4, TimeSpan.FromSeconds(30));
                var timeoutToken = content.TimeoutToken;
                var post = new HttpPost(new WebProgressTask(), content, mime);

                _ = await post.DataAsync!.ConfigureAwait(false);

                var ex = Assert.ThrowsExactly<InvalidOperationException>(() => post.Dispose());

                Assert.AreEqual("simulated sync data dispose failure", ex.Message);
                Assert.IsTrue(backing.IsDisposed, "ContentStream must still be disposed when IPostData.Dispose throws");
                Assert.ThrowsExactly<ObjectDisposedException>(() => _ = timeoutToken.WaitHandle);
            }
            finally
            {
                HttpPost.DataHandler.Remove(mime);
            }
        }
    }
}
