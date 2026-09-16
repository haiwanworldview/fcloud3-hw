# 断线重连与 Fire-and-Forget 改造方案

> 目标：用户关闭浏览器或切到后台导致连接中断后，AI 生成任务继续在服务端完成；
> 用户回到页面时，若生成仍在进行可继续流式接收，若已完成则加载持久化结果。

**实现状态：已完成。** 本文档已按实际实现修正，与初稿的差异见文末「7. 实现与初稿的差异」。

## 1. 问题分析

### 1.1 原实现的问题

原 `GetSuggestions` 不是 fire-and-forget。`CancellationToken` 从控制器一路透传到 AI 生成任务：

```
客户端 ←── chunk 流 ──── 控制器 Response.WriteAsync
                ↑
        CancellationToken（客户端断线即取消）
                ↓
        Task.Run 里的 AI 生成也被取消
```

**结果**：浏览器关闭 → 请求中止 → `ct` 触发 → AI 生成被掐断，已生成的部分内容丢失（未持久化）。

### 1.2 根因

生成与传输耦合在同一条取消链上。需要解耦为：

- **生成引擎**：后台任务，生命周期独立于 HTTP 连接
- **传输层**：订阅生成引擎的输出，客户端断线只影响订阅，不影响生成

### 1.3 初稿遗漏的关键问题：DI 生命周期

`AiChatService` 及其依赖的所有 Repo 都是 **scoped**，DbContext（`FCloudContext`）也是 scoped。
fire-and-forget 的后台任务在请求结束、作用域被释放后仍会运行，直接使用原实例会拿到
已释放的 DbContext（ObjectDisposedException），涉及两处：

- **工具调用**：流式过程中 `UseFunctionInvocation` 触发 `AiToolService` 查库
- **持久化与用量记录**：生成结束后写 `AiMessage` / `AiConversation` / `AiUsageRecord`

另外后台作用域中没有 HttpContext，`HttpUserIdProvider.Get()` 会返回 0，导致
`AiToolService` 的封禁词条属主判断、Repo 写入的 `CreatorUserId` 等用户身份相关逻辑出错。

## 2. 目标架构

```
┌─────────────────┐      ┌──────────────────┐      ┌─────────────────┐
│   客户端 A      │      │   生成引擎       │      │   客户端 B      │
│  （原始连接）    │◄────►│  （后台任务）    │◄────►│  （重连后）     │
│  断线           │      │  不受连接影响    │      │  继续接收       │
└─────────────────┘      └──────────────────┘      └─────────────────┘
           ↑                      ↓
           └──────────┬───────────┘
              共享缓冲区（按会话，带序号）
```

## 3. 实现方案（已落地）

### 3.1 新增：会话级生成状态管理器

`FCloud3.Services/Ai/AiGenerationSessionManager.cs`，注册为**单例**：

```csharp
public class AiGenerationSessionManager
{
    private readonly ConcurrentDictionary<int, GenerationSession> _sessions = new();

    public GenerationSession? Get(int conversationId);
    // 同一会话已有未完成的生成时返回 null（拒绝并发生成）；
    // 已完成的旧会话会被新会话原子替换
    public GenerationSession? TryStart(int conversationId, int ownerUserId);
    public void Evict(int conversationId);
    // 惰性清理：Get/TryStart 时顺带移除已完成超过 20 分钟的会话
}
```

`GenerationSession` 持有（全部经 `lock` 保护）：

- `OwnerUserId`：订阅时做权限校验（不查库，见 3.2.2）
- `FullResponse` / 工具调用列表 / `FinishReason`：用于结束后持久化
- `LastSeq` + 有序 `List<(int Seq, AiChatChunk)>` 缓冲（上限 1000 条，超出丢弃最旧）
- `IsCompleted` / `Success` / `ErrorMessage` / `StartedAt` / `CompletedAt`
- 新数据通知：`TaskCompletionSource` 信号（追加/完成时 `Pulse()` 唤醒所有等待中的
  订阅者并更换新信号）

