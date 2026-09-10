using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Threading.Channels;
using FCloud3.Entities.Ai;
using FCloud3.Repos.Ai;
using FCloud3.Repos.Wiki;
using FCloud3.Services.Identities;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using OpenAI;
using System.ClientModel;

namespace FCloud3.Services.Ai
{
    public class AiChatService(
        AiInstanceConfigService configService,
        AiToolService toolService,
        AiConversationRepo conversationRepo,
        AiMessageRepo messageRepo,
        AiUsageRecorder usageRecorder,
        AiUsageService usageService,
        WikiItemRepo wikiItemRepo,
        AiConversationContextCache contextCache,
        IOperatingUserIdProvider userIdProvider,
        ILogger<AiChatService> logger)
    {
        private readonly int _userId = userIdProvider.Get();

        private const string fixedInitPrompt =
            "你是一个wiki创作助手，可以帮助用户改进作品内容，提供创作建议" +
            "（不要混淆：上下文中的“wiki”，指的是用户在私有环境中创作的内容，而不是官方Wikipedia内容）。" +
            "可使用以下工具辅助创作：" +
            "search_wiki 根据关键词搜索词条，返回每个词条的标题、路径名、总段落数量、总文本量（粗略估计值）；" +
            "get_wiki_content 按路径名获取词条全文，适合较小的词条；" +
            "get_wiki_para_list 查看词条的段落目录；" +
            "get_wiki_paras 按目录获取词条的部分段落。" +
            "建议：段落数超过 10 或总文本量超过 5000 的较大词条，先用 get_wiki_para_list 查看目录，" +
            "再按需用 get_wiki_paras 获取部分段落；较小的词条直接用 get_wiki_content 获取全文。" +
            "set_conversation_title 在用户的问题或指令有明确含义时设置尽量简短的对话主题，最多调用一次。";

        /// <summary>
        /// 获取 AI 建议。conversationId 为 null 时不保存历史（无状态模式）。
        /// </summary>
        public async IAsyncEnumerable<AiChatChunk> GetSuggestions(
            int aiInstanceConfigId, string userPrompt, int? conversationId,
            int currentWikiItemId, [EnumeratorCancellation] CancellationToken ct)
        {
            var config = configService.GetConfig(aiInstanceConfigId, out var errmsg);
            if (config is null)
            {
                yield return new AiChatChunk(errmsg ?? "无法获取 AI 配置");
                yield break;
            }
            if (config is null || !config.Enabled || string.IsNullOrEmpty(config.ApiKey))
            {
                yield return new AiChatChunk("AI 功能未启用或配置不完整");
                yield break;
            }
            var ext = AiInstanceExtendedConfig.FromJson(config.ExtendedConfig);

            // 检查AI实例日限额
            if (ext.DailyTokenLimit > 0)
            {
                var todayUsage = usageService.GetConfigUsage(config.Id, DateTime.Now.Date);
                if (todayUsage >= ext.DailyTokenLimit)
                {
                    yield return new AiChatChunk("本AI实例今日用量已达上限，请联系管理员");
                    yield break;
                }
            }

            // 检查AI实例月限额
            if (ext.MonthlyTokenLimit > 0)
            {
                var monthStart = new DateTime(DateTime.Now.Year, DateTime.Now.Month, 1);
                var monthUsage = usageService.GetConfigUsage(config.Id, monthStart);
                if (monthUsage >= ext.MonthlyTokenLimit)
                {
                    yield return new AiChatChunk("本AI实例本月用量已达上限，请联系管理员");
                    yield break;
                }
            }

            var systemPrompt = fixedInitPrompt;
            // 构建消息列表
            if (!string.IsNullOrWhiteSpace(ext.SystemPrompt))
            {
                systemPrompt += "以下为用户提供的初始化prompt：" + ext.SystemPrompt;
            }
            var messages = new List<ChatMessage>();

            string? effectiveModelName = ext.DefaultModelName;

            // 加载对话历史（如果有）
            List<AiMessage> history = [];
            ConversationContextCapture? contextCapture = null;
            if (conversationId.HasValue)
            {
                var conv = conversationRepo.GetById(conversationId.Value);
                if (conv is null || conv.UserId != _userId || conv.AiInstanceConfigId != aiInstanceConfigId)
                {
                    yield return new AiChatChunk("对话不存在或无权限访问");
                    yield break;
                }
                effectiveModelName = conv.ModelName ?? ext.DefaultModelName;
                history = messageRepo.GetByConversationId(conversationId.Value);
                if (ext.MaxContextMessages > 0 && history.Count >= ext.MaxContextMessages)
                {
                    yield return new AiChatChunk($"本对话已达到消息数上限（{ext.MaxContextMessages}条），请新建对话继续");
                    yield break;
                }

                // 优先复用上一轮实际发送给供应商的完整上下文（问题清单 15），
                // 未命中或已失效（漂移）时回退为 DB 纯文本回放
                if (effectiveModelName is not null &&
                    contextCache.TryGet(conversationId.Value, effectiveModelName, systemPrompt,
                        ext.ApiBaseUrl ?? "", history.Count, out var cached) && cached is not null)
                {
                    messages.AddRange(cached);
                    logger.LogDebug("对话 {ConversationId} 命中上下文缓存，复用 {Count} 条消息",
                        conversationId.Value, cached.Count);
                }
                else
                {
                    messages.Add(new ChatMessage(ChatRole.System, systemPrompt));
                    foreach (var h in history)
                    {
                        // 空消息（如未产生任何文本的失败回复）在上下文中是非法的，跳过
                        if (string.IsNullOrWhiteSpace(h.Content))
                            continue;
                        messages.Add(ConvertToChatMessage(h));
                    }
                }

                // 本轮流式正常结束后，捕获器会把完整上下文写回缓存；
                // +2 为本轮将保存的用户消息与 AI 回复，供下一轮做漂移校验
                contextCapture = new(contextCache, conversationId.Value, effectiveModelName ?? "",
                    systemPrompt, ext.ApiBaseUrl ?? "", history.Count + 2, logger);
            }
            else
            {
                messages.Add(new ChatMessage(ChatRole.System, systemPrompt));
            }

            if (string.IsNullOrEmpty(effectiveModelName))
            {
                yield return new AiChatChunk("模型名称未设置");
                yield break;
            }

            // 构建 OpenAI 兼容端点的聊天客户端
            IChatClient chatClient = CreateChatClient(config.ApiKey, ext.ApiBaseUrl!, effectiveModelName);

            // 如果有当前词条编辑上下文，注入词条内容
            string? currentWikiPathName = null;
            if (currentWikiItemId > 0)
            {
                // TODO: 需要通过 WikiItemRepo 根据 Id 获取 pathName
                // 临时保留 pathName 用于工具调用，不在数据库中存储
                currentWikiPathName = GetWikiPathNameById(currentWikiItemId);
                if (currentWikiPathName is not null)
                {
                    var content = toolService.GetWikiContent(currentWikiPathName);
                    if (content is not null)
                    {
                        messages.Add(new ChatMessage(ChatRole.User,
                            $"当前正在编辑的词条内容：\n```\n{content}\n```"));
                    }
                }
            }

            messages.Add(new ChatMessage(ChatRole.User, userPrompt));

            // 定义工具
            var options = new ChatOptions
            {
                ModelId = effectiveModelName,
                Tools =
                [
                    AIFunctionFactory.Create(toolService.GetWikiContent, name: "get_wiki_content"),
                    AIFunctionFactory.Create(toolService.GetWikiParaList, name: "get_wiki_para_list"),
                    AIFunctionFactory.Create(toolService.GetWikiParas, name: "get_wiki_paras"),
                    AIFunctionFactory.Create(toolService.SearchWiki, name: "search_wiki",
                        description: "根据关键词搜索词条，返回每个词条的标题、路径名、总段落数量、总文本量（粗略估计值）"),
                    AIFunctionFactory.Create(
                        (string title) => toolService.SetConversationTitle(conversationId, title),
                        name: "set_conversation_title",
                        description: "如果用户的问题或指令有明确含义，则使用本工具设置尽量简短的对话主题描述")
                ]
            };

            // 启用工具调用中间件；内侧再包一层供应商兼容性修正 + 上下文捕获中间件
            // （修正见 PrepareMessagesForProvider / 问题清单 14，捕获见 ConversationContextCapture / 问题清单 15）
            chatClient = chatClient.AsBuilder()
                .UseFunctionInvocation()
                .Use(
                    (IEnumerable<ChatMessage> msgs, ChatOptions? opts, IChatClient next, CancellationToken ct) =>
                        next.GetResponseAsync(PrepareMessagesForProvider(msgs, logger), opts, ct),
                    (IEnumerable<ChatMessage> msgs, ChatOptions? opts, IChatClient next, CancellationToken ct) =>
                        contextCapture is not null
                            ? contextCapture.ProcessStreaming(msgs, opts, next, ct)
                            : next.GetStreamingResponseAsync(PrepareMessagesForProvider(msgs, logger), opts, ct))
                .Build();

            var streamingContext = new StreamingContext();
            var channel = Channel.CreateUnbounded<AiChatChunk>();
            var stopwatch = Stopwatch.StartNew();

            _ = Task.Run(async () =>
            {
                try
                {
                    await foreach (var update in chatClient.GetStreamingResponseAsync(messages, options, ct))
                    {
                        streamingContext.FullResponse += update.Text ?? "";
                        if (update.FinishReason is not null)
                            streamingContext.FinishReason = update.FinishReason.ToString();
                        if (update.Contents is not null)
                        {
                            foreach (var content in update.Contents)
                            {
                                if (content is FunctionCallContent fc && !string.IsNullOrEmpty(fc.Name))
                                {
                                    var args = fc.Arguments is not null
                                        ? System.Text.Json.JsonSerializer.Serialize(fc.Arguments)
                                        : "";
                                    streamingContext.ToolCalls.Add(new AiToolCallInfo(fc.Name, args,
                                        streamingContext.FullResponse.Length));
                                }
                            }
                        }
                        await channel.Writer.WriteAsync(new AiChatChunk(
                            update.Text ?? "",
                            streamingContext.ToolCalls.Count > 0 ? streamingContext.ToolCalls : null), ct);
                    }
                    streamingContext.Success = true;
                }
                catch (OperationCanceledException)
                {
                    // 用户取消不记为失败
                }
                catch (Exception ex)
                {
                    streamingContext.Success = false;
                    streamingContext.ErrorMessage = ex.Message;
                    await channel.Writer.WriteAsync(new AiChatChunk("", null, ex.Message), ct);
                }
                finally
                {
                    stopwatch.Stop();
                    streamingContext.DurationMs = (int)stopwatch.ElapsedMilliseconds;
                    streamingContext.InputTokenCount = AiUsageRecorder.EstimateTokens(messages);
                    streamingContext.OutputTokenCount = EstimateOutputTokens(streamingContext.FullResponse);
                    channel.Writer.Complete();
                }
            }, ct);

            await foreach (var chunk in channel.Reader.ReadAllAsync(ct))
            {
                yield return chunk;
            }

            if (!streamingContext.Success)
            {
                if (conversationId.HasValue)
                {
                    var toolCallsJson = streamingContext.ToolCalls.Count > 0
                        ? System.Text.Json.JsonSerializer.Serialize(streamingContext.ToolCalls)
                        : null;
                    SaveMessages(conversationId.Value, userPrompt, streamingContext.FullResponse,
                        effectiveModelName, AiMessageStatus.Failed, streamingContext.ErrorMessage,
                        streamingContext.DurationMs, streamingContext.FinishReason,
                        streamingContext.InputTokenCount, streamingContext.OutputTokenCount, toolCallsJson);
                }
                usageRecorder.RecordWithFallback(_userId, config.Id, effectiveModelName,
                    messages, streamingContext.FullResponse, false, userPrompt[..Math.Min(100, userPrompt.Length)],
                    currentWikiItemId, conversationId, null, streamingContext.DurationMs);
                yield break;
            }

            // 保存消息到数据库（如果有 conversationId）
            if (conversationId.HasValue)
            {
                var toolCallsJson = streamingContext.ToolCalls.Count > 0
                    ? System.Text.Json.JsonSerializer.Serialize(streamingContext.ToolCalls)
                    : null;
                if (!SaveMessages(conversationId.Value, userPrompt, streamingContext.FullResponse,
                    effectiveModelName, AiMessageStatus.Received, null,
                    streamingContext.DurationMs, streamingContext.FinishReason,
                    streamingContext.InputTokenCount, streamingContext.OutputTokenCount, toolCallsJson))
                {
                    yield return new AiChatChunk("保存消息失败，可能是内容过长");
                    yield break;
                }
            }

            // 记录用量（流式无 Usage，使用本地估算）
            var promptSummary = userPrompt[..Math.Min(100, userPrompt.Length)];
            usageRecorder.RecordWithFallback(_userId, config.Id, effectiveModelName,
                messages, streamingContext.FullResponse, true, promptSummary, currentWikiItemId,
                conversationId, null, streamingContext.DurationMs);
        }

        /// <summary>创建新对话</summary>
        public bool CreateConversation(int aiInstanceConfigId, string? title, string? modelName,
            int currentWikiItemId, out AiConversation? conversation, out string? errmsg)
        {
            conversation = null;
            var config = configService.GetConfig(aiInstanceConfigId, out errmsg);
            if (config is null)
                return false;

            conversation = new AiConversation
            {
                UserId = _userId,
                AiInstanceConfigId = aiInstanceConfigId,
                Title = title,
                ModelName = string.IsNullOrWhiteSpace(modelName) ? null : modelName,
                CurrentWikiItemId = currentWikiItemId,
                MessageCount = 0
            };
            return conversationRepo.TryAddConversation(conversation, out errmsg);
        }

        /// <summary>获取用户的对话列表。aiInstanceConfigId 小于等于 0 时不限实例，返回该用户所有对话</summary>
        public List<AiConversation>? GetConversations(int aiInstanceConfigId, bool includeArchived, out string? errmsg)
        {
            if (aiInstanceConfigId <= 0)
            {
                errmsg = null;
                if (includeArchived)
                    return conversationRepo.GetByUserWithArchived(_userId);
                return conversationRepo.GetByUser(_userId);
            }
            var config = configService.GetConfig(aiInstanceConfigId, out errmsg);
            if (config is null)
                return null;
            errmsg = null;
            if (includeArchived)
                return conversationRepo.GetByUserAndConfigWithArchived(_userId, aiInstanceConfigId);
            return conversationRepo.GetByUserAndConfig(_userId, aiInstanceConfigId);
        }

        /// <summary>获取用户已归档的对话列表。aiInstanceConfigId 小于等于 0 时不限实例</summary>
        public List<AiConversation>? GetArchivedConversations(int aiInstanceConfigId, out string? errmsg)
        {
            if (aiInstanceConfigId <= 0)
            {
                errmsg = null;
                return conversationRepo.GetArchivedByUser(_userId);
            }
            var config = configService.GetConfig(aiInstanceConfigId, out errmsg);
            if (config is null)
                return null;
            errmsg = null;
            return conversationRepo.GetArchivedByUserAndConfig(_userId, aiInstanceConfigId);
        }

        /// <summary>获取对话的完整消息列表</summary>
        public List<AiChatMessageViewModel>? GetConversationMessages(int conversationId, out string? errmsg)
        {
            errmsg = null;
            var conv = conversationRepo.GetById(conversationId);
            if (conv is null)
            {
                errmsg = "对话不存在";
                return null;
            }
            if (conv.UserId != _userId)
            {
                errmsg = "无权查看该对话";
                return null;
            }
            return messageRepo.GetByConversationId(conversationId)
                .Select(AiChatMessageViewModel.FromEntity)
                .ToList();
        }

        /// <summary>重命名对话</summary>
        public bool RenameConversation(int conversationId, string title, out string? errmsg)
        {
            errmsg = null;
            var conv = conversationRepo.GetById(conversationId);
            if (conv is null)
            {
                errmsg = "对话不存在";
                return false;
            }
            if (conv.UserId != _userId)
            {
                errmsg = "无权修改该对话";
                return false;
            }
            conv.Title = title;
            return conversationRepo.TryUpdateConversation(conv, out errmsg);
        }

        /// <summary>设置对话顶置状态</summary>
        public bool SetConversationPinned(int conversationId, bool isPinned, out string? errmsg)
        {
            errmsg = null;
            var conv = conversationRepo.GetById(conversationId);
            if (conv is null)
            {
                errmsg = "对话不存在";
                return false;
            }
            if (conv.UserId != _userId)
            {
                errmsg = "无权修改该对话";
                return false;
            }
            conv.IsPinned = isPinned;
            return conversationRepo.TryUpdateConversation(conv, out errmsg);
        }

        /// <summary>设置对话归档状态</summary>
        public bool SetConversationArchived(int conversationId, bool isArchived, out string? errmsg)
        {
            errmsg = null;
            var conv = conversationRepo.GetById(conversationId);
            if (conv is null)
            {
                errmsg = "对话不存在";
                return false;
            }
            if (conv.UserId != _userId)
            {
                errmsg = "无权修改该对话";
                return false;
            }
            conv.IsArchived = isArchived;
            // 归档的对话自动取消置顶
            if (isArchived)
                conv.IsPinned = false;
            return conversationRepo.TryUpdateConversation(conv, out errmsg);
        }

        /// <summary>获取指定 OpenAI 兼容端点下的可用模型列表</summary>
        public async Task<(List<string>? Models, string? ErrorMessage)> GetAvailableModels(string apiBaseUrl, string apiKey)
        {
            if (string.IsNullOrWhiteSpace(apiBaseUrl) || string.IsNullOrWhiteSpace(apiKey))
                return (null, "API 地址和 Key 不能为空");

            try
            {
                var client = new OpenAIClient(
                    new ApiKeyCredential(apiKey),
                    new OpenAIClientOptions { Endpoint = new Uri(apiBaseUrl) });

                var modelClient = client.GetOpenAIModelClient();
                var result = await modelClient.GetModelsAsync();

                return (result.Value
                    .Select(m => m.Id)
                    .Where(id => !string.IsNullOrEmpty(id))
                    .OrderBy(id => id)
                    .ToList(), null);
            }
            catch (System.ClientModel.ClientResultException ex) when (ex.Status == 401)
            {
                return (null, "API Key 无效或已失效");
            }
            catch (System.ClientModel.ClientResultException ex) when (ex.Status == 404)
            {
                return (null, "API 地址不存在或该端点不支持获取模型列表");
            }
            catch (Exception ex)
            {
                return (null, $"获取模型列表失败：{ex.Message}");
            }
        }

        /// <summary>删除对话（软删除）</summary>
        public bool DeleteConversation(int conversationId, out string? errmsg)
        {
            errmsg = null;
            var conv = conversationRepo.GetById(conversationId);
            if (conv is null)
            {
                errmsg = "对话不存在";
                return false;
            }
            if (conv.UserId != _userId)
            {
                errmsg = "无权删除该对话";
                return false;
            }
            conversationRepo.RemoveConversation(conv);
            contextCache.Evict(conversationId);
            return true;
        }

        private static ChatMessage ConvertToChatMessage(AiMessage msg)
        {
            var role = msg.Role switch
            {
                AiMessageRole.System => ChatRole.System,
                AiMessageRole.User => ChatRole.User,
                AiMessageRole.Assistant => ChatRole.Assistant,
                AiMessageRole.Tool => ChatRole.Tool,
                _ => ChatRole.User
            };
            return new ChatMessage(role, msg.Content ?? "");
        }

        private bool SaveMessages(int conversationId, string userPrompt, string aiResponse,
            string modelName, AiMessageStatus aiStatus, string? errorMessage, int durationMs, string? finishReason,
            int inputTokenCount, int outputTokenCount, string? toolCallsJson = null)
        {
            var baseOrder = messageRepo.GetMaxOrder(conversationId);
            var addedCount = 0;

            // 保存用户消息
            var userMeta = new AiMessageGenerationMeta
            {
                ModelName = modelName,
                InputTokenCount = inputTokenCount,
                OutputTokenCount = 0
            };
            if (!messageRepo.TryAddMessage(new AiMessage
            {
                ConversationId = conversationId,
                Role = AiMessageRole.User,
                Content = userPrompt,
                Status = AiMessageStatus.Sent,
                GenerationMeta = userMeta.ToJson(),
                Order = baseOrder + 1
            }, out _))
                return false;
            addedCount++;

            // 保存 AI 回复
            var aiMeta = new AiMessageGenerationMeta
            {
                ModelName = modelName,
                ErrorMessage = errorMessage,
                DurationMs = durationMs,
                FinishReason = finishReason,
                InputTokenCount = 0,
                OutputTokenCount = outputTokenCount
            };
            if (!messageRepo.TryAddMessage(new AiMessage
            {
                ConversationId = conversationId,
                Role = AiMessageRole.Assistant,
                Content = aiResponse,
                ToolCalls = toolCallsJson,
                Status = aiStatus,
                GenerationMeta = aiMeta.ToJson(),
                Order = baseOrder + 2
            }, out _))
                return false;
            addedCount++;

            // 更新对话消息数和更新时间
            var conv = conversationRepo.Existing.First(x => x.Id == conversationId);
            conv.MessageCount += addedCount;
            return conversationRepo.TryUpdateConversation(conv, out _);
        }

        private static int EstimateOutputTokens(string text)
        {
            // 粗略估算：1 token ≈ 0.5 个字符
            int charCount = text.Length;
            return Math.Max(0, (int)(charCount * 0.5));
        }

        private string? GetWikiPathNameById(int wikiItemId)
        {
            var wiki = wikiItemRepo.GetById(wikiItemId);
            return wiki?.UrlPathName;
        }

        /// <summary>创建 OpenAI 兼容端点的聊天客户端；提取为 virtual 以便测试替换</summary>
        protected virtual IChatClient CreateChatClient(string apiKey, string apiBaseUrl, string modelName)
        {
            var openaiClient = new OpenAIClient(
                new ApiKeyCredential(apiKey),
                new OpenAIClientOptions { Endpoint = new Uri(apiBaseUrl) });
            return openaiClient.GetChatClient(modelName).AsIChatClient();
        }

        /// <summary>
        /// 发送前对消息做供应商兼容性修正：
        /// 1. 剥离空文本内容块：部分 OpenAI 兼容供应商（如 Kimi）会拒绝内容为空的 text 部分
        ///    （HTTP 400 "Invalid request: text content is empty"）。模型流式返回 tool_calls 时
        ///    偶尔会携带空字符串的 content delta，MEAI 会将其保留为空 TextContent，并在工具调用
        ///    循环中随 assistant 消息回传。仅当消息还有其他内容块时才剥离。
        ///    注意 TextReasoningContent 并非 TextContent 的子类，不会被误删。
        /// 2. 回传 reasoning_content：思考模型（如 kimi-k2-thinking）要求带 tool_calls 的
        ///    assistant 消息必须携带 reasoning_content，否则 HTTP 400
        ///    "thinking is enabled but reasoning_content is missing in assistant tool call message"。
        ///    MEAI 会把响应中的 reasoning_content 解析为 TextReasoningContent，但不会在请求中回传，
        ///    这里通过 RawRepresentation 透传机制补上（见 ToReasoningAssistantMessage）。
        /// </summary>
        internal static IEnumerable<ChatMessage> PrepareMessagesForProvider(
            IEnumerable<ChatMessage> messages, ILogger? logger = null)
        {
            foreach (var msg in messages)
            {
                var emptyTexts = msg.Contents.OfType<TextContent>()
                    .Where(t => string.IsNullOrWhiteSpace(t.Text))
                    .ToList();
                List<AIContent>? stripped = null;
                if (emptyTexts.Count > 0 && msg.Contents.Count > emptyTexts.Count)
                {
                    stripped = msg.Contents.Except(emptyTexts).ToList();
                    logger?.LogWarning(
                        "AI 请求中角色为 {Role} 的消息包含空文本内容块，已剥离（保留 {Count} 个内容块）",
                        msg.Role, stripped.Count);
                }
                IList<AIContent> contents = stripped ?? msg.Contents;

                // 思考模型的工具调用消息：把思考内容作为 reasoning_content 回传
                if (msg.Role == ChatRole.Assistant && contents.Any(c => c is FunctionCallContent))
                {
                    var reasoningParts = msg.Contents.OfType<TextReasoningContent>()
                        .Where(r => !string.IsNullOrWhiteSpace(r.Text))
                        .ToList();
                    if (reasoningParts.Count > 0)
                    {
                        yield return ToReasoningAssistantMessage(msg, contents,
                            string.Concat(reasoningParts.Select(r => r.Text)), logger);
                        continue;
                    }
                }

                if (stripped is not null)
                {
                    yield return new ChatMessage(msg.Role, stripped)
                    {
                        AuthorName = msg.AuthorName,
                        AdditionalProperties = msg.AdditionalProperties
                    };
                }
                else
                {
                    yield return msg;
                }
            }
        }

        /// <summary>
        /// 把含工具调用与思考内容的 assistant 消息转为 OpenAI SDK 的 AssistantChatMessage，
        /// 经 JsonPatch 写入 reasoning_content 后挂到 ChatMessage.RawRepresentation 上——
        /// MEAI 的 OpenAI 适配器对 RawRepresentation 已是 SDK 消息的情况会直接透传，
        /// reasoning_content 随之进入最终请求 JSON。
        /// </summary>
        private static ChatMessage ToReasoningAssistantMessage(
            ChatMessage msg, IList<AIContent> contents, string reasoningContent, ILogger? logger)
        {
            List<OpenAI.Chat.ChatMessageContentPart>? parts = null;
            List<OpenAI.Chat.ChatToolCall>? toolCalls = null;
            foreach (var content in contents)
            {
                switch (content)
                {
                    case FunctionCallContent fc:
                        (toolCalls ??= []).Add(OpenAI.Chat.ChatToolCall.CreateFunctionToolCall(
                            fc.CallId, fc.Name,
                            BinaryData.FromBytes(System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(fc.Arguments))));
                        break;
                    case TextContent tc when !string.IsNullOrWhiteSpace(tc.Text):
                        (parts ??= []).Add(OpenAI.Chat.ChatMessageContentPart.CreateTextPart(tc.Text));
                        break;
                }
            }

            OpenAI.Chat.AssistantChatMessage assistant =
                parts is not null ? new(parts) :
                toolCalls is not null ? new(toolCalls) :
                new(OpenAI.Chat.ChatMessageContentPart.CreateTextPart(string.Empty));
            if (parts is not null && toolCalls is not null)
            {
                foreach (var tc in toolCalls)
                    assistant.ToolCalls.Add(tc);
            }
#pragma warning disable SCME0001 // JsonPatch 为实验性 API，用于写入供应商扩展字段 reasoning_content
            assistant.Patch.Set("$.reasoning_content"u8, reasoningContent);
#pragma warning restore SCME0001
            logger?.LogDebug("已在 assistant 工具调用消息上回传 reasoning_content（{Length} 字符）", reasoningContent.Length);
            return new ChatMessage(ChatRole.Assistant, contents)
            {
                AuthorName = msg.AuthorName,
                AdditionalProperties = msg.AdditionalProperties,
                RawRepresentation = assistant
            };
        }

        private class StreamingContext
        {
            public string FullResponse { get; set; } = "";
            public List<AiToolCallInfo> ToolCalls { get; set; } = [];
            public string? FinishReason { get; set; }
            public bool Success { get; set; } = true;
            public string? ErrorMessage { get; set; }
            public int DurationMs { get; set; }
            public int InputTokenCount { get; set; }
            public int OutputTokenCount { get; set; }
        }
    }

