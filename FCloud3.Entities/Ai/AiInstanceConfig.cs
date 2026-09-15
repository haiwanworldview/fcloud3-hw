using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace FCloud3.Entities.Ai
{
    [Index(nameof(GroupId))]
    [Index(nameof(DefaultDirId))]
    public class AiInstanceConfig : IDbModel
    {
        public int Id { get; set; }
        /// <summary>关联的团体Id</summary>
        public int GroupId { get; set; }
        /// <summary>实例名称，用于在列表中区分不同实例</summary>
        public string? InstanceName { get; set; }
        /// <summary>API Key（加密存储）。单独成列以保持加密边界清晰</summary>
        public string? ApiKey { get; set; }
        /// <summary>是否启用 AI 功能</summary>
        public bool Enabled { get; set; }
        /// <summary>默认 AI 可查看的目录范围（某目录及其子级），0 表示不限</summary>
        public int DefaultDirId { get; set; }
        /// <summary>扩展配置（JSON 序列化的 AiInstanceExtendedConfig）</summary>
        public string? ExtendedConfig { get; set; }

        public int CreatorUserId { get; set; }
        public DateTime Created { get; set; }
        public DateTime Updated { get; set; }
        public bool Deleted { get; set; }

        public const int InstanceNameMaxLength = 64;
        public const int ApiKeyMaxLength = 2048;
    }

    /// <summary>
    /// AI 实例的扩展配置，以 JSON 形式存于 AiInstanceConfig.ExtendedConfig。
    /// 新增配置项时在此添加属性即可，无需变更表结构。
    /// </summary>
    public class AiInstanceExtendedConfig
    {
        /// <summary>API 基础地址，如 https://api.openai.com/v1</summary>
        public string? ApiBaseUrl { get; set; }
        /// <summary>默认模型名称，如 gpt-4o。用户可在创建对话时选择其他模型覆盖。</summary>
        public string? DefaultModelName { get; set; }
        /// <summary>可用模型列表（配置者从供应商完整列表中勾选），新建对话时仅能从中选择；为空表示不限制</summary>
        public List<string> AvailableModels { get; set; } = [];
        /// <summary>系统提示词</summary>
        public string? SystemPrompt { get; set; }
        /// <summary>最大上下文消息数（0表示不限制；达到上限后该对话不允许再发送新消息）</summary>
        public int MaxContextMessages { get; set; }
        /// <summary>每日Token限额（0表示不限）</summary>
        public int DailyTokenLimit { get; set; }
        /// <summary>每月Token限额（0表示不限）</summary>
        public int MonthlyTokenLimit { get; set; }
        /// <summary>选区头部截断字符数。与尾部同时为正数时，选区超长则取头部这么多个字符、
        /// 中间以"\n...\n"连接尾部片段形成精简选区；0 表示不截断（须与尾部同时为 0）</summary>
        public int SelectionHeadTruncateChars { get; set; }
        /// <summary>选区尾部截断字符数。与头部同时为正数时，选区超长则取尾部这么多个字符、
        /// 中间以"\n...\n"连接头部片段形成精简选区；0 表示不截断（须与头部同时为 0）</summary>
        public int SelectionTailTruncateChars { get; set; }

        public const int ApiBaseUrlMaxLength = 512;
        public const int DefaultModelNameMaxLength = 128;
        public const int SystemPromptMaxLength = 4000;
        public const int AvailableModelsMaxCount = 256;

        /// <summary>从 JSON 反序列化；json 为空或反序列化失败时返回新实例，绝不返回 null</summary>
        public static AiInstanceExtendedConfig FromJson(string? json)
        {
            if (string.IsNullOrWhiteSpace(json))
                return new();
            try
            {
                return JsonSerializer.Deserialize<AiInstanceExtendedConfig>(json) ?? new();
            }
            catch (JsonException)
            {
                return new();
            }
        }

        public string ToJson() => JsonSerializer.Serialize(this);
    }
}
