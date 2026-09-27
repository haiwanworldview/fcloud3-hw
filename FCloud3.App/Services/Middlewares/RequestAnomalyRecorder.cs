using Microsoft.Extensions.Logging;

namespace FCloud3.App.Services.Middlewares
{
    public class RequestAnomalyRecorder
    {
        private readonly RequestDelegate _next;
        public RequestAnomalyRecorder(RequestDelegate next)
        {
            _next = next;
        }
        public async Task InvokeAsync(HttpContext context, ILogger<RequestAnomalyRecorder> logger)
        {
            // GetSuggestions 是长轮询请求， hold 时间长属正常，放宽到 240 秒才记录
            var delay = context.Request.Path.StartsWithSegments("/api/AiChat/GetSuggestions")
                ? TimeSpan.FromSeconds(240)
                : TimeSpan.FromSeconds(10);
            CancellationTokenSource cts = new();
            var token = cts.Token;
            var record = Task.Run(async() =>
            {
                await Task.Delay(delay);
                if (!token.IsCancellationRequested)
                {
                    var path = context.Request.Path.ToString();
                    var query = context.Request.QueryString.ToString();
                    logger.LogCritical("[长时间无响应]{path} {query}", path, query);
                }
            });
            await _next(context);
            cts.Cancel();
        }
    }
}