    public record AiChatChunk(string Text, List<AiToolCallInfo>? ToolCalls = null, string? Error = null);
    /// <summary>
    /// TextOffset 为该工具调用发生时已生成文本的长度，用于前端按与文本的穿插顺序展示；
    /// 旧数据无此字段，反序列化为 null，前端回退为顶部平铺显示
    /// </summary>
    public record AiToolCallInfo(string Name, string Arguments, int? TextOffset = null);

    /// <summary>
    /// 历史消息查询返回给前端的视图模型，
    /// 将实体中的 GenerationMeta JSON 展开为扁平字段（与前端 AiMessage 模型对齐）
    /// </summary>
    public class AiChatMessageViewModel
    {
        public int Id { get; set; }
        public int ConversationId { get; set; }
        public AiMessageRole Role { get; set; }
        public string? Content { get; set; }
        public string? ToolCalls { get; set; }
        public int Order { get; set; }
        public AiMessageStatus Status { get; set; }
        public int InputTokenCount { get; set; }
        public int OutputTokenCount { get; set; }
        public string? ModelName { get; set; }
        public string? ErrorMessage { get; set; }

        public static AiChatMessageViewModel FromEntity(AiMessage m)
        {
            var meta = AiMessageGenerationMeta.FromJson(m.GenerationMeta);
            return new AiChatMessageViewModel
            {
                Id = m.Id,
                ConversationId = m.ConversationId,
                Role = m.Role,
                Content = m.Content,
                ToolCalls = m.ToolCalls,
                Order = m.Order,
                Status = m.Status,
                InputTokenCount = meta?.InputTokenCount ?? 0,
                OutputTokenCount = meta?.OutputTokenCount ?? 0,
                ModelName = meta?.ModelName,
                ErrorMessage = meta?.ErrorMessage
            };
        }
    }
}
