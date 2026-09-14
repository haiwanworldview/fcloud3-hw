using Aurouscia.TableEditor.Core;
using FCloud3.DbContexts;
using FCloud3.DbContexts.DbSpecific;
using FCloud3.Entities.Files;
using FCloud3.Entities.Table;
using FCloud3.Entities.TextSection;
using FCloud3.Entities.Wiki;
using FCloud3.Repos.Ai;
using FCloud3.Repos.Files;
using FCloud3.Repos.Identities;
using FCloud3.Repos.Table;
using FCloud3.Repos.TextSec;
using FCloud3.Repos.Wiki;
using FCloud3.Services.Ai;
using FCloud3.Services.Etc;
using FCloud3.Services.Test.TestSupport;

namespace FCloud3.Services.Test.Ai
{
    [TestClass]
    public class AiToolServiceTest
    {
        private readonly FCloudContext _ctx;
        private readonly StubUserIdProvider _userIdProvider;
        private readonly AiToolService _svc;

        private const int OwnerUserId = 1;
        private const int OtherUserId = 2;

        public AiToolServiceTest()
        {
            _ctx = FCloudMemoryContext.Create();
            _userIdProvider = new StubUserIdProvider(OwnerUserId);

            var wikiItemRepo = new WikiItemRepo(_ctx, _userIdProvider);
            var wikiParaRepo = new WikiParaRepo(_ctx, _userIdProvider);
            var freeTableRepo = new FreeTableRepo(_ctx, _userIdProvider);
            var textSectionRepo = new TextSectionRepo(_ctx, _userIdProvider);
            var fileItemRepo = new FileItemRepo(_ctx, _userIdProvider);
            var quickSearchService = new QuickSearchService(
                wikiItemRepo,
                wikiParaRepo,
                new UserRepo(_ctx, _userIdProvider),
                new UserGroupRepo(_ctx, _userIdProvider),
                fileItemRepo,
                new MaterialRepo(_ctx, _userIdProvider),
                new FileDirRepo(_ctx, _userIdProvider),
                new WikiToDirRepo(_ctx, _userIdProvider),
                freeTableRepo,
                textSectionRepo,
                _userIdProvider,
                new FakeStorage());
            _svc = new AiToolService(
                wikiItemRepo,
                wikiParaRepo,
                freeTableRepo,
                textSectionRepo,
                fileItemRepo,
                quickSearchService,
                _userIdProvider,
                new FakeLogger<AiToolService>());

            Seed();
        }

        private void Seed()
        {
            _ctx.WikiItems.AddRange(new List<WikiItem>
            {
                new() { Id = 1, Title = "测试词条", UrlPathName = "test-wiki", OwnerUserId = OwnerUserId },
                new() { Id = 2, Title = "封禁词条", UrlPathName = "sealed-wiki", OwnerUserId = OtherUserId, Sealed = true },
                new() { Id = 3, Title = "空词条", UrlPathName = "empty-wiki", OwnerUserId = OwnerUserId },
            });
            _ctx.TextSections.AddRange(new List<TextSection>
            {
                new() { Id = 1, Title = "段落一", Content = "# 一级标题\n正文内容\n## 二级标题" },
                new() { Id = 2, Title = "段落二", Content = "纯文本，没有标题" },
            });
            _ctx.FileItems.Add(new FileItem { Id = 1, DisplayName = "报告.pdf" });

            AuTable auTable = new()
            {
                Name = "数据表",
                Cells =
                [
                    new List<string?> { "姓名", "年龄" },
                    new List<string?> { "张三", "18" },
                ],
                Merges = new()
            };
            FreeTable freeTable = new() { Id = 1, Name = "数据表" };
            freeTable.SetData(auTable);
            _ctx.FreeTables.Add(freeTable);

            _ctx.WikiParas.AddRange(new List<WikiPara>
            {
                // 故意乱序添加，验证输出按 Order 排序
                new() { Id = 2, WikiItemId = 1, ObjectId = 1, Type = WikiParaType.File, Order = 1 },
                new() { Id = 1, WikiItemId = 1, ObjectId = 1, Type = WikiParaType.Text, Order = 0 },
                new() { Id = 4, WikiItemId = 1, ObjectId = 2, Type = WikiParaType.Text, Order = 3, NameOverride = "自定义段落名" },
                new() { Id = 3, WikiItemId = 1, ObjectId = 1, Type = WikiParaType.Table, Order = 2 },
                // 指向不存在的表格，验证降级文案
                new() { Id = 5, WikiItemId = 1, ObjectId = 999, Type = WikiParaType.Table, Order = 4 },
                // 封禁词条的段落
                new() { Id = 6, WikiItemId = 2, ObjectId = 1, Type = WikiParaType.Text, Order = 0 },
            });
            _ctx.SaveChanges();
        }

