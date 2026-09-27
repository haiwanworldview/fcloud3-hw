using FCloud3.Services.Ai;

namespace FCloud3.Services.Test.Ai
{
    /// <summary>
    /// 验证 <see cref="AiGenerationSessionManager.GenerationSession"/> 的工具调用记录与结果回填：
    /// CallId 精确匹配、缺失时回退最早未回填、快照副本立即反映结果
    /// </summary>
    [TestClass]
    public class AiGenerationSessionToolCallTest
    {
        private static AiGenerationSessionManager.GenerationSession NewSession()
            => new(1, 100);

        [TestMethod]
        public void CompleteByCallId_OnlyMatchingCallGetsResult()
        {
            var session = NewSession();
            session.AddToolCall("search_wiki", "{\"keyword\":\"甲\"}", "call_1");
            session.AddToolCall("search_wiki", "{\"keyword\":\"乙\"}", "call_2");

            session.CompleteToolCall("call_2", "结果乙");

            var calls = session.ToolCallsSnapshot();
            Assert.AreEqual(2, calls.Count);
            Assert.IsNull(calls[0].Result);
            Assert.AreEqual("结果乙", calls[1].Result);
            Assert.AreEqual("call_1", calls[0].CallId);
            Assert.AreEqual("call_2", calls[1].CallId);
        }

        [TestMethod]
        public void CompleteWithNullCallId_FallsBackToEarliestIncomplete()
        {
            var session = NewSession();
            session.AddToolCall("get_wiki_content", "{\"pathName\":\"a\"}", "call_1");
            session.AddToolCall("get_wiki_content", "{\"pathName\":\"b\"}", "call_2");

            // 供应商未带 CallId：回填最早未完成的调用
            session.CompleteToolCall(null, "结果1");
            session.CompleteToolCall(null, "结果2");

            var calls = session.ToolCallsSnapshot();
            Assert.AreEqual("结果1", calls[0].Result);
            Assert.AreEqual("结果2", calls[1].Result);
        }

        [TestMethod]
        public void CompleteUnknownCallId_NothingChanges()
        {
            var session = NewSession();
            session.AddToolCall("search_wiki", "{}", "call_1");

            session.CompleteToolCall("call_不存在", "孤儿结果");

            var calls = session.ToolCallsSnapshot();
            Assert.AreEqual(1, calls.Count);
            Assert.IsNull(calls[0].Result);
        }

        [TestMethod]
        public void SnapshotAfterComplete_ReflectsResultImmediately()
        {
            var session = NewSession();
            session.AddToolCall("search_wiki", "{}", "call_1");
            // 每个 chunk 携带的是快照拷贝：回填不应影响之前取出的拷贝
            var before = session.ToolCallsSnapshot();
            session.CompleteToolCall("call_1", "结果");

            var after = session.ToolCallsSnapshot();
            Assert.IsNull(before[0].Result);
            Assert.AreEqual("结果", after[0].Result);
        }
    }
}
