export interface UserGroup{
    Id:number,
    Name:string,
    AvatarMaterialId?:number,
}
export type UserToGroupRelation = "Inviting"|"Member"

export interface UserGroupListResult{
    InvitingMe:UserGroupListResultItem[],
    MeIn:UserGroupListResultItem[],
    Others:UserGroupListResultItem[]
}
export interface UserGroupListResultItem{
    Id:number,
    Name:string,
    Avatar?:string,
    MemberCount:number
}

export interface UserGroupDetailResult{
    Id:number,
    IsDefaultGroup:boolean,
    Name:string,
    Avatar?:string,
    Owner?:string,
    OwnerId:number,
    CanEdit:boolean,
    CanInvite:boolean,
    IsMember:boolean,
    JoinPending:boolean,
    MeShowItsLabel:boolean,
    Inviting:UserGroupDetailResultMemberItem[],
    FormalMembers:UserGroupDetailResultMemberItem[]
}
export interface UserGroupDetailResultMemberItem{
    Id:number,
    Type:UserToGroupRelation,
    Name:string
}