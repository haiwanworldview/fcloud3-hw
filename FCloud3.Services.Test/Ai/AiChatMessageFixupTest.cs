using System.ClientModel.Primitives;
using System.Text.Json;
using FCloud3.Services.Ai;
using Microsoft.Extensions.AI;

namespace FCloud3.Services.Test.Ai
{
    /// <summary>
    /// 验证 <see cref="AiChatService.PrepareMessagesForProvider"/> 的供应商兼容性修正：
    /// 空文本剥离（问题清单 13）与思考模型 reasoning_content 回传（问题清单 14）。
    /// </summary>
    [TestClass]
    public class AiChatMessageFixupTest
    {
        private static string SerializeRaw(ChatMessage msg)
        {
            Assert.IsInstanceOfType<OpenAI.Chat.AssistantChatMessage>(msg.RawRepresentation);
            var raw = (OpenAI.Chat.AssistantChatMessage)msg.RawRepresentation;
            return ModelReaderWriter.Write(raw).ToString();
        }

        [TestMethod]
        public void ReasoningToolCallMessage_WritesBackReasoningContent()
        {
            var msg = new ChatMessage(ChatRole.Assistant,
            [
                new TextReasoningContent("用户想搜索词条，应调用 search_wiki"),
                new TextContent("好的，我来查一下"),
                new FunctionCallContent("call_1", "search_wiki",
                    new Dictionary<string, object?> { ["keyword"] = "测试" })
            ]);

            var result = AiChatService.PrepareMessagesForProvider([msg]).ToList();

            Assert.AreEqual(1, result.Count);
            using var doc = JsonDocument.Parse(SerializeRaw(result[0]));
            var root = doc.RootElement;
            Assert.AreEqual("用户想搜索词条，应调用 search_wiki",
                root.GetProperty("reasoning_content").GetString());
            Assert.AreEqual("好的，我来查一下", root.GetProperty("content").GetString());
            var toolCalls = root.GetProperty("tool_calls");
            Assert.AreEqual(1, toolCalls.GetArrayLength());
            Assert.AreEqual("call_1", toolCalls[0].GetProperty("id").GetString());
            Assert.AreEqual("search_wiki", toolCalls[0].GetProperty("function").GetProperty("name").GetString());
            using var argsDoc = JsonDocument.Parse(
                toolCalls[0].GetProperty("function").GetProperty("arguments").GetString()!);
            Assert.AreEqual("测试", argsDoc.RootElement.GetProperty("keyword").GetString());
        }

        [TestMethod]
        public void ReasoningToolCallMessage_EmptyTextStripped()
        {
            var msg = new ChatMessage(ChatRole.Assistant,
            [
                new TextReasoningContent("需要调用工具"),
                new TextContent(""),
                new FunctionCallContent("call_1", "search_wiki", new Dictionary<string, object?>())
            ]);

            var result = AiChatService.PrepareMessagesForProvider([msg]).ToList();

            Assert.AreEqual(1, result.Count);
            using var doc = JsonDocument.Parse(SerializeRaw(result[0]));
            var root = doc.RootElement;
            Assert.AreEqual("需要调用工具", root.GetProperty("reasoning_content").GetString());
            Assert.AreEqual(1, root.GetProperty("tool_calls").GetArrayLength());
            // 空文本已被剥离，不应出现空白 content
            if (root.TryGetProperty("content", out var content) && content.ValueKind == JsonValueKind.String)
                Assert.AreNotEqual("", content.GetString());
        }

        [TestMethod]
        public void ReasoningToolCallMessage_MultipleToolCalls_AllPreserved()
        {
            var msg = new ChatMessage(ChatRole.Assistant,
            [
                new TextReasoningContent("需要连续调用两个工具"),
                new FunctionCallContent("call_1", "search_wiki", new Dictionary<string, object?>()),
                new FunctionCallContent("call_2", "get_wiki_content", new Dictionary<string, object?>())
            ]);

            var result = AiChatService.PrepareMessagesForProvider([msg]).ToList();

            Assert.AreEqual(1, result.Count);
            using var doc = JsonDocument.Parse(SerializeRaw(result[0]));
            var root = doc.RootElement;
            Assert.AreEqual("需要连续调用两个工具", root.GetProperty("reasoning_content").GetString());
            var toolCalls = root.GetProperty("tool_calls");
            Assert.AreEqual(2, toolCalls.GetArrayLength());
            Assert.AreEqual("call_1", toolCalls[0].GetProperty("id").GetString());
            Assert.AreEqual("search_wiki", toolCalls[0].GetProperty("function").GetProperty("name").GetString());
            Assert.AreEqual("call_2", toolCalls[1].GetProperty("id").GetString());
            Assert.AreEqual("get_wiki_content", toolCalls[1].GetProperty("function").GetProperty("name").GetString());
        }

        [TestMethod]
        public void ReasoningContent_SpecialCharacters_RoundTrips()
        {
            // 引号、换行、emoji 等特殊字符经 JsonPatch 写入后应原样序列化
            const string reasoning = "含\"引号\"、\n换行和 emoji ✨";
            var msg = new ChatMessage(ChatRole.Assistant,
            [
                new TextReasoningContent(reasoning),
                new FunctionCallContent("call_1", "search_wiki", new Dictionary<string, object?>())
            ]);

            var result = AiChatService.PrepareMessagesForProvider([msg]).ToList();

            Assert.AreEqual(1, result.Count);
            using var doc = JsonDocument.Parse(SerializeRaw(result[0]));
            Assert.AreEqual(reasoning, doc.RootElement.GetProperty("reasoning_content").GetString());
        }

        [TestMethod]
        public void PlainAssistantReasoningMessage_NotTransformed()
        {
            // 无工具调用的 assistant 消息不需要回传 reasoning_content，原样透传
            var msg = new ChatMessage(ChatRole.Assistant,
            [
                new TextReasoningContent("一些思考"),
                new TextContent("回复内容")
            ]);

            var result = AiChatService.PrepareMessagesForProvider([msg]).ToList();

            Assert.AreEqual(1, result.Count);
            Assert.AreSame(msg, result[0]);
            Assert.IsNull(result[0].RawRepresentation);
        }

        [TestMethod]
        public void ToolCallMessage_WhitespaceReasoning_NotTransformed()
        {
            // 思考内容为空白时不回传 reasoning_content，但仍应剥离空文本
            var msg = new ChatMessage(ChatRole.Assistant,
            [
                new TextReasoningContent("  "),
                new TextContent(""),
                new FunctionCallContent("call_1", "search_wiki", new Dictionary<string, object?>())
            ]);

            var result = AiChatService.PrepareMessagesForProvider([msg]).ToList();

            Assert.AreEqual(1, result.Count);
            Assert.IsNull(result[0].RawRepresentation);
            // 空文本被剥离，保留空白思考内容（未触发回传）与工具调用
            Assert.AreEqual(2, result[0].Contents.Count);
            Assert.IsInstanceOfType<TextReasoningContent>(result[0].Contents[0]);
            Assert.IsInstanceOfType<FunctionCallContent>(result[0].Contents[1]);
        }

        [TestMethod]
        public void UserMessage_Untouched()
        {
            var msg = new ChatMessage(ChatRole.User, "你好");
            var result = AiChatService.PrepareMessagesForProvider([msg]).ToList();
            Assert.AreEqual(1, result.Count);
            Assert.AreSame(msg, result[0]);
        }
    }
}