> **注意**：初稿使用单个 `Channel<AiChatChunk>`。Channel 是竞争消费模型——多个订阅者
> （多标签页）会互相抢 chunk 而非各自收全，因此实现改为「有序缓冲 + 信号」，
> 每个订阅者按序号独立读取，顺带解决了初稿 6.4 的多标签页问题。

### 3.2 改造 `AiChatService`：拆分生成与订阅

#### 3.2.1 新增 `StartGeneration`（fire-and-forget）

```csharp
public bool StartGeneration(int aiInstanceConfigId, string userPrompt, int conversationId,
    out string? errorMessage)
```

- **同步部分**（请求作用域内）：配置/日限额/月限额检查、对话权限校验、历史与上下文缓存
  组装（问题清单 15 的逻辑不变）、绑定词条上下文注入、构建 `IChatClient`；
  任何失败返回 `false` 并设置 `errorMessage`。
- `sessionManager.TryStart(conversationId, _userId)` 失败 → 返回「该对话已有生成任务进行中」。
- **后台部分**（`Task.Run`，关键差异）：
  - 通过 `IServiceScopeFactory.CreateScope()` 开**独立作用域**，从中解析 `AiToolService`
    （供流式期间的工具调用）以及 finally 中的 `AiMessageRepo` / `AiConversationRepo` /
    `AiUsageRecorder`（持久化与用量记录）；
  - 任务开头 `AmbientUserIdContext.Push(userId)` 推送环境用户 Id（见 3.2.3）；
  - 流式枚举使用 **`CancellationToken.None`**，客户端断线不影响生成；
  - 每个 update 追加到会话缓冲（`AppendText` / `AddToolCall` / `AppendChunk`）；
  - finally 中补存 AI 回复（成功/失败分别落 `AiMessageStatus.Received/Failed`）并记录用量，
    **先于** `session.Complete()` 执行，随后释放后台作用域。
- **用户消息在 `TryStart` 成功后、启动后台任务前立即落库**（`SaveUserMessage`，
  同时更新消息数与标题）：fire-and-forget 下生成可能持续很久，立即落库使刷新/
  切换对话后加载历史时即可看到该消息，不会出现"AI 回复在流式渲染、用户消息却缺失"；
  生成结束时 finally 只补存 AI 回复（`SaveAssistantMessage`）。
- `scopeFactory` 是可空构造参数：测试传入 `null` 时后台任务直接复用当前实例
  （测试内存库 `FCloudMemoryContext.Create()` 每个作用域独立建库，开新作用域会写到空库）。

#### 3.2.2 新增 `Subscribe`

```csharp
public async IAsyncEnumerable<AiChatChunk> Subscribe(int conversationId, int fromSeq,
    bool probe, [EnumeratorCancellation] CancellationToken ct)
```

- 会话不存在或 `OwnerUserId` 不匹配：probe 模式静默结束，否则下发错误 chunk
  「生成会话不存在或已过期」；
- probe 模式且会话已完成：静默结束（结果已持久化，由前端改为加载历史消息，避免重复渲染）；
- 循环：`ReadAfter(fromSeq)` 补发已缓冲的 chunk → 无新数据且未完成时 `await` 信号
  （`WaitAsync(ct)`）→ 客户端断线（`OperationCanceledException`）仅结束订阅；
- 会话完成且无剩余 chunk 时结束。

权限校验用会话上记录的 `OwnerUserId` 而不是查库：避免订阅请求的 DbContext 与后台
工具调用的 DbContext 在测试共享实例场景下并发访问。

#### 3.2.3 新增：后台任务用户身份传递

`FCloud3.Repos/Etc/AmbientUserIdContext.cs`：`AsyncLocal<int>` 环境值 +
`Push(userId)` 作用域守卫。`HttpUserIdProvider`（`FCloud3.App/Services/Utils/
HttpUserInfoService.cs`）在无 HttpContext 时回退读取该值，使后台独立作用域中
解析出的 Repo/Service 拿到正确的用户身份。

#### 3.2.4 无状态模式（后已移除）

