using System.Runtime.CompilerServices;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;

namespace FCloud3.Services.Ai
{
    /// <summary>
    /// 单轮 AI 生成（<see cref="AiChatService.StartGeneration"/>）的上下文捕获器（问题清单 15）：作为流式中间件挂在
    /// UseFunctionInvocation 内侧，能观察到工具调用循环中每次实际发出的请求。
    /// 当某次响应以最终答复（非工具调用）正常结束时，把"请求消息 + 响应消息"
    /// 完整写入 <see cref="AiConversationContextCache"/>，供下一轮直接复用。
    /// 中途取消/失败时流抛异常，不会执行写入；以工具调用收尾（后续迭代中断）会产生
    /// 悬挂 tool_call，同样不写入。
    /// </summary>
    internal class ConversationContextCapture(
        AiConversationContextCache cache,
        int conversationId,
        string modelName,
        string systemPrompt,
        string apiBaseUrl,
        int expectedDbMessageCount,
        ILogger? logger)
    {
        public async IAsyncEnumerable<ChatResponseUpdate> ProcessStreaming(
            IEnumerable<ChatMessage> messages, ChatOptions? options, IChatClient next,
            [EnumeratorCancellation] CancellationToken ct)
        {
            // 过滤掉注入的绑定词条上下文消息：它是每轮生成前临时拼入的（不在 DB 历史中），
            // 若随缓存写回，下一轮命中缓存后会再注入一份，导致词条内容在上下文中逐轮翻倍
            var requestSnapshot = messages.Where(m => !AiChatService.IsWikiContextMessage(m)).ToList();
            List<ChatResponseUpdate> updates = [];
            await foreach (var update in next.GetStreamingResponseAsync(
                AiChatService.PrepareMessagesForProvider(messages, logger), options, ct))
            {
                updates.Add(update);
                yield return update;
            }
            var response = updates.ToChatResponse();
            if (response.FinishReason == ChatFinishReason.ToolCalls ||
                response.Messages.Any(m => m.Contents.Any(c => c is FunctionCallContent)))
                yield break;
            var full = requestSnapshot.Concat(response.Messages).ToList();
            cache.Set(conversationId, new(full, modelName, systemPrompt, apiBaseUrl,
                expectedDbMessageCount, DateTime.Now));
            logger?.LogDebug("已缓存对话 {ConversationId} 的完整上下文（{Count} 条消息）",
                conversationId, full.Count);
        }
    }
}
