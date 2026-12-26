using FCloud3.Repos.Etc;
using FCloud3.Repos.Sys;

namespace FCloud3.App.Services.Middlewares
{
    /// <summary>
    /// 记录每个 HTTP 请求的路径、状态码、上下行字节与耗时，供后台站点状态统计。
    /// 记录失败不影响主流程。
    /// </summary>
    public class TrafficRecorderMiddleware
    {
        private readonly RequestDelegate _next;

        public TrafficRecorderMiddleware(RequestDelegate next)
        {
            _next = next;
        }

        public async Task InvokeAsync(HttpContext context, TrafficRecordRepo repo)
        {
            var start = MonotonicClock.Now();
            var reqBytes = context.Request.ContentLength ?? 0;
            var originalBody = context.Response.Body;
            var counting = new CountingWriteStream(originalBody);
            context.Response.Body = counting;

            try
            {
                await _next(context);
            }
            finally
            {
                context.Response.Body = originalBody;
                var elapsedMs = (int)(MonotonicClock.Now() - start).TotalMilliseconds;
                try
                {
                    var path = context.Request.Path.Value ?? "";
                    repo.Record(
                        path,
                        context.Request.Method,
                        context.Response.StatusCode,
                        reqBytes,
                        counting.WrittenBytes,
                        elapsedMs);
                }
                catch
                {
                    // 流量记录失败不中断请求
                }
            }
        }

        private sealed class CountingWriteStream : Stream
        {
            private readonly Stream _inner;
            public long WrittenBytes { get; private set; }

            public CountingWriteStream(Stream inner) => _inner = inner;

            public override bool CanRead => _inner.CanRead;
            public override bool CanSeek => _inner.CanSeek;
            public override bool CanWrite => _inner.CanWrite;
            public override long Length => _inner.Length;
            public override long Position { get => _inner.Position; set => _inner.Position = value; }

            public override void Write(byte[] buffer, int offset, int count)
            {
                WrittenBytes += count;
                _inner.Write(buffer, offset, count);
            }

            public override async Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
            {
                WrittenBytes += count;
                await _inner.WriteAsync(buffer, offset, count, cancellationToken);
            }

            public override Task FlushAsync(CancellationToken cancellationToken)
                => _inner.FlushAsync(cancellationToken);

            public override void Flush() => _inner.Flush();
            public override long Seek(long offset, SeekOrigin origin) => _inner.Seek(offset, origin);
            public override void SetLength(long value) => _inner.SetLength(value);
            public override int Read(byte[] buffer, int offset, int count) => _inner.Read(buffer, offset, count);
        }
    }
}
