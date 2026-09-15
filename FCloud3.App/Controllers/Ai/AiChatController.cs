using System.Text.Json;
using FCloud3.App.Models.COM;
using FCloud3.App.Services.Filters;
using FCloud3.App.Services.Utils;
using FCloud3.Services.Ai;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FCloud3.App.Controllers.Ai
{
    [Authorize]
    public class AiChatController(
        AiChatService aiChatService) : Controller
    {
        /// <summary>
        /// 流式获取 AI 建议。conversationId 为 null 时不保存历史（无状态模式，不支持断线重连）。
        /// resumeFromSeq：0 表示启动新生成；大于 0 表示断线重连，从该序号之后补发；
        /// 小于 0 表示仅探测并恢复进行中的生成（页面加载后调用）。
        /// </summary>
        [RateLimited(slidingWindowMs: 5000, maxCountWithin: 4)]
        public async Task GetSuggestions(
            int aiInstanceConfigId, string prompt, int? conversationId, int currentWikiItemId,
            int resumeFromSeq = 0, CancellationToken ct = default)
        {
            Response.ContentType = "application/x-ndjson; charset=utf-8";
            if (!conversationId.HasValue)
            {
                // 无状态模式：保持原有随请求生命周期生成的方式
                await foreach (var chunk in aiChatService.GetSuggestions(
                    aiInstanceConfigId, prompt, currentWikiItemId, ct))
                {
                    await WriteChunk(chunk);
                }
                return;
            }
            if (resumeFromSeq == 0)
            {
                // 新请求：启动 fire-and-forget 生成，客户端断线不影响后台任务
                if (!aiChatService.StartGeneration(aiInstanceConfigId, prompt,
                        conversationId.Value, currentWikiItemId, out var err))
                {
                    await WriteChunk(new AiChatChunk(err ?? "启动生成失败"));
                    return;
                }
            }
            // 订阅生成流（客户端断线时 ct 取消，仅结束订阅，生成继续）
            await foreach (var chunk in aiChatService.Subscribe(conversationId.Value,
                Math.Max(resumeFromSeq, 0), probe: resumeFromSeq < 0, ct))
            {
                await WriteChunk(chunk);
            }

            async Task WriteChunk(AiChatChunk chunk)
            {
                var json = JsonSerializer.Serialize(chunk) + "\n";
                await Response.WriteAsync(json, ct);
                await Response.Body.FlushAsync(ct);
            }
        }

        /// <summary>查询对话是否有进行中的 AI 生成，用于页面加载后恢复流式接收</summary>
        public IActionResult GetGenerationStatus(int conversationId)
        {
            var isGenerating = aiChatService.IsGenerating(conversationId, out var errmsg);
            if (errmsg is not null)
                return this.ApiFailedResp(errmsg);
            return this.ApiResp(new { isGenerating });
        }

        /// <summary>创建新对话</summary>
        public IActionResult CreateConversation(int aiInstanceConfigId, string? title, string? modelName, int currentWikiItemId)
        {
            var res = aiChatService.CreateConversation(aiInstanceConfigId, title, modelName, currentWikiItemId,
                out var conv, out var errmsg);
            if (!res)
                return this.ApiFailedResp(errmsg);
            return this.ApiResp(conv);
        }

        /// <summary>获取用户的对话列表</summary>
        public IActionResult GetConversations(int aiInstanceConfigId, bool includeArchived = false)
        {
            var list = aiChatService.GetConversations(aiInstanceConfigId, includeArchived, out var errmsg);
            if (list is null)
                return this.ApiFailedResp(errmsg);
            return this.ApiResp(list);
        }

        /// <summary>获取用户的已归档对话列表</summary>
        public IActionResult GetArchivedConversations(int aiInstanceConfigId)
        {
            var list = aiChatService.GetArchivedConversations(aiInstanceConfigId, out var errmsg);
            if (list is null)
                return this.ApiFailedResp(errmsg);
            return this.ApiResp(list);
        }

        /// <summary>设置对话顶置状态</summary>
        public IActionResult SetConversationPinned(int conversationId, bool isPinned)
        {
            var res = aiChatService.SetConversationPinned(conversationId, isPinned, out var errmsg);
            if (!res) return this.ApiFailedResp(errmsg);
            return this.ApiResp();
        }

        /// <summary>设置对话归档状态</summary>
        public IActionResult SetConversationArchived(int conversationId, bool isArchived)
        {
            var res = aiChatService.SetConversationArchived(conversationId, isArchived, out var errmsg);
            if (!res) return this.ApiFailedResp(errmsg);
            return this.ApiResp();
        }

        /// <summary>获取对话的完整消息列表</summary>
        public IActionResult GetMessages(int conversationId)
        {
            var messages = aiChatService.GetConversationMessages(conversationId, out var errmsg);
            if (messages is null)
                return this.ApiFailedResp(errmsg);
            return this.ApiResp(messages);
        }

        /// <summary>设置对话绑定的词条（wikiItemId 为 0 表示解除绑定）</summary>
        public IActionResult SetConversationWikiItem(int conversationId, int wikiItemId)
        {
            var res = aiChatService.SetConversationWikiItem(conversationId, wikiItemId, out var errmsg);
            if (!res) return this.ApiFailedResp(errmsg);
            return this.ApiResp();
        }

        /// <summary>获取指定词条的标题（AI 对话绑定展示用，不可访问时 title 为 null）</summary>
        public IActionResult GetWikiTitle(int wikiItemId)
        {
            var title = aiChatService.GetWikiTitleById(wikiItemId);
            return this.ApiResp(new { title });
        }

        /// <summary>重命名对话</summary>
        public IActionResult RenameConversation(int conversationId, string title)
        {
            var res = aiChatService.RenameConversation(conversationId, title, out var errmsg);
            if (!res) return this.ApiFailedResp(errmsg);
            return this.ApiResp();
        }

        /// <summary>删除对话</summary>
        public IActionResult DeleteConversation(int conversationId)
        {
            var res = aiChatService.DeleteConversation(conversationId, out var errmsg);
            if (!res) return this.ApiFailedResp(errmsg);
            return this.ApiResp();
        }
    }
}
