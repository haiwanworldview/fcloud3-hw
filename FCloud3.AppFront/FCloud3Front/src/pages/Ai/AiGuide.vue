<template>
    <div class="aiGuidePage">
        <h2>AI 功能使用指引</h2>
        <div class="section">
            <h3>介绍</h3>
            <p>
                AI 助手能满足问题解答、格式检查、创作建议等多种需求。
                可在词条右下角「✨」按钮打开 AI 助手，与其讨论当前正在查看的词条。
                也可以在「顶部栏-创作-AI 助手」页面询问任何问题，AI 将会自动搜索并阅读有关的词条。
            </p>
        </div>
        <div class="section">
            <h3>如何开始使用</h3>
            <p>
                本系统不内置和绑定 AI 模型供应商，仅调用用户配置的 AI 模型。用户可以自行选择合适的模型供应商（如官方 DeepSeek 或更便宜的中转站），或者在自有设备上搭建模型实现完全自主可控。
            </p>
            <p>
                AI 依托用户组管理，每个用户组的组长可以在用户组设置下方找到「AI实例设置」。
            </p>
            <p>
                只有组内的成员有权使用本组的 AI 实例，如果需要使用 AI 功能，
                请联系组长配置 AI 实例，或自己新建用户组，邀请允许使用的成员加入。
                不邀请成员进入用户组，即为仅自己私人使用。
            </p>
            <p>
                可以在提供商处获知 API 地址和 API key，用于在本网站创建实例。
            </p>
        </div>
        <div class="section">
            <h3>支持的模型 (OpenAI-compatible)</h3>
            <div class="modelGroup">
                <h4>✅ 完全支持（推荐）</h4>
                <ul>
                    <li v-for="m in fullySupported" :key="m">{{ m }}</li>
                </ul>
            </div>
            <div class="modelGroup">
                <h4>⚠️ 支持但有限制</h4>
                <ul>
                    <li v-for="m in limited" :key="m">{{ m }}</li>
                </ul>
            </div>
            <div class="modelGroup">
                <h4>❌ 不支持</h4>
                <ul>
                    <li v-for="m in unsupported" :key="m">{{ m }}</li>
                </ul>
            </div>
        </div>
        <div class="section">
            <h3>上下文缓存</h3>
            <p>
                本系统使用 <code>Microsoft.Extensions.AI</code> 进行大模型接入，上下文还原准确，单元测试完备，可确保多轮长对话充分使用模型供应商的“上下文缓存”功能。
            </p>
            <p>
                如果你的提供商“上下文缓存”功能有开关设置，请确保将其启用，这可以明显减少费用开销（缓存命中 Token 更便宜）。
            </p>
            <p>
                详情可见源码中的 <code>vendor-context-caching.md</code> 文件。
            </p>
        </div>
        <div class="section">
            <h3>联网搜索</h3>
            <p>
                本系统不提供模型联网搜索工具。如果你的模型供应商有内置工具可调用，或者想接入第三方搜索工具，请联系管理员。
            </p>
        </div>
    </div>
</template>

<script setup lang="ts">
const fullySupported = [
    'OpenAI 全系列',
    'Anthropic Claude 系列（需启用 OpenAI 兼容模式）',
    'Google Gemini 系列（OpenAI 兼容端点）',
    'DeepSeek 全系列',
    '阿里通义千问 Qwen 系列（DashScope 兼容模式）',
    '智谱 GLM 系列',
    'Moonshot Kimi 系列',
    'Mistral AI 系列',
    'Groq / Together AI / Fireworks AI（托管的开源模型）'
];
const limited = [
    'Llama 3.x：建议配合 vLLM/SGLang 的 JSON 约束使用，原生 function calling 较弱',
    '百度文心 / 腾讯混元 / 字节豆包：支持基础工具调用，复杂参数结构可能不稳定',
    '本地部署模型：需确认 serving 框架（Ollama、LM Studio 等）是否开启 structured output'
];
const unsupported = [
    '纯文本补全模型（text-davinci 系列）',
    '部分轻量级/embedding 专用端点'
];
</script>

<style lang="scss" scoped>
.aiGuidePage {
    max-width: 800px;
    margin: auto;
    margin-top: 30px;
    h2 {
        margin-bottom: 16px;
    }
    .section {
        margin-bottom: 24px;
        h3 {
            margin-bottom: 8px;
            padding-bottom: 6px;
            border-bottom: 1px solid #ddd;
        }
        p {
            line-height: 1.8;
            margin-bottom: 8px;
        }
    }
    .modelGroup {
        margin-bottom: 16px;
        h4 {
            margin-bottom: 6px;
        }
        ul {
            margin: 0 0 0 20px;
            li {
                line-height: 1.8;
            }
        }
    }
    code{
        padding: 2px 4px;
        background-color: #eee;
        color: #333;
        font-family: monospace;
    }
}
</style>
