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
            logger.LogInformation("AI工具 get_wiki_content 被调用，pathName={PathName}", pathName);

            var wiki = FindAccessibleWiki(pathName, "get_wiki_content");
            if (wiki is null)
                return "（未找到指定词条）";

            var paras = wikiParaRepo.GetParasByWikiId(wiki.Id)
                .OrderBy(x => x.Order)
                .ToList();

            if (paras.Count == 0)
                return "（该词条暂无内容）";

            StringBuilder sb = new();
            sb.Append("# ").Append(wiki.Title ?? pathName);

            for (var index = 0; index < paras.Count; index++)
            {
                var p = paras[index];
                sb.Append("\n\n");
                try
                {
                    if (p.Type == WikiParaType.File)
                    {
                        var file = fileItemRepo.GetById(p.ObjectId);
                        var title = p.NameOverride ?? file?.DisplayName ?? "（未命名文件段落）";
                        sb.Append("## ").Append(title);
                        continue;
                    }

                    if (p.Type == WikiParaType.Table)
                    {
                        var table = freeTableRepo.GetById(p.ObjectId);
                        var title = p.NameOverride ?? table?.Name ?? "（未命名表格段落）";
                        sb.Append("## ").Append(title);
                        if (table is null)
                        {
                            logger.LogWarning(
                                "AI工具 get_wiki_content 表格数据缺失，index={Index}, paraId={ParaId}, objectId={ObjectId}, title={Title}",
                                index, p.Id, p.ObjectId, title);
                            sb.Append("\n（表格数据缺失）");
                            continue;
                        }
                        var csv = AuTableCsvConverter.ConvertToCsv(table.GetData());
                        sb.Append("\n```csv\n").Append(csv).Append("\n```");
                        continue;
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
                        "AI工具 get_wiki_content 处理段落时发生异常，index={Index}, paraId={ParaId}, objectId={ObjectId}, type={Type}",
                        index, p.Id, p.ObjectId, p.Type);
                    sb.Append("## （段落处理异常）\n").Append(ex.Message);
                }
            }

            var result = sb.ToString();
            logger.LogInformation(
                "AI工具 get_wiki_content 调用完成，pathName={PathName}, wikiId={WikiId}, resultLength={ResultLength}",
                pathName, wiki.Id, result.Length);
            return result;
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
                var csv = AuTableCsvConverter.ConvertToCsv(table.GetData());
                return new WikiParaInfo(index + 1, title, WikiParaTypes.Readable(p.Type), csv.Length);
            }

            // 文本段落
            var section = textSectionRepo.GetById(p.ObjectId);
            var textTitle = p.NameOverride ?? section?.Title ?? "（未命名文本段落）";
            return new WikiParaInfo(index + 1, textTitle, WikiParaTypes.Readable(p.Type), section?.Content?.Length);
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

        /// <summary>根据关键词搜索词条（经 QuickSearchService，排除封禁词条但包含当前用户自有的）</summary>
        public List<WikiSearchResult> SearchWiki(string keyword)
        {
            logger.LogInformation("AI工具 search_wiki 被调用，keyword={Keyword}", keyword);
            var res = quickSearchService.SearchWikiItem(keyword, 0, false);
            return res.Items.Take(5).Select(x => new WikiSearchResult(x.Name, x.Desc)).ToList();
        }
    }

    public record WikiSearchResult(string? Title, string? UrlPathName);

    /// <summary>词条目录中的段落信息：序号（1 开始）、名称、类型、文本长度（文件段落无文本，为 null）</summary>
    public record WikiParaInfo(int Index, string Name, string Type, int? TextLength);
}