原 `GetSuggestions` 曾精简为仅无状态模式保留（`conversationId` 参数移除）：不持久化、
不支持重连、生成随请求取消而中止。后确认前端从未使用该模式
（发送前强制要求先创建/选择对话），已将整路径移除：控制器 `GetSuggestions`
的 `conversationId` 改为非空并删除无状态分支，Service 层无状态 `GetSuggestions`、
`StreamingContext` 一并删除；低频工具调用结果压缩（`ToolCallHistoryCompact`
概率触发）移至 `StartGeneration`。词条上下文只存在一种语义：持久化对话仅取创建时
持久绑定的 `CurrentWikiItemId`——新建时未绑定的对话，即使在词条页中发送也不注入
页面上下文，须由用户显式切换绑定。
（后续新增：词条页的"选区上下文"是独立于绑定词条的另一机制——用户在正文中的选区
仅随当次请求的 `selection` 字段发送、包裹在本轮 user 消息末尾、不入库，不影响上述
绑定语义；详见 03-后端架构.md 与 vendor-context-caching.md。）

### 3.3 控制器改造

`FCloud3.App/Controllers/Ai/AiChatController.cs`：

```csharp
[RateLimited(slidingWindowMs: 5000, maxCountWithin: 4)]  // 放宽：容纳自动重连
public async Task GetSuggestions(
    int aiInstanceConfigId, string prompt, int? conversationId, int currentWikiItemId,
    int resumeFromSeq = 0, CancellationToken ct = default)
```

`resumeFromSeq` 语义：

| 值 | 含义 |
|----|------|
| 0 | 启动新生成（`StartGeneration`），随后从 0 订阅 |
| > 0 | 断线重连：仅订阅，从该序号之后补发 |
| < 0 | 探测模式：仅当确有进行中的生成时才从 0 订阅，否则静默结束（页面加载恢复用） |

新增端点：

```csharp
public IActionResult GetGenerationStatus(int conversationId)
// → { isGenerating: bool }，含对话权限校验
```

### 3.4 前端改造

`FCloud3.AppFront/FCloud3Front/src/components/Ai/AiChatMessageArea.vue`：

- `currentSeq` 跟踪当前流已接收的 chunk 序号（与服务端缓冲序号一致）；
- `send()` → `streamWithReconnect()`：首次 `resumeFromSeq=0`；网络异常时最多重连 3 次
  （间隔 3 秒，提示「连接中断，正在尝试恢复…」）；
  - 重连时 `resumeFromSeq = currentSeq`（>0 续传）；
  - 若一个 chunk 都没收到过则用探测模式（`resumeFromSeq=-1`），避免重复启动生成；
  - 重连的响应若 0 个 chunk（会话已不存在），最终报错「连接中断且无法恢复，请稍后重新发送」；
- 切换/进入对话时：`loadMessages` 后调用 `getGenerationStatus`，有进行中的生成则以
  探测模式恢复流式接收，结束后重新 `loadMessages`，以持久化结果替换临时渲染的气泡；
- `api.ts` 的 `ai.chat` 新增 `getGenerationStatus(conversationId)`。

## 4. 关键设计决策

| 问题 | 方案（实际） |
|------|------|
| **后台任务的 scoped 服务** | `IServiceScopeFactory` 开独立作用域解析工具与 Repo；测试传 `null` 复用当前实例 |
| **后台任务的用户身份** | `AmbientUserIdContext`（AsyncLocal）+ `HttpUserIdProvider` 无 HttpContext 时回退 |
| **同一对话并发生成** | `TryStart` 原子替换：未完成则拒绝（「已有生成进行中」），已完成则开启新会话 |
| **多订阅者** | 有序缓冲 + TCS 信号，不用 Channel（竞争消费会导致 chunk 被瓜分） |
| **缓冲区大小** | 会话内保留全部 chunk，上限 1000 条（AI 回复远低于此） |
| **会话过期** | 完成后保留 20 分钟，`Get`/`TryStart` 时惰性清理；过期后前端走 `GetMessages` |
| **无状态模式** | 曾保留（`conversationId = null`，随请求生命周期），后因前端从未使用整路径移除 |
| **持久化时机** | 用户消息：`TryStart` 成功后、后台任务启动前立即落库；AI 回复：后台任务 finally 中、`session.Complete()` 之前补存，订阅者能收到持久化失败的提示 chunk |
| **用量记录** | 同样在 finally 中执行，不受客户端是否看完影响 |
| **限流器冲突** | `GetSuggestions` 放宽为 5 秒 4 次（发送 + 自动重连） |
| **订阅权限校验** | 用会话上的 `OwnerUserId`，不查库（避免与后台工具调用并发访问测试共享 DbContext） |

