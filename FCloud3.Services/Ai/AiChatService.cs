using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Threading.Channels;
using FCloud3.Entities.Ai;
using FCloud3.Repos.Ai;
using FCloud3.Repos.Etc;
using FCloud3.Repos.Wiki;
using FCloud3.Services.Identities;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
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
        AiGenerationSessionManager sessionManager,
        IOperatingUserIdProvider userIdProvider,
        ILogger<AiChatService> logger,
        IServiceScopeFactory? scopeFactory = null)
    {
        private readonly int _userId = userIdProvider.Get();

        private const string fixedInitPrompt =
            "你是一个wiki创作助手，可以帮助用户改进作品内容，提供创作建议" +
            "（不要混淆：上下文中的“wiki”，指的是用户在私有环境中创作的内容，而不是官方Wikipedia内容）。" +
            "可使用以下工具辅助创作：" +
            "search_wiki 根据关键词搜索词条，返回每个词条的标题、路径名、总段落数量、总文本量（粗略估计值）；" +
            "get_wiki_content 按路径名获取词条全文，适合较小的词条；" +
            "get_wiki_para_list 查看词条的段落目录；" +
            "search_within_wiki 在指定词条的文本和表格段落正文中搜索关键词，返回命中段落的序号、名称、类型、文本长度；" +
            "get_wiki_paras 按段落序号获取词条的部分段落，其 paraIndexes 参数是上述工具（get_wiki_para_list、search_within_wiki）返回的从 1 开始的段落序号。" +
            "建议：段落数超过 10 或总文本量超过 5000 的较大词条，先用 get_wiki_para_list 查看目录，" +
            "再按需用 get_wiki_paras 获取部分段落；较小的词条直接用 get_wiki_content 获取全文。" +
            "只想确认某词条是否提及某内容或在某处出现某个关键词时，不要获取全文，" +
            "改用 search_within_wiki 定位到具体段落，再用 get_wiki_paras 获取这些段落。";

        /// <summary>创建工具列表：两处 ChatOptions 共用（后台生成与流式路径），新增工具时只需改这里。工具顺序与 fixedInitPrompt 中一致，get_wiki_paras 在最后</summary>
        private static List<AITool> CreateTools(AiToolService svc) =>
        [
            AIFunctionFactory.Create(svc.GetWikiContent, name: "get_wiki_content"),
            AIFunctionFactory.Create(svc.GetWikiParaList, name: "get_wiki_para_list"),
            AIFunctionFactory.Create(svc.SearchWiki, name: "search_wiki",
                description: "根据关键词搜索词条，返回每个词条的标题、路径名、总段落数量、总文本量（粗略估计值）"),
            AIFunctionFactory.Create(svc.SearchWithinWiki, name: "search_within_wiki",
                description: "在指定词条的文本和表格段落正文中搜索关键词，返回命中段落的序号（1 开始，与 get_wiki_para_list 一致）、名称、类型、文本长度"),
            AIFunctionFactory.Create(svc.GetWikiParas, name: "get_wiki_paras",
                description: "按段落序号获取词条的部分段落，参数 paraIndexes 是 get_wiki_para_list 或 search_within_wiki 返回的从 1 开始的段落序号，可用此工具获取 search_within_wiki 命中段落的内容")
        ];

        /// <summary>
        /// 包装 FunctionInvokingChatClient.FunctionInvoker：每次工具函数执行完毕后，把结果
        /// （CallId + 结果文本）回调给调用方；工具抛异常时记录错误信息后继续抛出，不改变原有的重试/失败行为。
        /// 结果中的复杂对象（如段落列表）序列化为 JSON 字符串，前端展示时按需解析
        /// </summary>
        internal static Action<FunctionInvokingChatClient> CaptureToolResults(
            Action<string?, string?> onResult) =>
            client => client.FunctionInvoker = async (ctx, ct) =>
            {
                try
                {
                    var result = await ctx.Function.InvokeAsync(ctx.Arguments, ct);
                    onResult(ctx.CallContent.CallId, FormatToolResult(result));
                    return result!;
                }
                catch (Exception ex)
                {
                    onResult(ctx.CallContent.CallId, $"（工具执行出错：{ex.Message}）");
                    throw;
                }
            };

        /// <summary>
        /// 把工具返回值转为可持久化/传输的文本：字符串原样返回，JsonElement 按值类型还原
        /// （AIFunction.InvokeAsync 的返回值统一经 JSON 编组，字符串也是 JsonElement），
        /// 其余（段落列表、搜索结果等）序列化为 JSON
        /// </summary>
        internal static string? FormatToolResult(object? result) =>
            result switch
            {
                null => null,
                string s => s,
                System.Text.Json.JsonElement je =>
                    je.ValueKind == System.Text.Json.JsonValueKind.String ? je.GetString() : je.GetRawText(),
                _ => System.Text.Json.JsonSerializer.Serialize(result)
            };


        /// <summary>
        /// 历史工具调用结果压缩：对创建超过 <see cref="toolCallCompactMinAge"/> 的消息，
        /// 把 get_wiki_paras / get_wiki_content 的长度超过 <see cref="toolCallCompactMaxLength"/>
        /// 的结果截断为前 97 + "\n...\n" + 后 97 字符（总长 199，不超过阈值，天然幂等），
        /// 避免大文本结果长期占用存储。
        /// 每次处理至多 <see cref="toolCallCompactBatchSize"/> 条，由调用方按概率触发
        /// </summary>
        public int ToolCallHistoryCompact()
        {
            var cutoff = DateTime.Now - toolCallCompactMinAge;
            var candidates = messageRepo.GetOldToolCallMessages(cutoff, toolCallCompactBatchSize);
            var changed = new List<AiMessage>();
            foreach (var message in candidates)
            {
                var compacted = CompactToolCallsJson(message.ToolCalls);
                if (compacted is null)
                    continue;
                message.ToolCalls = compacted;
                changed.Add(message);
            }
            if (changed.Count > 0)
                messageRepo.UpdateToolCallsRange(changed);
            return changed.Count;
        }

        private const double toolCallCompactTriggerProbability = 0.04;
        private const int toolCallCompactBatchSize = 50;
        private const int toolCallCompactMaxLength = 200;
        private static readonly TimeSpan toolCallCompactMinAge = TimeSpan.FromDays(7);

        private static readonly HashSet<string> toolCallCompactTargets =
            ["get_wiki_paras", "get_wiki_content"];

        private const string toolCallCompactMarker = "\n...\n";

        /// <summary>
        /// 压缩单条消息 ToolCalls JSON 中目标工具的过长结果；
        /// 返回压缩后的 JSON，无需压缩（无目标/未超长/解析失败）时返回 null。
        /// 压缩结果最长 97+5+97=199 字符，不超过 200 阈值，天然幂等，无需识别已压缩形式
        /// </summary>
        internal static string? CompactToolCallsJson(string? toolCallsJson)
        {
            List<AiToolCallInfo>? toolCalls;
            try
            {
                toolCalls = System.Text.Json.JsonSerializer
                    .Deserialize<List<AiToolCallInfo>>(toolCallsJson ?? "");
            }
            catch (System.Text.Json.JsonException)
            {
                return null;
            }
            if (toolCalls is null)
                return null;
            var any = false;
            var result = toolCalls.Select(tc =>
            {
                if (!toolCallCompactTargets.Contains(tc.Name) ||
                    tc.Result is null || tc.Result.Length <= toolCallCompactMaxLength)
                    return tc;
                any = true;
                return tc with { Result = CompactLongText(tc.Result) };
            }).ToList();
            return any ? System.Text.Json.JsonSerializer.Serialize(result) : null;
        }

        private static string CompactLongText(string s)
        {
            var head = s[..97];
            var tail = s[^97..];
            // 避免在代理项对（surrogate pair）中间截断产生非法 UTF-16
            if (char.IsHighSurrogate(head[^1]))
                head = head[..^1];
            if (char.IsLowSurrogate(tail[0]))
                tail = tail[1..];
            return head + toolCallCompactMarker + tail;
        }


        /// <summary>
        /// 启动 AI 生成任务（fire-and-forget）：生成在后台运行，不随客户端断线而取消，
        /// 结束后立即持久化消息并记录用量。调用方随后通过 <see cref="Subscribe"/> 订阅输出。
        /// 仅支持有对话的持久化模式；同一对话已有生成进行中时返回 false。
        /// </summary>
        public bool StartGeneration(int aiInstanceConfigId, string userPrompt, int conversationId,
            int currentWikiItemId, out string? errorMessage)
        {
            var config = configService.GetConfig(aiInstanceConfigId, out var configErr);
            if (config is null)
            {
                errorMessage = configErr ?? "无法获取 AI 配置";
                return false;
            }
            if (!config.Enabled || string.IsNullOrEmpty(config.ApiKey))
            {
                errorMessage = "AI 功能未启用或配置不完整";
                return false;
            }
            var ext = AiInstanceExtendedConfig.FromJson(config.ExtendedConfig);

            // 检查AI实例日限额
            if (ext.DailyTokenLimit > 0)
            {
                var todayUsage = usageService.GetConfigUsage(config.Id, DateTime.Now.Date);
                if (todayUsage >= ext.DailyTokenLimit)
                {
                    errorMessage = "本AI实例今日用量已达上限，请联系管理员";
                    return false;
                }
            }

            // 检查AI实例月限额
            if (ext.MonthlyTokenLimit > 0)
            {
                var monthStart = new DateTime(DateTime.Now.Year, DateTime.Now.Month, 1);
                var monthUsage = usageService.GetConfigUsage(config.Id, monthStart);
                if (monthUsage >= ext.MonthlyTokenLimit)
                {
                    errorMessage = "本AI实例本月用量已达上限，请联系管理员";
                    return false;
                }
            }

            var systemPrompt = fixedInitPrompt;
            if (!string.IsNullOrWhiteSpace(ext.SystemPrompt))
                systemPrompt += "以下为用户提供的初始化prompt：" + ext.SystemPrompt;

            var conv = conversationRepo.GetById(conversationId);
            if (conv is null || conv.UserId != _userId || conv.AiInstanceConfigId != aiInstanceConfigId)
            {
                errorMessage = "对话不存在或无权限访问";
                return false;
            }
            // 生效的绑定词条：对话创建时持久绑定的词条优先，其次取本次请求传入的页面上下文
            var effectiveWikiItemId = conv.CurrentWikiItemId > 0 ? conv.CurrentWikiItemId : currentWikiItemId;
            var effectiveModelName = conv.ModelName ?? ext.DefaultModelName;
            var history = messageRepo.GetByConversationId(conversationId);
            if (ext.MaxContextMessages > 0 && history.Count >= ext.MaxContextMessages)
            {
                errorMessage = $"本对话已达到消息数上限（{ext.MaxContextMessages}条），请新建对话继续";
                return false;
            }

            // 优先复用上一轮实际发送给供应商的完整上下文（问题清单 15），
            // 未命中或已失效（漂移）时回退为 DB 纯文本回放
            var messages = new List<ChatMessage>();
            if (effectiveModelName is not null &&
                contextCache.TryGet(conversationId, effectiveModelName, systemPrompt,
                    ext.ApiBaseUrl ?? "", history.Count, effectiveWikiItemId, out var cached) && cached is not null)
            {
                messages.AddRange(cached);
                logger.LogDebug("对话 {ConversationId} 命中上下文缓存，复用 {Count} 条消息",
                    conversationId, cached.Count);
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
                // 注入绑定词条的上下文（路径名 + 目录，不含正文，由 AI 自行决定调工具取内容）。
                // 仅在缓存未命中重建时注入：随本轮快照写入缓存后位置固定，消息序列保持只追加增长，
                // 有利于供应商前缀缓存命中（若每轮拼在最新处，目录位置逐轮后移，前缀匹配在目录处断裂，
                // 其后内容全部按未缓存计费）；命中缓存说明绑定未变（校验 wikiItemId），无需再注入
                AddWikiContextMessages(messages, effectiveWikiItemId);
            }

            if (string.IsNullOrEmpty(effectiveModelName))
            {
                errorMessage = "模型名称未设置";
                return false;
            }

            // 本轮流式正常结束后，捕获器会把完整上下文写回缓存；
            // +2 为本轮将保存的用户消息与 AI 回复，供下一轮做漂移校验
            var contextCapture = new ConversationContextCapture(contextCache, conversationId,
                effectiveModelName, systemPrompt, ext.ApiBaseUrl ?? "", history.Count + 2,
                effectiveWikiItemId, logger);

            // 构建 OpenAI 兼容端点的聊天客户端
            IChatClient chatClient = CreateChatClient(config.ApiKey, ext.ApiBaseUrl!, effectiveModelName);

            messages.Add(new ChatMessage(ChatRole.User, userPrompt));

            var session = sessionManager.TryStart(conversationId, _userId);
            if (session is null)
            {
                errorMessage = "该对话已有生成任务进行中，请等待完成";
                return false;
            }

            // fire-and-forget：用户消息在生成启动时立即落库（不等生成结束），
            // 使刷新/切换对话后加载历史时即可看到；生成结束时只补存 AI 回复。
            // 放在 TryStart 成功之后，避免被拒绝的并发生成留下孤立消息
            var inputTokenCount = AiUsageRecorder.EstimateTokens(messages);
            if (!SaveUserMessage(messageRepo, conversationRepo, conversationId,
                    userPrompt, effectiveModelName, inputTokenCount))
            {
                sessionManager.Evict(conversationId);
                errorMessage = "保存消息失败，可能是内容过长";
                return false;
            }

            var configId = config.Id;
            var userId = _userId;
            var modelName = effectiveModelName;
            _ = Task.Run(async () =>
            {
                var stopwatch = Stopwatch.StartNew();
                IServiceScope? bgScope = null;
                // 后台任务没有 HttpContext：推送环境用户 Id，使后台作用域解析出的服务拿到正确身份
                using var ambient = AmbientUserIdContext.Push(userId);
                try
                {
                    // 后台任务生命周期独立于 HTTP 请求：工具调用与持久化需要请求结束后仍可用的服务，
                    // 故从独立作用域解析（scopeFactory 为 null 的测试场景直接复用当前实例）
                    bgScope = scopeFactory?.CreateScope();
                    var bgToolService = bgScope?.ServiceProvider.GetService<AiToolService>() ?? toolService;

                    var options = new ChatOptions
                    {
                        ModelId = modelName,
                        Tools = CreateTools(bgToolService)
                    };

                    // 启用工具调用中间件；内侧再包一层供应商兼容性修正 + 上下文捕获中间件
                    // （修正见 PrepareMessagesForProvider / 问题清单 14，捕获见 ConversationContextCapture / 问题清单 15）
                    // FunctionInvoker 包装捕获每次工具调用的结果并回填会话（不改异常行为，出错继续抛出）
                    var client = chatClient.AsBuilder()
                        .UseFunctionInvocation(configure: CaptureToolResults(session.CompleteToolCall))
                        .Use(
                            (IEnumerable<ChatMessage> msgs, ChatOptions? opts, IChatClient next, CancellationToken ct) =>
                                next.GetResponseAsync(PrepareMessagesForProvider(msgs, logger), opts, ct),
                            (IEnumerable<ChatMessage> msgs, ChatOptions? opts, IChatClient next, CancellationToken ct) =>
                                contextCapture.ProcessStreaming(msgs, opts, next, ct))
                        .Build();

                    // 关键：不使用请求的 CancellationToken，客户端断线不影响生成
                    await foreach (var update in client.GetStreamingResponseAsync(
                        messages, options, CancellationToken.None))
                    {
                        session.AppendText(update.Text ?? "");
                        if (update.FinishReason is not null)
                            session.SetFinishReason(update.FinishReason.ToString());
                        if (update.Contents is not null)
                        {
                            foreach (var content in update.Contents)
                            {
                                if (content is FunctionCallContent fc && !string.IsNullOrEmpty(fc.Name))
                                {
                                    var args = fc.Arguments is not null
                                        ? System.Text.Json.JsonSerializer.Serialize(fc.Arguments)
                                        : "";
                                    session.AddToolCall(fc.Name, args, fc.CallId);
                                }
                            }
                        }
                        var toolCalls = session.ToolCallsSnapshot();
                        session.AppendChunk(new AiChatChunk(update.Text ?? "",
                            toolCalls.Count > 0 ? toolCalls : null));
                    }
                    session.MarkSucceeded();
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "对话 {ConversationId} 的 AI 生成后台任务失败", conversationId);
                    session.AppendChunk(new AiChatChunk("", null, ex.Message));
                    session.MarkFailed(ex.Message);
                }
                finally
                {
                    stopwatch.Stop();
                    var durationMs = (int)stopwatch.ElapsedMilliseconds;
                    // 持久化与用量记录：客户端是否看完不影响执行
                    var sp = bgScope?.ServiceProvider;
                    var msgRepo = sp?.GetService<AiMessageRepo>() ?? messageRepo;
                    var convRepo = sp?.GetService<AiConversationRepo>() ?? conversationRepo;
                    var usageRec = sp?.GetService<AiUsageRecorder>() ?? usageRecorder;
                    var fullResponse = session.FullResponse;
                    var toolCalls = session.ToolCallsSnapshot();
                    var toolCallsJson = toolCalls.Count > 0
                        ? System.Text.Json.JsonSerializer.Serialize(toolCalls)
                        : null;
                    var outputTokenCount = EstimateOutputTokens(fullResponse);
                    var promptSummary = userPrompt[..Math.Min(100, userPrompt.Length)];
                    if (session.Success)
                    {
                        if (!SaveAssistantMessage(msgRepo, convRepo, conversationId, fullResponse,
                            modelName, AiMessageStatus.Received, null, durationMs,
                            session.FinishReason, outputTokenCount, toolCallsJson))
                        {
                            session.AppendChunk(new AiChatChunk("保存消息失败，可能是内容过长"));
                        }
                        else
                        {
                            // 记录用量（流式无 Usage，使用本地估算）
                            usageRec.RecordWithFallback(userId, configId, modelName, messages,
                                fullResponse, true, promptSummary, effectiveWikiItemId, conversationId,
                                null, durationMs);
                        }
                    }
                    else
                    {
                        SaveAssistantMessage(msgRepo, convRepo, conversationId, fullResponse,
                            modelName, AiMessageStatus.Failed, session.ErrorMessage, durationMs,
                            session.FinishReason, outputTokenCount, toolCallsJson);
                        usageRec.RecordWithFallback(userId, configId, modelName, messages,
                            fullResponse, false, promptSummary, effectiveWikiItemId, conversationId,
                            null, durationMs);
                    }
                    session.Complete();
                    bgScope?.Dispose();
                }
            });

            errorMessage = null;
            return true;
        }

        /// <summary>
        /// 订阅指定对话的生成流，支持断线重连：先补发 fromSeq 之后已生成的 chunk，再持续接收新 chunk。
        /// 客户端断线（ct 取消）只结束订阅，不影响后台生成。
        /// probe 为 true 时（页面加载后静默恢复），会话不存在或已完成时不产生任何输出。
        /// </summary>
        public async IAsyncEnumerable<AiChatChunk> Subscribe(int conversationId, int fromSeq,
            bool probe, [EnumeratorCancellation] CancellationToken ct)
        {
            var session = sessionManager.Get(conversationId);
            if (session is null || session.OwnerUserId != _userId)
            {
                if (!probe)
                    yield return new AiChatChunk("生成会话不存在或已过期");
                yield break;
            }
            // 已完成的会话结果已持久化，静默恢复时直接结束，由前端改为加载持久化消息
            if (probe && session.IsCompleted)
                yield break;
            while (true)
            {
                var pending = session.ReadAfter(fromSeq, out var waitForNew);
                foreach (var (seq, chunk) in pending)
                {
                    fromSeq = seq;
                    yield return chunk;
                }
                if (waitForNew is null)
                {
                    if (pending.Count == 0)
                        yield break;
                    continue;
                }
                try
                {
                    await waitForNew.WaitAsync(ct);
                }
                catch (OperationCanceledException)
                {
                    // 客户端断线：仅结束本次订阅，后台生成继续
                    yield break;
                }
            }
        }

        /// <summary>对话是否有正在进行中的生成任务（含权限校验），用于页面加载后决定是否恢复流式接收</summary>
        public bool IsGenerating(int conversationId, out string? errmsg)
        {
            var conv = conversationRepo.GetById(conversationId);
            if (conv is null)
            {
                errmsg = "对话不存在";
                return false;
            }
            if (conv.UserId != _userId)
            {
                errmsg = "无权查看该对话";
                return false;
            }
            errmsg = null;
            return sessionManager.Get(conversationId) is { IsCompleted: false };
        }

        /// <summary>
        /// 获取 AI 建议（无状态模式）：不保存历史、不支持断线重连，生成随请求取消而中止。
        /// 有对话的持久化模式请使用 <see cref="StartGeneration"/> + <see cref="Subscribe"/>。
        /// </summary>
        public async IAsyncEnumerable<AiChatChunk> GetSuggestions(
            int aiInstanceConfigId, string userPrompt, int currentWikiItemId,
            [EnumeratorCancellation] CancellationToken ct)
        {
            var config = configService.GetConfig(aiInstanceConfigId, out var errmsg);
            if (config is null)
            {
                yield return new AiChatChunk(errmsg ?? "无法获取 AI 配置");
                yield break;
            }
            if (!config.Enabled || string.IsNullOrEmpty(config.ApiKey))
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

            // 低频历史工具调用结果压缩（概率），避免大文本结果长期占用存储
            if (Random.Shared.NextDouble() < toolCallCompactTriggerProbability)
                ToolCallHistoryCompact();

            var systemPrompt = fixedInitPrompt;
            if (!string.IsNullOrWhiteSpace(ext.SystemPrompt))
                systemPrompt += "以下为用户提供的初始化prompt：" + ext.SystemPrompt;

            var effectiveModelName = ext.DefaultModelName;
            if (string.IsNullOrEmpty(effectiveModelName))
            {
                yield return new AiChatChunk("模型名称未设置");
                yield break;
            }

            // 构建 OpenAI 兼容端点的聊天客户端
            IChatClient chatClient = CreateChatClient(config.ApiKey, ext.ApiBaseUrl!, effectiveModelName);

            var messages = new List<ChatMessage>
            {
                new(ChatRole.System, systemPrompt)
            };

            // 注入绑定词条的上下文（路径名 + 目录，不含正文，由 AI 自行决定调工具取内容）
            AddWikiContextMessages(messages, currentWikiItemId);

            messages.Add(new ChatMessage(ChatRole.User, userPrompt));

            // 定义工具
            var options = new ChatOptions
            {
                ModelId = effectiveModelName,
                Tools = CreateTools(toolService)
            };

            var streamingContext = new StreamingContext();

            // 启用工具调用中间件；内侧再包一层供应商兼容性修正
            // （修正见 PrepareMessagesForProvider / 问题清单 14）
            // FunctionInvoker 包装捕获每次工具调用的结果（不改异常行为，出错继续抛出）
            chatClient = chatClient.AsBuilder()
                .UseFunctionInvocation(configure: CaptureToolResults(streamingContext.CompleteToolCall))
                .Use(
                    (IEnumerable<ChatMessage> msgs, ChatOptions? opts, IChatClient next, CancellationToken ct) =>
                        next.GetResponseAsync(PrepareMessagesForProvider(msgs, logger), opts, ct),
                    (IEnumerable<ChatMessage> msgs, ChatOptions? opts, IChatClient next, CancellationToken ct) =>
                        next.GetStreamingResponseAsync(PrepareMessagesForProvider(msgs, logger), opts, ct))
                .Build();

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
                                        streamingContext.FullResponse.Length, fc.CallId));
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

            // 记录用量（流式无 Usage，使用本地估算）
            var promptSummary = userPrompt[..Math.Min(100, userPrompt.Length)];
            usageRecorder.RecordWithFallback(_userId, config.Id, effectiveModelName,
                messages, streamingContext.FullResponse, streamingContext.Success, promptSummary,
                currentWikiItemId, null, null, streamingContext.DurationMs);
        }

        /// <summary>创建新对话</summary>
        public bool CreateConversation(int aiInstanceConfigId, string? title, string? modelName,
            int currentWikiItemId, out AiConversation? conversation, out string? errmsg)
        {
            conversation = null;
            var config = configService.GetConfig(aiInstanceConfigId, out errmsg);
            if (config is null)
                return false;

            if (!string.IsNullOrWhiteSpace(modelName))
            {
                var ext = AiInstanceExtendedConfig.FromJson(config.ExtendedConfig);
                // 可用模型列表为空表示不限制；非空时仅能从中选择
                if (ext.AvailableModels.Count > 0 && !ext.AvailableModels.Contains(modelName))
                {
                    errmsg = "该模型不在此实例的可用模型列表中";
                    return false;
                }
            }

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

        /// <summary>设置对话绑定的词条（wikiItemId 为 0 表示解除绑定）；词条须存在且未被封禁；
        /// 生成进行中不允许修改（在途生成结束时会把旧绑定上下文写回缓存，导致驱逐失效）；
        /// 修改成功会使该对话的上下文缓存失效，下一轮按新绑定重建</summary>
        public bool SetConversationWikiItem(int conversationId, int wikiItemId, out string? errmsg)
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
            if (wikiItemId > 0 && GetWikiTitleById(wikiItemId) is null)
            {
                errmsg = "词条不存在或不可访问";
                return false;
            }
            if (sessionManager.Get(conversationId) is { IsCompleted: false })
            {
                errmsg = "该对话有生成正在进行，请稍后再修改绑定";
                return false;
            }
            conv.CurrentWikiItemId = wikiItemId;
            var res = conversationRepo.TryUpdateConversation(conv, out errmsg);
            if (res)
                contextCache.Evict(conversationId);
            return res;
        }

        /// <summary>获取词条标题（AI 对话绑定展示用）；词条不存在，或被封禁且当前用户非所有者时返回 null</summary>
        public string? GetWikiTitleById(int wikiItemId)
        {
            if (wikiItemId <= 0) return null;
            var wiki = wikiItemRepo.GetById(wikiItemId);
            if (wiki is null) return null;
            if (wiki.Sealed && wiki.OwnerUserId != _userId) return null;
            return wiki.Title;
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

        /// <summary>
        /// 生成启动时立即保存用户消息（fire-and-forget：不等生成结束），
        /// 使刷新/切换对话后加载历史时即可看到该消息；标题为空时也在此生成
        /// </summary>
        private static bool SaveUserMessage(AiMessageRepo msgRepo, AiConversationRepo convRepo,
            int conversationId, string userPrompt, string modelName, int inputTokenCount)
        {
            var baseOrder = msgRepo.GetMaxOrder(conversationId);
            var userMeta = new AiMessageGenerationMeta
            {
                ModelName = modelName,
                InputTokenCount = inputTokenCount,
                OutputTokenCount = 0
            };
            if (!msgRepo.TryAddMessage(new AiMessage
            {
                ConversationId = conversationId,
                Role = AiMessageRole.User,
                Content = userPrompt,
                Status = AiMessageStatus.Sent,
                GenerationMeta = userMeta.ToJson(),
                Order = baseOrder + 1
            }, out _))
                return false;

            // 更新对话消息数和更新时间；标题为空时以首条用户消息生成标题：
            // 29 字符及以下直接取用，30 字符及以上截取前 29 字符并补省略号（共 32 字符）
            var conv = convRepo.Existing.First(x => x.Id == conversationId);
            conv.MessageCount += 1;
            if (string.IsNullOrWhiteSpace(conv.Title))
            {
                var trimmed = userPrompt.Trim();
                conv.Title = trimmed.Length <= 29 ? trimmed : trimmed[..29] + "...";
            }
            return convRepo.TryUpdateConversation(conv, out _);
        }

        /// <summary>
        /// 生成结束时保存 AI 回复并更新对话消息数；
        /// 用户消息已在 <see cref="SaveUserMessage"/> 中先行保存
        /// </summary>
        private static bool SaveAssistantMessage(AiMessageRepo msgRepo, AiConversationRepo convRepo,
            int conversationId, string aiResponse,
            string modelName, AiMessageStatus aiStatus, string? errorMessage, int durationMs,
            string? finishReason, int outputTokenCount, string? toolCallsJson = null)
        {
            var baseOrder = msgRepo.GetMaxOrder(conversationId);
            var aiMeta = new AiMessageGenerationMeta
            {
                ModelName = modelName,
                ErrorMessage = errorMessage,
                DurationMs = durationMs,
                FinishReason = finishReason,
                InputTokenCount = 0,
                OutputTokenCount = outputTokenCount
            };
            if (!msgRepo.TryAddMessage(new AiMessage
            {
                ConversationId = conversationId,
                Role = AiMessageRole.Assistant,
                Content = aiResponse,
                ToolCalls = toolCallsJson,
                Status = aiStatus,
                GenerationMeta = aiMeta.ToJson(),
                Order = baseOrder + 1
            }, out _))
                return false;

            var conv = convRepo.Existing.First(x => x.Id == conversationId);
            conv.MessageCount += 1;
            return convRepo.TryUpdateConversation(conv, out _);
        }

        private static int EstimateOutputTokens(string text)
        {
            // 粗略估算：1 token ≈ 0.5 个字符
            int charCount = text.Length;
            return Math.Max(0, (int)(charCount * 0.5));
        }

        /// <summary>绑定词条上下文消息文本的固定前缀（标识消息用途，也便于日志排查）</summary>
        internal const string WikiContextMessageMarker = "【当前绑定词条】";

        /// <summary>
        /// 向消息列表注入当前绑定词条的上下文：仅含路径名与段落目录（get_wiki_para_list 的结果），
        /// 不注入正文，由 AI 自行决定用路径名调用何种工具（全文或特定段落）；
        /// 词条不存在或不可见时不注入
        /// </summary>
        private void AddWikiContextMessages(List<ChatMessage> messages, int wikiItemId)
        {
            if (wikiItemId <= 0) return;
            var pathName = GetWikiPathNameById(wikiItemId);
            if (pathName is null) return;
            var paraListJson = System.Text.Json.JsonSerializer.Serialize(
                toolService.GetWikiParaList(pathName));
            messages.Add(new ChatMessage(ChatRole.User,
                WikiContextMessageMarker +
                $"\n当前对话绑定的词条，路径名：\"{pathName}\"" +
                "\n段落目录（序号从 1 开始，与 get_wiki_para_list 一致）：" +
                $"\n```json\n{paraListJson}\n```\n" +
                "如需词条内容，请用上述路径名调用工具获取：" +
                "get_wiki_content（较小词条全文）、get_wiki_para_list + get_wiki_paras（较大词条按需取段落）、" +
                "search_within_wiki（仅在词条内定位关键词时）。"));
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

            /// <summary>
            /// 回填一次工具调用的结果（由 FunctionInvoker 包装在执行完毕后调用）；
            /// CallId 不为空时按 CallId 精确匹配，为空（供应商未携带）时回填最早未回填的调用。
            /// 无状态路径的清单仅被生成循环所在线程读写，无需加锁
            /// </summary>
            public void CompleteToolCall(string? callId, string? result)
            {
                var target = callId is not null
                    ? ToolCalls.FirstOrDefault(x => x.CallId == callId)
                    : ToolCalls.FirstOrDefault(x => x.Result is null);
                if (target is not null)
                    ToolCalls[ToolCalls.IndexOf(target)] = target with { Result = result };
            }
        }
    }

    public record AiChatChunk(string Text, List<AiToolCallInfo>? ToolCalls = null, string? Error = null);
    /// <summary>
    /// TextOffset 为该工具调用发生时已生成文本的长度，用于前端按与文本的穿插顺序展示；
    /// 旧数据无此字段，反序列化为 null，前端回退为顶部平铺显示。
    /// CallId 用于把 FunctionInvocationFilter 捕获到的结果回填到对应调用；
    /// Result 为工具执行结果（字符串原样或复杂对象的 JSON 序列化），未完成时为 null。
    /// 三个新字段均为可选，旧数据反序列化为 null，前端按"无结果"展示
    /// </summary>
    public record AiToolCallInfo(string Name, string Arguments, int? TextOffset = null,
        string? CallId = null, string? Result = null);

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
        public DateTime Created { get; set; }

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
                ErrorMessage = meta?.ErrorMessage,
                Created = m.Created
            };
        }
    }
}