        [TestMethod]
        public void GetWikiContent_WikiNotFound_ReturnsNotFound()
        {
            var result = _svc.GetWikiContent("not-exist");
            Assert.AreEqual("（未找到指定词条）", result);
        }

        [TestMethod]
        public void GetWikiContent_SealedAndNotOwner_ReturnsNotFound()
        {
            var result = _svc.GetWikiContent("sealed-wiki");
            Assert.AreEqual("（未找到指定词条）", result);
        }

        [TestMethod]
        public void GetWikiContent_SealedButOwner_ReturnsContent()
        {
            _userIdProvider.UserId = OtherUserId;
            var result = _svc.GetWikiContent("sealed-wiki");
            StringAssert.StartsWith(result, "# 封禁词条");
            StringAssert.Contains(result, "## 段落一");
        }

        [TestMethod]
        public void GetWikiContent_NoParas_ReturnsEmpty()
        {
            var result = _svc.GetWikiContent("empty-wiki");
            Assert.AreEqual("（该词条暂无内容）", result);
        }

        [TestMethod]
        public void GetWikiContent_FullContent_TitleHeadingsAndOrder()
        {
            var result = _svc.GetWikiContent("test-wiki");

            // 整段文本以一级词条标题开头
            StringAssert.StartsWith(result, "# 测试词条\n");

            // 段落标题为二级，且按 Order 排序输出
            var idxText = result.IndexOf("## 段落一", StringComparison.Ordinal);
            var idxFile = result.IndexOf("## 报告.pdf", StringComparison.Ordinal);
            var idxTable = result.IndexOf("## 数据表", StringComparison.Ordinal);
            var idxOverride = result.IndexOf("## 自定义段落名", StringComparison.Ordinal);
            Assert.IsTrue(idxText >= 0, "缺少文本段落标题");
            Assert.IsTrue(idxFile > idxText, "文件段落顺序错误");
            Assert.IsTrue(idxTable > idxFile, "表格段落顺序错误");
            Assert.IsTrue(idxOverride > idxTable, "NameOverride 段落顺序错误");

            // 段落内的标题补两个井号：# → ###，## → ####
            StringAssert.Contains(result, "### 一级标题");
            StringAssert.Contains(result, "#### 二级标题");
            Assert.IsFalse(result.Contains("\n# 一级标题"), "段落内一级标题未被补井号");

            // 表格段落输出 CSV 代码块
            StringAssert.Contains(result, "```csv");
            StringAssert.Contains(result, "姓名");

            // 指向不存在表格的段落输出降级文案
            StringAssert.Contains(result, "（表格数据缺失）");
        }

        [TestMethod]
        public void GetWikiContent_TextParaWithNameOverride_OverridesSectionTitle()
        {
            var result = _svc.GetWikiContent("test-wiki");
            // NameOverride 优先于 TextSection.Title
            StringAssert.Contains(result, "## 自定义段落名");
            Assert.IsFalse(result.Contains("段落二"), "NameOverride 不应显示 TextSection.Title");
            StringAssert.Contains(result, "纯文本，没有标题");
        }

        [TestMethod]
        public void GetWikiParaList_WikiNotFound_ReturnsEmpty()
        {
            var result = _svc.GetWikiParaList("not-exist");
            Assert.AreEqual(0, result.Count);
        }

