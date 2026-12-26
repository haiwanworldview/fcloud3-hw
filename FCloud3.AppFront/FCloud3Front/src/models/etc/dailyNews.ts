export interface SmallNews
{
    Title?:string|null
    Link?:string|null
}
export interface DailyNews
{
    MainTitle?:string|null
    MainLink?:string|null
    MainImageFileItemId?:number|null
    MainImageUrl?:string|null
    SmallNews:Array<SmallNews>
}
export interface DailyNewsSaveRequest
{
    MainTitle?:string|null
    MainLink?:string|null
    MainImageFileItemId?:number|null
    SmallNews:Array<SmallNews>
}
export interface DailyNewsImageItem
{
    FileItemId:number
    Name:string
    Url:string
}
