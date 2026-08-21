using Aurouscia.TableEditor.Core.Csv;
using FCloud3.Entities.Wiki;
using FCloud3.Repos.Table;
using FCloud3.Repos.Wiki;
using FCloud3.Services.Etc;
using FCloud3.Services.WikiParsing;

namespace FCloud3.Services.Ai
{
    public class AiToolService(
        WikiParsingService wikiParsingService,
        WikiItemRepo wikiItemRepo,
        FreeTableRepo freeTableRepo,
        QuickSearchService quickSearchService)
    {
        /// <summary>获取指定词条的纯文本内容（用于 AI 分析，表格段落以 CSV 格式提供）</summary>
        public string? GetWikiContent(string pathName)
        {
            var result = wikiParsingService.GetParsedWiki(pathName);
            if (result.Id == 0) return null;
            // 提取文本段落的纯文本，表格段落转换为 CSV
            var texts = result.Paras
                .Where(p => p.ParaType == WikiParaType.Text || p.ParaType == WikiParaType.Table)
                .Select(p =>
                {
                    if (p.ParaType == WikiParaType.Table)
                    {
                        var table = freeTableRepo.GetById(p.UnderlyingId);
                        if (table is null)
                            return $"## {p.Title}\n（表格数据缺失）";
                        var csv = AuTableCsvConverter.ConvertToCsv(table.GetData());
                        return $"## {p.Title}\n```csv\n{csv}\n```";
                    }
                    return $"## {p.Title}\n{p.Content}";
                })
                .ToList();
            return string.Join("\n\n", texts);
        }

        /// <summary>根据关键词搜索词条</summary>
        public List<WikiSearchResult> SearchWiki(string keyword)
        {
            var q = wikiItemRepo.QuickSearch(keyword, false, 0);
            return q.Take(5).Select(x => new WikiSearchResult(x.Title, x.UrlPathName)).ToList();
        }
    }

    public record WikiSearchResult(string? Title, string? UrlPathName);
}