## 5. 改动文件清单（实际）

| 文件 | 改动类型 |
|------|----------|
| `FCloud3.Services/Ai/AiGenerationSessionManager.cs` | 新增 |
| `FCloud3.Repos/Etc/AmbientUserIdContext.cs` | 新增 |
| `FCloud3.Services/Ai/AiChatService.cs` | 拆分 `GetSuggestions` 为 `StartGeneration` + `Subscribe`；原 `SaveMessages` 拆为 `SaveUserMessage`（生成启动时落库）+ `SaveAssistantMessage`（生成结束时补存），均为接收 Repo 参数的静态方法 |
| `FCloud3.Services/AddToService.cs` | 注册 `AiGenerationSessionManager` 单例 |
| `FCloud3.App/Services/Utils/HttpUserInfoService.cs` | `HttpUserIdProvider` 无 HttpContext 时回退环境用户 Id |
| `FCloud3.App/Controllers/Ai/AiChatController.cs` | 增加 `resumeFromSeq` 参数、`GetGenerationStatus` 端点、放宽限流 |
| `FCloud3.AppFront/.../utils/com/api.ts` | `ai.chat` 新增 `getGenerationStatus` |
| `FCloud3.AppFront/.../AiChatMessageArea.vue` | 断线自动重连、序号跟踪、进入对话时恢复 |
| `FCloud3.Services.Test/Ai/AiChatContextRestoreTest.cs` | 改为走 `StartGeneration` + `Subscribe` |
| `FCloud3.Services.Test/Ai/AiToolServiceTest.cs` | 顺带修复存量编译错误（多余的 `AiConversationRepo` 构造参数） |

## 6. 边界情况处理（实际行为）

### 6.1 生成完成后很久才回来

- 会话已过期清理 → 前端 `GetMessages` 加载完整持久化消息，走现有逻辑；
- 会话未过期但已完成：探测模式（`resumeFromSeq=-1`）静默结束，前端同样改为加载持久化消息，
  不会重复渲染。

### 6.2 生成过程中用户发送新消息

- `TryStart` 拒绝：返回错误 chunk「该对话已有生成任务进行中，请等待完成」。

### 6.3 服务端重启

- 内存会话丢失 → 生成中断；
- 已持久化的消息可通过 `GetMessages` 加载，未持久化的部分丢失（可接受）；
- 重连收到「生成会话不存在或已过期」；探测模式 0 chunk 时前端提示无法恢复、请重新发送。

### 6.4 多标签页同时打开同一对话

- 两个标签页可同时订阅同一会话，**各自收全相同流**（有序缓冲 + 信号天然支持）；
- 一个标签页发送新消息时另一个正在接收：新会话替换已完成的旧会话，旧订阅者
  已收完不受影响；生成进行中则新消息被拒绝（见 6.2）。

## 7. 实现与初稿的差异

1. **DI 生命周期处理（初稿完全未覆盖）**：新增独立作用域解析 + `AmbientUserIdContext`
   用户身份传递（见 1.3 / 3.2.1 / 3.2.3）。这是 fire-and-forget 能正确工作的前提。
2. **Channel → 有序缓冲 + 信号**：修正多订阅者抢 chunk 的问题（见 3.1）。
3. **`Subscribe` 增加 `probe` 模式**：区分「显式断线续传」（会话缺失要报错）与
   「页面加载静默恢复」（会话缺失/已完成要静默，交由持久化消息加载兜底）。
4. **新增 `GetGenerationStatus` 端点**：前端据此决定是否恢复流式接收。
5. **限流放宽为 5 秒 4 次**（初稿仅指出风险，未给数值）。
6. **原 `SaveMessages` 重构**为接收 Repo 参数的静态方法，供后台作用域的实例使用；
   随后进一步拆分为 `SaveUserMessage` / `SaveAssistantMessage`，用户消息改为生成启动时立即落库。
