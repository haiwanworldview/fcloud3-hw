using Aurouscia.TableEditor.Core.Csv;
using FCloud3.Entities.Files;
using FCloud3.Entities.Table;
using FCloud3.Entities.TextSection;
using FCloud3.Entities.Wiki;
using FCloud3.Repos.Files;
using FCloud3.Repos.Table;
using FCloud3.Repos.TextSec;
using FCloud3.Repos.Wiki;
using FCloud3.Services.Etc;
using Microsoft.Extensions.Logging;
using System.ComponentModel;
using System.Text;

namespace FCloud3.Services.Ai
{
    public class AiToolService(
        WikiItemRepo wikiItemRepo,
        WikiParaRepo wikiParaRepo,
        FreeTableRepo freeTableRepo,
        TextSectionRepo textSectionRepo,
        FileItemRepo fileItemRepo,
        QuickSearchService quickSearchService,
        IOperatingUserIdProvider userIdProvider,
        ILogger<AiToolService> logger)
    {
        /// <summary>查找词条并校验可见性（不存在或封禁且当前用户非所有者时返回 null）</summary>
        private WikiItem? FindAccessibleWiki(string pathName, string toolName)
        {
            var wiki = wikiItemRepo.GetByUrlPathName(pathName).FirstOrDefault();
            if (wiki is null)
            {
                logger.LogWarning("AI工具 {ToolName} 未找到词条，pathName={PathName}", toolName, pathName);
                return null;
            }

            if (wiki.Sealed && wiki.OwnerUserId != userIdProvider.Get())
            {
                logger.LogWarning(
                    "AI工具 {ToolName} 词条被封禁且当前用户非所有者，pathName={PathName}, wikiId={WikiId}, ownerUserId={OwnerUserId}, currentUserId={CurrentUserId}",
                    toolName, pathName, wiki.Id, wiki.OwnerUserId, userIdProvider.Get());
                return null;
            }
            return wiki;
        }

        /// <summary>获取指定词条的内容（文本段落为解析前原始源码，表格段落转换为 CSV，文件段落仅提供段落名）</summary>
        public string GetWikiContent(string pathName)
        {
            const string toolName = "get_wiki_content";
            logger.LogInformation("AI工具 {ToolName} 被调用，pathName={PathName}", toolName, pathName);

            var wiki = FindAccessibleWiki(pathName, toolName);
            if (wiki is null)
                return "（未找到指定词条）";

            var paras = GetOrderedParas(wiki.Id);
            if (paras.Count == 0)
                return "（该词条暂无内容）";

            return RenderSelectedParas(pathName, wiki, paras, AllIndexes(paras.Count), toolName);
        }

        /// <summary>获取指定词条的指定段落集合（序号从 1 开始，与 get_wiki_para_list 一致），输出格式与 get_wiki_content 相同但仅包含指定段落（按词条内顺序输出）</summary>
        public string GetWikiParas(string pathName,
            [Description("要获取的段落序号列表（从 1 开始），即 get_wiki_para_list 或 search_within_wiki 返回的段落序号")] List<int> paraIndexes)
        {
            const string toolName = "get_wiki_paras";
            logger.LogInformation("AI工具 {ToolName} 被调用，pathName={PathName}, paraIndexes={ParaIndexes}",
                toolName, pathName, string.Join(",", paraIndexes));

            var wiki = FindAccessibleWiki(pathName, toolName);
            if (wiki is null)
                return "（未找到指定词条）";

            var paras = GetOrderedParas(wiki.Id);
            var selected = paraIndexes
                .Distinct()
                .Where(i => i >= 1 && i <= paras.Count)
                .Order()
                .ToList();

            if (selected.Count == 0)
            {
                logger.LogWarning(
                    "AI工具 {ToolName} 未找到指定段落，pathName={PathName}, wikiId={WikiId}, paraIndexes={ParaIndexes}, paraCount={ParaCount}",
                    toolName, pathName, wiki.Id, string.Join(",", paraIndexes), paras.Count);
                return "（未找到指定段落）";
            }

            return RenderSelectedParas(pathName, wiki, paras, selected, toolName);
        }

        private List<WikiPara> GetOrderedParas(int wikiId)
        {
            return wikiParaRepo.GetParasByWikiId(wikiId)
                .OrderBy(x => x.Order)
                .ToList();
        }

        private static List<int> AllIndexes(int count) => Enumerable.Range(1, count).ToList();

        /// <summary>渲染指定序号（1 开始）的段落集合：# 词条标题开头，段落间空行分隔</summary>
        private string RenderSelectedParas(string pathName, WikiItem wiki, List<WikiPara> paras, List<int> selected, string toolName)
        {
            StringBuilder sb = new();
            sb.Append("# ").Append(wiki.Title ?? pathName);
            foreach (var i in selected)
            {
                sb.Append("\n\n");
                AppendPara(sb, paras[i - 1], i - 1, toolName);
            }

            var result = sb.ToString();
            logger.LogInformation(
                "AI工具 {ToolName} 调用完成，pathName={PathName}, wikiId={WikiId}, selectedCount={SelectedCount}, resultLength={ResultLength}",
                toolName, pathName, wiki.Id, selected.Count, result.Length);
            return result;
        }

        /// <summary>向 sb 追加一个段落的渲染结果（## 段落名 + 内容），单段异常不影响其他段落</summary>
        private void AppendPara(StringBuilder sb, WikiPara p, int index, string toolName)
        {
            try
            {
                if (p.Type == WikiParaType.File)
                {
                    var file = fileItemRepo.GetById(p.ObjectId);
                    var title = p.NameOverride ?? file?.DisplayName ?? "（未命名文件段落）";
                    sb.Append("## ").Append(title);
                    return;
                }

                if (p.Type == WikiParaType.Table)
                {
                    var table = freeTableRepo.GetById(p.ObjectId);
                    var title = p.NameOverride ?? table?.Name ?? "（未命名表格段落）";
                    sb.Append("## ").Append(title);
                    if (table is null)
                    {
                        logger.LogWarning(
                            "AI工具 {ToolName} 表格数据缺失，index={Index}, paraId={ParaId}, objectId={ObjectId}, title={Title}",
                            toolName, index, p.Id, p.ObjectId, title);
                        sb.Append("\n（表格数据缺失）");
                        return;
                    }
                    var csv = AuTableCsvConverter.ConvertToCsv(table.GetData());
                    sb.Append("\n```csv\n").Append(csv).Append("\n```");
                    return;
                }

                // 文本段落
                var section = textSectionRepo.GetById(p.ObjectId);
                var textTitle = p.NameOverride ?? section?.Title ?? "（未命名文本段落）";
                var content = ShiftHeadingLines(section?.Content ?? "（文本内容缺失）");
                sb.Append("## ").Append(textTitle).Append('\n').Append(content);
            }
            catch (Exception ex)
            {
                logger.LogError(ex,
                    "AI工具 {ToolName} 处理段落时发生异常，index={Index}, paraId={ParaId}, objectId={ObjectId}, type={Type}",
                    toolName, index, p.Id, p.ObjectId, p.Type);
                sb.Append("## （段落处理异常）\n").Append(ex.Message);
            }
        }

        /// <summary>获取指定词条的目录（段落列表）：按顺序返回每个段落的序号（1 开始）、名称、类型、文本长度；词条不存在或不可见时返回空列表</summary>
        public List<WikiParaInfo> GetWikiParaList(string pathName)
        {
            logger.LogInformation("AI工具 get_wiki_para_list 被调用，pathName={PathName}", pathName);

            var wiki = FindAccessibleWiki(pathName, "get_wiki_para_list");
            if (wiki is null)
                return [];

            var paras = wikiParaRepo.GetParasByWikiId(wiki.Id)
                .OrderBy(x => x.Order)
                .ToList();

            List<WikiParaInfo> result = [];
            for (var index = 0; index < paras.Count; index++)
            {
                var p = paras[index];
                try
                {
                    result.Add(CreateParaInfo(p, index));
                }
                catch (Exception ex)
                {
                    logger.LogError(ex,
                        "AI工具 get_wiki_para_list 处理段落时发生异常，index={Index}, paraId={ParaId}, objectId={ObjectId}, type={Type}",
                        index, p.Id, p.ObjectId, p.Type);
                    result.Add(new WikiParaInfo(index + 1, "（段落处理异常）", WikiParaTypes.Readable(p.Type), null));
                }
            }

            logger.LogInformation(
                "AI工具 get_wiki_para_list 调用完成，pathName={PathName}, wikiId={WikiId}, paraCount={ParaCount}",
                pathName, wiki.Id, result.Count);
            return result;
        }

        private WikiParaInfo CreateParaInfo(WikiPara p, int index)
        {
            if (p.Type == WikiParaType.File)
            {
                var file = fileItemRepo.GetById(p.ObjectId);
                var title = p.NameOverride ?? file?.DisplayName ?? "（未命名文件段落）";
                return new WikiParaInfo(index + 1, title, WikiParaTypes.Readable(p.Type), null);
            }

            if (p.Type == WikiParaType.Table)
            {
                var table = freeTableRepo.GetById(p.ObjectId);
                var title = p.NameOverride ?? table?.Name ?? "（未命名表格段落）";
                if (table is null)
                {
                    logger.LogWarning(
                        "AI工具 get_wiki_para_list 表格数据缺失，index={Index}, paraId={ParaId}, objectId={ObjectId}, title={Title}",
                        index, p.Id, p.ObjectId, title);
                    return new WikiParaInfo(index + 1, title, WikiParaTypes.Readable(p.Type), null);
                }
                return new WikiParaInfo(index + 1, title, WikiParaTypes.Readable(p.Type), GetParaTextLength(p));
            }

            // 文本段落
            var section = textSectionRepo.GetById(p.ObjectId);
            var textTitle = p.NameOverride ?? section?.Title ?? "（未命名文本段落）";
            return new WikiParaInfo(index + 1, textTitle, WikiParaTypes.Readable(p.Type), section?.Content?.Length);
        }

        /// <summary>计算单个段落的文本量（文本段落为内容长度，表格段落为 CSV 长度，文件段落为 null）</summary>
        private int? GetParaTextLength(WikiPara p)
        {
            if (p.Type == WikiParaType.File)
                return null;
            if (p.Type == WikiParaType.Table)
            {
                var table = freeTableRepo.GetById(p.ObjectId);
                return table is null ? null : AuTableCsvConverter.ConvertToCsv(table.GetData()).Length;
            }
            var section = textSectionRepo.GetById(p.ObjectId);
            return section?.Content?.Length;
        }

        /// <summary>为每个以井号开头的行补两个井号（# → ###，## → ####），使段落内标题正确嵌套于段落标题（##）之下</summary>
        private static string ShiftHeadingLines(string content)
        {
            var lines = content.Split('\n');
            for (var i = 0; i < lines.Length; i++)
            {
                if (lines[i].StartsWith('#'))
                    lines[i] = "##" + lines[i];
            }
            return string.Join('\n', lines);
        }

        /// <summary>根据关键词搜索词条（经 QuickSearchService，排除封禁词条但包含当前用户自有的）。返回词条标题、路径名、总段落数量、总文本量（文本段落内容长度与表格段落数据字符串长度之和，为粗略估计值）</summary>
        public List<WikiSearchResult> SearchWiki(
            string keyword,
            [Description("搜索模式：false 时关键词按空格拆成的每个词都必须命中（标题或路径名），结果更精确；true 时各词任一个命中即可，结果更多更宽泛。关键词可包含多个以空格分隔的搜索词。")] bool vague = false)
        {
            logger.LogInformation("AI工具 search_wiki 被调用，keyword={Keyword}, vague={Vague}", keyword, vague);
            var items = quickSearchService.SearchWikiItem(keyword, 0, false, 20, vague).Items.Take(20).ToList();
            if (items.Count == 0)
                return [];

            // 批量查询：所有词条的段落一次取回，文本/表格数据按 Id 集合各一次取回，查询次数与段落数量无关
            var wikiIds = items.ConvertAll(x => x.Id);
            var allParas = wikiParaRepo.GetParasByWikiIds(wikiIds);

            var textObjIds = allParas.Where(p => p.Type == WikiParaType.Text).Select(p => p.ObjectId).Distinct().ToList();
            var tableObjIds = allParas.Where(p => p.Type == WikiParaType.Table).Select(p => p.ObjectId).Distinct().ToList();
            var textLenById = textSectionRepo.GetRangeByIds(textObjIds).ToDictionary(x => x.Id, x => x.Content?.Length ?? 0);
            var tableLenById = freeTableRepo.GetRangeByIds(tableObjIds).ToDictionary(x => x.Id, x => x.Data?.Length ?? 0);

            return items.ConvertAll(x =>
            {
                var wikiParas = allParas.Where(p => p.WikiItemId == x.Id).ToList();
                var totalTextLength = wikiParas.Sum(p => p.Type switch
                {
                    WikiParaType.Text => textLenById.GetValueOrDefault(p.ObjectId),
                    WikiParaType.Table => tableLenById.GetValueOrDefault(p.ObjectId),
                    _ => 0
                });
                return new WikiSearchResult(x.Name, x.Desc, wikiParas.Count, totalTextLength);
            });
        }

        /// <summary>在指定词条的文本段落内容与表格段落数据正文中搜索关键词（忽略大小写），返回命中段落的信息（序号 1 开始，与 get_wiki_para_list 一致）；文件段落不参与搜索。vague 为 false 时关键词按空格拆成的每个词都必须命中同一段落，true 时任一个命中即可</summary>
        public List<WikiParaInfo> SearchWithinWiki(
            string pathName,
            string keyword,
            [Description("搜索模式：false 时关键词按空格拆成的每个词都必须命中，结果更精确；true 时各词任一个命中即可，结果更多更宽泛。关键词可包含多个以空格分隔的搜索词。")] bool vague = false)
        {
            const string toolName = "search_within_wiki";
            logger.LogInformation("AI工具 {ToolName} 被调用，pathName={PathName}, keyword={Keyword}, vague={Vague}",
                toolName, pathName, keyword, vague);

            var wiki = FindAccessibleWiki(pathName, toolName);
            if (wiki is null)
                return [];

            var terms = keyword.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (terms.Length == 0)
                return [];

            var paras = GetOrderedParas(wiki.Id);

            // 批量加载：文本/表格数据各一次查询取回，后续转换与搜索均在内存中进行，查询次数与段落数量无关
            var textObjIds = paras.Where(p => p.Type == WikiParaType.Text).Select(p => p.ObjectId).Distinct().ToList();
            var tableObjIds = paras.Where(p => p.Type == WikiParaType.Table).Select(p => p.ObjectId).Distinct().ToList();
            var textById = textSectionRepo.GetRangeByIds(textObjIds).ToDictionary(x => x.Id);
            var tableById = freeTableRepo.GetRangeByIds(tableObjIds).ToDictionary(x => x.Id);

            List<WikiParaInfo> matched = [];
            for (var i = 0; i < paras.Count; i++)
            {
                var p = paras[i];
                string? content;
                try
                {
                    content = GetSearchableText(p, textById, tableById, toolName);
                }
                catch (Exception ex)
                {
                    logger.LogError(ex,
                        "AI工具 {ToolName} 处理段落时发生异常，index={Index}, paraId={ParaId}, objectId={ObjectId}, type={Type}",
                        toolName, i, p.Id, p.ObjectId, p.Type);
                    continue;
                }
                if (content is null)
                    continue;
                if (MatchTerms(content, terms, vague))
                    matched.Add(CreateMatchedParaInfo(p, i, content, textById, tableById));
            }

            logger.LogInformation(
                "AI工具 {ToolName} 调用完成，pathName={PathName}, wikiId={WikiId}, matchCount={MatchCount}",
                toolName, pathName, wiki.Id, matched.Count);
            return matched;
        }

        /// <summary>为命中段落创建 WikiParaInfo（名称与长度均来自内存中的批量加载结果，不发查询）</summary>
        private static WikiParaInfo CreateMatchedParaInfo(
            WikiPara p,
            int index,
            string content,
            Dictionary<int, TextSection> textById,
            Dictionary<int, FreeTable> tableById)
        {
            if (p.Type == WikiParaType.Table)
            {
                var name = p.NameOverride ?? tableById[p.ObjectId].Name ?? "（未命名表格段落）";
                return new WikiParaInfo(index + 1, name, WikiParaTypes.Readable(p.Type), content.Length);
            }
            var textName = p.NameOverride ?? textById[p.ObjectId].Title ?? "（未命名文本段落）";
            return new WikiParaInfo(index + 1, textName, WikiParaTypes.Readable(p.Type), content.Length);
        }

        /// <summary>从内存中的批量加载结果获取段落用于正文搜索的文本：文本段落为内容原文，表格段落为 CSV，文件段落为 null</summary>
        private string? GetSearchableText(
            WikiPara p,
            Dictionary<int, TextSection> textById,
            Dictionary<int, FreeTable> tableById,
            string toolName)
        {
            if (p.Type == WikiParaType.File)
                return null;
            if (p.Type == WikiParaType.Table)
            {
                if (!tableById.TryGetValue(p.ObjectId, out var table))
                {
                    logger.LogWarning(
                        "AI工具 {ToolName} 表格数据缺失，paraId={ParaId}, objectId={ObjectId}",
                        toolName, p.Id, p.ObjectId);
                    return null;
                }
                return AuTableCsvConverter.ConvertToCsv(table.GetData());
            }
            return textById.GetValueOrDefault(p.ObjectId)?.Content;
        }

        private static bool MatchTerms(string content, string[] terms, bool vague)
        {
            return vague
                ? terms.Any(t => content.Contains(t, StringComparison.OrdinalIgnoreCase))
                : terms.All(t => content.Contains(t, StringComparison.OrdinalIgnoreCase));
        }
    }

    /// <summary>词条搜索结果：标题、路径名、总段落数量、总文本量（文本段落内容长度与表格段落数据字符串长度之和，为粗略估计值，文件段落不计）</summary>
    public record WikiSearchResult(string? Title, string? UrlPathName, int ParaCount, int TotalTextLength);

    /// <summary>词条目录中的段落信息：序号（1 开始）、名称、类型、文本长度（文件段落无文本，为 null）</summary>
    public record WikiParaInfo(int Index, string Name, string Type, int? TextLength);
}
