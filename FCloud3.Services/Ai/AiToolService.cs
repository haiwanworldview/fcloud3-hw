using Aurouscia.TableEditor.Core.Csv;
using FCloud3.Entities.Wiki;
using FCloud3.Repos.Table;
using FCloud3.Repos.TextSec;
using FCloud3.Services.Etc;
using FCloud3.Services.WikiParsing;

namespace FCloud3.Services.Ai
{
    public class AiToolService(
        WikiParsingService wikiParsingService,
        FreeTableRepo freeTableRepo,
        TextSectionRepo textSectionRepo,
        QuickSearchService quickSearchService)
    {
        /// <summary>获取指定词条的内容（文本段落为解析前原始源码，表格段落转换为 CSV，文件段落仅提供段落名）</summary>
        public string? GetWikiContent(string pathName)
        {
            var result = wikiParsingService.GetParsedWiki(pathName);
            if (result.Id == 0) return null;
            var texts = result.Paras
                .Select(p =>
                {
                    // 文件段落（含 xlsx 解析出的段落）：仅提供段落名，标题已含文件名 fallback
                    if (p.IsFromFile || p.ParaType == WikiParaType.File)
                        return $"## {p.Title}";
                    if (p.ParaType == WikiParaType.Table)
                    {
                        var table = freeTableRepo.GetById(p.UnderlyingId);
                        if (table is null)
                            return $"## {p.Title}\n（表格数据缺失）";
                        var csv = AuTableCsvConverter.ConvertToCsv(table.GetData());
                        return $"## {p.Title}\n```csv\n{csv}\n```";
                    }
                    // 文本段落：提供解析前的原始源码，找不到时回退到解析后内容
                    var section = textSectionRepo.GetById(p.UnderlyingId);
                    return $"## {p.Title}\n{section?.Content ?? p.Content}";
                })
                .ToList();
            return string.Join("\n\n", texts);
        }

        /// <summary>根据关键词搜索词条（经 QuickSearchService，排除封禁词条但包含当前用户自有的）</summary>
        public List<WikiSearchResult> SearchWiki(string keyword)
        {
            var res = quickSearchService.SearchWikiItem(keyword, 0, false);
            return res.Items.Take(5).Select(x => new WikiSearchResult(x.Name, x.Desc)).ToList();
        }
    }

    public record WikiSearchResult(string? Title, string? UrlPathName);
}
