export interface WikiItem{
    Id:number,
    Title:string,
    Description?:string,
    UrlPathName:string,
    OwnerId:number,
    AllowCopy:number,
    CoverFileId?:number|null
}

export interface WikiInDirLocationView{
    WikiId:number
    Title:string
    Locations:WikiInDirLocationItem[]
}
export interface WikiInDirLocationItem{
    Id:number,
    NameChain:string
}