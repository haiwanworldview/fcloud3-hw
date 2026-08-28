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
        /// <summary>获取指定词条的内容（文本段落为解析前原始源码，表格段落转换为 CSV，文件段落仅提供段落名）</summary>
        public string GetWikiContent(string pathName)
        {
            logger.LogInformation("AI工具 get_wiki_content 被调用，pathName={PathName}", pathName);

            var wiki = wikiItemRepo.GetByUrlPathName(pathName).FirstOrDefault();
            if (wiki is null)
            {
                logger.LogWarning("AI工具 get_wiki_content 未找到词条，pathName={PathName}", pathName);
                return "（未找到指定词条）";
            }

            if (wiki.Sealed && wiki.OwnerUserId != userIdProvider.Get())
            {
                logger.LogWarning(
                    "AI工具 get_wiki_content 词条被封禁且当前用户非所有者，pathName={PathName}, wikiId={WikiId}, ownerUserId={OwnerUserId}, currentUserId={CurrentUserId}",
                    pathName, wiki.Id, wiki.OwnerUserId, userIdProvider.Get());
                return "（未找到指定词条）";
            }

            var paras = wikiParaRepo.GetParasByWikiId(wiki.Id)
                .OrderBy(x => x.Order)
                .ToList();

            var texts = paras
                .Select((p, index) =>
                {
                    try
                    {
                        if (p.Type == WikiParaType.File)
                        {
                            var file = fileItemRepo.GetById(p.ObjectId);
                            var title = p.NameOverride ?? file?.DisplayName ?? "（未命名文件段落）";
                            return $"## {title}";
                        }

                        if (p.Type == WikiParaType.Table)
                        {
                            var table = freeTableRepo.GetById(p.ObjectId);
                            var title = p.NameOverride ?? table?.Name ?? "（未命名表格段落）";
                            if (table is null)
                            {
                                logger.LogWarning(
                                    "AI工具 get_wiki_content 表格数据缺失，index={Index}, paraId={ParaId}, objectId={ObjectId}, title={Title}",
                                    index, p.Id, p.ObjectId, title);
                                return $"## {title}\n（表格数据缺失）";
                            }
                            var csv = AuTableCsvConverter.ConvertToCsv(table.GetData());
                            return $"## {title}\n```csv\n{csv}\n```";
                        }

                        // 文本段落
                        var section = textSectionRepo.GetById(p.ObjectId);
                        var textTitle = p.NameOverride ?? section?.Title ?? "（未命名文本段落）";
                        var content = section?.Content ?? "（文本内容缺失）";
                        return $"## {textTitle}\n{content}";
                    }
                    catch (Exception ex)
                    {
                        logger.LogError(ex,
                            "AI工具 get_wiki_content 处理段落时发生异常，index={Index}, paraId={ParaId}, objectId={ObjectId}, type={Type}",
                            index, p.Id, p.ObjectId, p.Type);
                        return $"## （段落处理异常）\n{ex.Message}";
                    }
                })
                .ToList();

            if (texts.Count == 0)
                return "（该词条暂无内容）";

            var result = string.Join("\n\n", texts);
            logger.LogInformation(
                "AI工具 get_wiki_content 调用完成，pathName={PathName}, wikiId={WikiId}, resultLength={ResultLength}",
                pathName, wiki.Id, result.Length);
            return result;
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
}
