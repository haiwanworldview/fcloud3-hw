import { DiffDisplayFrag } from "../diff/diffContentDetails";
import { WikiParaType } from "../wiki/wikiParaType";

export interface WikiContentSearchResult
{
    WikiItems:WikiContentSearchResultWikiItem[];
}
export interface WikiContentSearchResultWikiItem
{
    WikiUrlPathName:string 
    WikiTitle:string 
    Paras:Array<WikiContentSearchResultWikiPara>
}
export interface WikiContentSearchResultWikiPara
{
    ParaTitle:string
    Took:Array<DiffDisplayFrag>
    /** 对应 WikiPara 记录Id，用于在词条页定位段落 */
    ParaId:number
    /** 段落类型：文本/表格/文件 */
    ParaType:WikiParaType
    /** 段落对应的文本段/表格/文件Id */
    ObjectId:number
}