        [TestMethod]
        public void GetWikiParaList_SealedAndNotOwner_ReturnsEmpty()
        {
            var result = _svc.GetWikiParaList("sealed-wiki");
            Assert.AreEqual(0, result.Count);
        }

        [TestMethod]
        public void GetWikiParaList_FullList_IndexNameTypeLength()
        {
            var result = _svc.GetWikiParaList("test-wiki");

            // 按 Order 排序，序号从 1 开始
            Assert.AreEqual(5, result.Count);
            CollectionAssert.AreEqual(new[] { 1, 2, 3, 4, 5 }, result.ConvertAll(x => x.Index));

            Assert.AreEqual("段落一", result[0].Name);
            Assert.AreEqual("文本", result[0].Type);
            Assert.AreEqual("# 一级标题\n正文内容\n## 二级标题".Length, result[0].TextLength);

            Assert.AreEqual("报告.pdf", result[1].Name);
            Assert.AreEqual("文件", result[1].Type);
            Assert.IsNull(result[1].TextLength);

            Assert.AreEqual("数据表", result[2].Name);
            Assert.AreEqual("表格", result[2].Type);
            Assert.IsTrue(result[2].TextLength > 0, "表格段落应提供 CSV 文本长度");

            // NameOverride 优先
            Assert.AreEqual("自定义段落名", result[3].Name);
            Assert.AreEqual("纯文本，没有标题".Length, result[3].TextLength);

            // 指向不存在表格的段落：名称回退、长度为 null
            Assert.AreEqual("（未命名表格段落）", result[4].Name);
            Assert.IsNull(result[4].TextLength);
        }

        [TestMethod]
        public void GetWikiParaList_NoParas_ReturnsEmpty()
        {
            var result = _svc.GetWikiParaList("empty-wiki");
            Assert.AreEqual(0, result.Count);
        }

        [TestMethod]
        public void GetWikiParas_WikiNotFound_ReturnsNotFound()
        {
            var result = _svc.GetWikiParas("not-exist", [1]);
            Assert.AreEqual("（未找到指定词条）", result);
        }

        [TestMethod]
        public void GetWikiParas_SealedAndNotOwner_ReturnsNotFound()
        {
            var result = _svc.GetWikiParas("sealed-wiki", [1]);
            Assert.AreEqual("（未找到指定词条）", result);
        }

        [TestMethod]
        public void GetWikiParas_NoValidIndex_ReturnsNotFoundPara()
        {
            var result = _svc.GetWikiParas("test-wiki", [0, 6, -1]);
            Assert.AreEqual("（未找到指定段落）", result);
        }

        [TestMethod]
        public void GetWikiParas_SelectedSubset_OnlyContainsSelected()
        {
            var result = _svc.GetWikiParas("test-wiki", [1, 3]);

            StringAssert.StartsWith(result, "# 测试词条\n");
            StringAssert.Contains(result, "## 段落一");
            StringAssert.Contains(result, "### 一级标题");
            StringAssert.Contains(result, "## 数据表");
            StringAssert.Contains(result, "```csv");

            Assert.IsFalse(result.Contains("报告.pdf"), "不应包含未指定的文件段落");
            Assert.IsFalse(result.Contains("自定义段落名"), "不应包含未指定的文本段落");
            Assert.IsFalse(result.Contains("（未命名表格段落）"), "不应包含未指定的缺失表格段落");
        }

        [TestMethod]
        public void GetWikiParas_OutOfOrderAndMixedInvalid_KeepsWikiOrderAndSkipsInvalid()
        {
            // 乱序传入且夹杂无效序号：按词条内顺序输出，无效序号跳过
            var result = _svc.GetWikiParas("test-wiki", [4, 99, 2]);

            var idxFile = result.IndexOf("## 报告.pdf", StringComparison.Ordinal);
            var idxOverride = result.IndexOf("## 自定义段落名", StringComparison.Ordinal);
            Assert.IsTrue(idxFile >= 0, "缺少文件段落");
            Assert.IsTrue(idxOverride > idxFile, "输出应按词条内顺序排列");
            Assert.IsFalse(result.Contains("## 段落一"), "不应包含未指定的文本段落");
        }

        [TestMethod]
        public void SearchWiki_ByKeyword_ReturnsMatchingWiki()
        {
            var results = _svc.SearchWiki("测试");
            Assert.AreEqual(1, results.Count);
            Assert.AreEqual("测试词条", results[0].Title);

            // 附带总段落数量与总文本量（文本内容长度 + 表格数据字符串长度，文件段落不计）
            Assert.AreEqual(5, results[0].ParaCount);
            var expectedTextLength =
                "# 一级标题\n正文内容\n## 二级标题".Length
                + "纯文本，没有标题".Length
                + (_ctx.FreeTables.Find(1)?.Data?.Length ?? 0);
            Assert.AreEqual(expectedTextLength, results[0].TotalTextLength);
        }

        [TestMethod]
        public void SearchWiki_KeywordNoMatch_ReturnsEmpty()
        {
            var results = _svc.SearchWiki("不存在的关键词");
            Assert.AreEqual(0, results.Count);
        }

        [TestMethod]
        public void SearchWithinWiki_WikiNotFound_ReturnsEmpty()
        {
            var result = _svc.SearchWithinWiki("not-exist", "正文内容");
            Assert.AreEqual(0, result.Count);
        }

        [TestMethod]
        public void SearchWithinWiki_SealedAndNotOwner_ReturnsEmpty()
        {
            var result = _svc.SearchWithinWiki("sealed-wiki", "正文内容");
            Assert.AreEqual(0, result.Count);
        }

        [TestMethod]
        public void SearchWithinWiki_TextHit_ReturnsParaInfo()
        {
            // 文本段落命中，序号 1-based（按 Order 排序：段落一为第 1 段）
            var result = _svc.SearchWithinWiki("test-wiki", "正文内容");
            Assert.AreEqual(1, result.Count);
            Assert.AreEqual(1, result[0].Index);
            Assert.AreEqual("段落一", result[0].Name);
            Assert.AreEqual("文本", result[0].Type);
            Assert.AreEqual("# 一级标题\n正文内容\n## 二级标题".Length, result[0].TextLength);

            // “标题”同时命中第 1 段（一级标题）与第 4 段（没有标题）
            result = _svc.SearchWithinWiki("test-wiki", "标题");
            CollectionAssert.AreEqual(new[] { 1, 4 }, result.ConvertAll(x => x.Index));
        }

        [TestMethod]
        public void SearchWithinWiki_TableHit_ReturnsParaInfo()
        {
            // 表格段落按 CSV 正文搜索，数据表为第 3 段
            var result = _svc.SearchWithinWiki("test-wiki", "张三");
            Assert.AreEqual(1, result.Count);
            Assert.AreEqual(3, result[0].Index);
            Assert.AreEqual("数据表", result[0].Name);
            Assert.AreEqual("表格", result[0].Type);
            Assert.IsTrue(result[0].TextLength > 0, "表格段落应提供 CSV 文本长度");
        }

        [TestMethod]
        public void SearchWithinWiki_FileParaNotSearched()
        {
            // “报告”仅出现在文件段落名中，文件段落不参与正文搜索
            var result = _svc.SearchWithinWiki("test-wiki", "报告");
            Assert.AreEqual(0, result.Count);
        }

        [TestMethod]
        public void SearchWithinWiki_MultiTermsNonVague_RequiresAllInSamePara()
        {
            // 非模糊模式：两个词须同时命中同一段落，正文内容在第 1 段、张三在第 3 段，故无命中
            var result = _svc.SearchWithinWiki("test-wiki", "正文内容 张三");
            Assert.AreEqual(0, result.Count);
        }

        [TestMethod]
        public void SearchWithinWiki_MultiTermsVague_AnyTermHits()
        {
            // 模糊模式：任一词命中即可
            var result = _svc.SearchWithinWiki("test-wiki", "正文内容 张三", vague: true);
            CollectionAssert.AreEqual(new[] { 1, 3 }, result.ConvertAll(x => x.Index));
        }
    }
}
