import { truncate } from 'lodash-es';
import { IndexQuery, IndexResult } from "@/components/Index/index";
import { User, UserType } from "@/models/identities/user";
import { TextSection, TextSectionMeta, TextSectionPreviewResponse } from "@/models/textSection/textSection";
import { WikiParaDisplay, WikiParaRawContentRes } from "@/models/wiki/wikiPara";
import { WikiParaType } from "@/models/wiki/wikiParaType";
import { HttpClient } from "./httpClient";
import { IdentityInfo } from "../globalStores/identityInfo";
import { FileItem, FileItemDetail, FileUploadRequest, StagingFile } from "@/models/files/fileItem";
import { CustomStickerItem } from "@/models/files/customSticker";
import { FileDirIndexResult, PutInFileRequest, PutInThingsRequest, FileDirPutInResult, FileDirCreateRequest, FileDirShortcut } from '@/models/files/fileDir';
import { FileDir } from "@/models/files/fileDir";
import { QuickSearchResult } from '@/models/etc/quickSearch';
import { UserGroup, UserGroupDetailResult, UserGroupListResult } from '@/models/identities/userGroup';
import { WikiInDirLocationView, WikiItem } from '@/models/wiki/wikiItem';
import type { WikiViolationView } from '@/models/wiki/wikiViolation';
import { FreeTable, FreeTableMeta } from '@/models/table/freeTable';
import { AuthGrant, AuthGrantOn, AuthGrantViewModel } from '@/models/identities/authGrant';
import { WikiTemplate, WikiTemplateListItem, WikiTemplatePreviewResponse } from '@/models/wikiParsing/wikiTemplate';
import { WikiParsingResult } from '@/models/wikiParsing/wikiParsingResult';
import { WikiRulesCommonsResult } from '@/models/wikiParsing/wikiRulesCommonsResult';
import { WikiTitleContainAutoFillResult, WikiTitleContainGetAllRequest, WikiTitleContainListModel, WikiTitleContainSetAllRequest, WikiTitleContainType } from '@/models/wiki/wikiTitleContain';
import { DiffContentType } from '@/models/diff/diffContentTypes';
import { DiffContentHistoryResult } from '@/models/diff/diffContentHistories';
import { DiffContentDetailResult } from '@/models/diff/diffContentDetails';
import { HeartbeatRequest } from '@/models/etc/heartbeat';
import { Comment, CommentTargetType, CommentViewResult } from '@/models/messages/comment';
import { NotifViewResult, NotificationGetRequest } from '@/models/messages/notification';
import { ChatConversation, ChatHistory, ChatMessage } from '@/models/messages/chat';
import { GroupChatGroupItem, GroupChatHistory, GroupChatMessage, GroupChatReaction, GroupChatReactor, GroupChatOnlineResult } from '@/models/messages/groupChat';
import { ChatDirectMuteResult, ChatModerationStatus, ChatReportListResult } from '@/models/messages/chatModeration';
import { ChatForwardResult } from '@/models/messages/chatForward';
import { OpRecordGetRequest, OpRecordViewResult, OpRecordViewModel } from '@/models/messages/opRecord';
import { LatestWorkViewItem } from '@/models/etc/latestWork';
import { WikiRecommendModel } from '@/models/wikiParsing/wikiRecommend';
import { WikiCenteredHomePage } from '@/models/etc/wikiCenteredHomePage';
import { DailyNews, DailyNewsSaveRequest, DailyNewsImageItem } from '@/models/etc/dailyNews';
import { SiteStatistics, SiteVisitCount } from '@/models/etc/siteStatistics';
import { SiteAnnouncementData, AdminUserDetail, AdminGroupDetail, AdminWikiDetail, AdminMaterialDetail, LoginRestrictionItem, IssueItem, DailyLogItem, AdminFileDetail, InviteCodeItem, HumanVerificationFailureItem, HumanVerificationSettingData, HumanVerificationPreset, HumanVerificationOverride, EmailSettingsData, AdminChatLogResult, AdminQueryLinkTarget, AdminQuerySearchItem, AdminStatusData, AdminStatusMomentData } from '@/models/etc/adminPanel';
import { WikiDisplayInfo } from '@/models/wikiParsing/wikiDisplayInfo';
import { WikiContentSearchResult } from '@/models/etc/wikiContentSearchResult';
import { MyWikisOverallResp } from '@/models/etc/myWikisOverall';
import { WikiSelectedDto } from '@/models/wiki/wikiSelected';
import { WikiTopBriefOfDirRequest, WikiTopBriefOfDirResponse } from '@/models/etc/wikiTopBriefsOfDir';
import { ImportPreview, FileStatusResult } from '@/models/etc/wikiImportExport';
import { AiInstanceConfig, AiInstanceConfigEditModel, AiInstanceConfigSummary, AiAvailableModelsResult } from '@/models/ai/aiInstanceConfig';
import { AiConversation, AiMessage } from '@/models/ai/aiConversation';
import { AiUsageRecordViewItem, ConfigUsageSummary, UsageTrendBucket } from '@/models/ai/aiUsage';


export class Api{
    private httpClient: HttpClient;
    constructor(httpClient:HttpClient){
        this.httpClient = httpClient;
    }
    identites = {
        auth:{
            login: async(reqObj:{userName:string,password:string,expHours:number,humanVerificationTicket?:string})=>{
                var res = await this.httpClient.request(
                    "/api/Auth/Login",
                    "postForm",
                    reqObj,
                    "已成功登录",
                    true);
                if(res.success){
                    return res.data["token"] as string;
                }
            },
            sendPasswordResetCode: async(userName:string, email:string, humanVerificationTicket?:string)=>{
                var res = await this.httpClient.request(
                    "/api/User/SendPasswordResetCode",
                    "postForm",
                    {userName, email, humanVerificationTicket},
                    "验证码已发送，请查收邮件",
                    true)
                return res.success
            },
            resetPasswordByEmail: async(userName:string, email:string, code:string, newPwd:string)=>{
                var res = await this.httpClient.request(
                    "/api/User/ResetPasswordByEmail",
                    "postForm",
                    {userName, email, code, newPwd},
                    "密码已重置，请使用新密码登录",
                    true)
                return res.success
            },
            identityTest: async()=>{
                var res = await this.httpClient.request(
                    "/api/Auth/IdentityTest",
                    "get")
                if(res.success){
                    return res.data as IdentityInfo
                }
            },
        },
        user:{
            create: async(name:string, pwd:string, inviteCode?:string, humanVerificationTicket?:string)=>{
                var res = await this.httpClient.request(
                    "/api/User/Create",
                    "postForm",
                    {name, pwd, inviteCode, humanVerificationTicket},
                    "已成功注册",
                    true
                )
                return res.success
            },
            edit: async()=>{
                var res = await this.httpClient.request(
                    "/api/User/Edit",
                    "get")
                if(res.success){
                    return res.data as User
                }
            },
            verifyPwd: async(password:string)=>{
                var res = await this.httpClient.request(
                    "/api/User/VerifyPwd",
                    "postForm",
                    {password},
                    undefined,undefined,true)
                return res.success
            },
            sendHighRiskActionEmailCode: async(humanVerificationTicket?:string)=>{
                var res = await this.httpClient.request(
                    "/api/User/SendHighRiskActionEmailCode",
                    "postForm",
                    {humanVerificationTicket},
                    undefined,
                    undefined,
                    true)
                return res.success
            },
            verifyHighRiskActionEmailCode: async(code:string)=>{
                var res = await this.httpClient.request(
                    "/api/User/VerifyHighRiskActionEmailCode",
                    "postForm",
                    {code},
                    undefined,
                    undefined,
                    true)
                if(res.success){
                    return res.data as string
                }
            },
            editExe: async(user:User, verifyPwd?:string)=>{
                var res = await this.httpClient.request(
                    "/api/User/EditExe",
                    "postRaw",
                    {...user, VerifyPwd: verifyPwd},
                    "修改成功",
                    true)
                if(res.success){
                    return true
                }
            },
            sendBindEmailCode: async(email:string, humanVerificationTicket?:string)=>{
                var res = await this.httpClient.request(
                    "/api/User/SendBindEmailCode",
                    "postForm",
                    {email, humanVerificationTicket},
                    "验证码已发送，请查收邮件",
                    true)
                return res.success
            },
            getEmailNotifySetting: async()=>{
                var res = await this.httpClient.request(
                    "/api/User/GetEmailNotifySetting",
                    "get")
                if(res.success){
                    return res.data as {Enabled:boolean; DelayMinutes:number; Email?:string|null}
                }
            },
            setEmailNotifySetting: async(enabled:boolean, delayMinutes:number)=>{
                var res = await this.httpClient.request(
                    "/api/User/SetEmailNotifySetting",
                    "postRaw",
                    {Enabled:enabled, DelayMinutes:delayMinutes},
                    "设置已保存",
                    true)
                return res.success
            },
            bindEmail: async(email:string, code:string, verifyPwd:string)=>{
                var res = await this.httpClient.request(
                    "/api/User/BindEmail",
                    "postForm",
                    {email, code, verifyPwd},
                    "邮箱已保存",
                    true)
                return res.success
            },
            requestMember:async()=>{
                const resp = await this.httpClient.request(
                    "/api/User/RequestMember",
                    "postForm",
                    {},
                    "申请已发送，请等待超管处理",
                    true
                )
                return resp.success
            },
            answerMemberRequest:async(notificationId:number, accept:boolean)=>{
                const resp = await this.httpClient.request(
                    "/api/User/AnswerMemberRequest",
                    "postForm",
                    {notificationId, accept},
                    "操作成功",
                    true
                )
                return resp.success
            },
            memberApplyState:async()=>{
                const resp = await this.httpClient.request(
                    "/api/User/MemberApplyState",
                    "get"
                )
                if(resp.success){
                    return resp.data as {Pending:boolean}
                }
            },
            resetPwd: async(id:number, pwd:string)=>{
                let res = await this.httpClient.request(
                    "/api/User/ResetPwd",
                    "postForm",
                    {id,pwd},"重置成功",true)
                return res.success;
            },
            index: async(q:IndexQuery)=>{
                var res = await this.httpClient.request(
                    "/api/User/Index",
                    "postRaw",
                    q)
                if(res.success){
                    return res.data as IndexResult
                }
            },
            getInfoByName: async(name:string)=>{
                var res = await this.httpClient.request(
                    "/api/User/GetInfoByName",
                    "get",
                    {name:name}
                )
                if(res.success){
                    return res.data as User
                }
            },
            replaceAvatar:async(id:number, materialId:number)=>{
                const res = await this.httpClient.request(
                    "/api/User/ReplaceAvatar",
                    "postForm",
                    {
                        id, materialId
                    },
                    "成功替换头像",
                    true
                )
                return res.success
            },
            setUserType:async(id:number, type:UserType)=>{
                const res = await this.httpClient.request(
                    "/api/User/SetUserType",
                    "postForm",
                    {
                        id, type
                    },
                    "成功设置身份",
                    true
                )
                return res.success
            },
            deactivate: async(verifyPwd:string)=>{
                var res = await this.httpClient.request(
                    "/api/User/Deactivate",
                    "postForm",
                    {verifyPwd},
                    "账户已注销",
                    true
                )
                return res.success
            },
            getInfo: async(id:number)=>{
                var res = await this.httpClient.request(
                    "/api/User/GetInfo",
                    "get",
                    {id})
                if(res.success){
                    return res.data as User
                }
            },
        },
        userGroup:{
            create:async(name:string)=>{
                const resp = await this.httpClient.request(
                    "/api/UserGroup/Create",
                    "postForm",
                    {name},
                    "创建成功",
                    true
                )
                return resp.success;
            },
            getList:async(search?:string)=>{
                const resp = await this.httpClient.request(
                    "/api/UserGroup/GetList",
                    "get",
                    {search:search||null}
                )
                if(resp.success){
                    return resp.data as UserGroupListResult
                }
            },
            getDetail:async(id:number)=>{
                const resp = await this.httpClient.request(
                    "/api/UserGroup/GetDetail",
                    "get",
                    {id}
                )
                if(resp.success){
                    return resp.data as UserGroupDetailResult
                }
            },
            edit:async(id:number)=>{
                const resp = await this.httpClient.request(
                    "/api/UserGroup/Edit",
                    "get",
                    {id}
                )
                if(resp.success){
                    return resp.data as UserGroup
                }
            },
            editExe:async(data:UserGroup)=>{
                const resp = await this.httpClient.request(
                    "/api/UserGroup/EditExe",
                    "postRaw",
                    data,
                    "保存成功",
                    true
                )
                return resp.success;
            },
            replaceAvatar:async(id:number, materialId:number)=>{
                const resp = await this.httpClient.request(
                    "/api/UserGroup/ReplaceAvatar",
                    "postForm",
                    {id, materialId},
                    "头像已更新",
                    true
                )
                return resp.success
            },
            setShowLabel:async(id:number, showLabel:boolean)=>{
                const resp = await this.httpClient.request(
                    "/api/userGroup/setShowLabel",
                    "postForm",
                    {id, showLabel},
                    "设置成功", true
                )
                return resp.success
            },
            addUserToGroup:async(userId:number,groupId:number)=>{
                const resp = await this.httpClient.request(
                    "/api/UserGroup/AddUserToGroup",
                    "get",
                    {userId,groupId},
                    "成功邀请",
                    true
                )
                return resp.success
            },
            requestJoin:async(groupId:number)=>{
                const resp = await this.httpClient.request(
                    "/api/UserGroup/RequestJoin",
                    "postForm",
                    {groupId},
                    "申请已发送，请等待组长处理",
                    true
                )
                return resp.success
            },
            answerJoinRequest:async(notificationId:number, accept:boolean)=>{
                const resp = await this.httpClient.request(
                    "/api/UserGroup/AnswerJoinRequest",
                    "postForm",
                    {notificationId, accept},
                    "操作成功",
                    true
                )
                return resp.success
            },
            answerInvitation:async(groupId:number,accept:boolean)=>{
                const resp = await this.httpClient.request(
                    "/api/UserGroup/AnswerInvitation",
                    "get",
                    {groupId,accept},
                    "操作成功",
                    true
                )
                return resp.success
            },
            removeUserFromGroup:async(userId:number,groupId:number)=>{
                const resp = await this.httpClient.request(
                    "/api/UserGroup/RemoveUserFromGroup",
                    "get",
                    {userId,groupId},
                    "操作成功",
                    true
                )
                return resp.success
            },
            transferOwner:async(groupId:number, newOwnerId:number, verifyPwd?:string)=>{
                const resp = await this.httpClient.request(
                    "/api/UserGroup/TransferOwner",
                    "get",
                    {groupId, newOwnerId, verifyPwd},
                    "已转让组长",
                    true
                )
                return resp.success
            },
            leave:async(groupId:number)=>{
                const resp = await this.httpClient.request(
                    "/api/UserGroup/Leave",
                    "get",
                    {groupId},
                    "操作成功",
                    true
                )
                return resp.success
            },
            dissolve:async(id:number, verifyPwd?:string)=>{
                const resp = await this.httpClient.request(
                    "/api/UserGroup/Dissolve",
                    "get",
                    {id, verifyPwd},
                    "操作成功",
                    true
                )
                return resp.success
            },
        },
        authGrant:{
            getList:async(on:AuthGrantOn, onId:number)=>{
                const resp = await this.httpClient.request(
                    "/api/AuthGrant/GetList",
                    "get",
                    {on,onId}
                )
                if(resp.success){
                    return resp.data as AuthGrantViewModel;
                }
            },
            setOrder:async(on:AuthGrantOn, onId:number, ids:number[])=>{
                const resp = await this.httpClient.request(
                    "/api/AuthGrant/SetOrder",
                    "postRaw",
                    {on,onId,ids},
                    "设置顺序成功",
                    true
                )
                return resp.success;
            },
            add:async(authGrant:AuthGrant, verifyPwd?:string)=>{
                const resp = await this.httpClient.request(
                    "/api/AuthGrant/Add?verifyPwd="+encodeURIComponent(verifyPwd??""),
                    "postRaw",
                    authGrant,
                    "新增成功",
                    true
                )
                return resp.success;
            },
            remove:async(id:number, verifyPwd?:string)=>{
                const resp = await this.httpClient.request(
                    "/api/AuthGrant/Remove",
                    "get",
                    {id, verifyPwd},
                    "删除成功",
                    true
                )
                return resp.success;
            }
        }
    }
    wiki = {
        wikiItem:{
            edit: async(urlPathName:string)=>{
                const res = await this.httpClient.request(
                    "/api/WikiItem/Edit",
                    "get",
                    {urlPathName}
                )
                if(res.success){
                    return res.data as WikiItem
                }
            },
            editExe: async(data:WikiItem)=>{
                const res = await this.httpClient.request(
                    "/api/WikiItem/EditExe",
                    "postRaw",
                    data,
                    "保存成功",
                    true
                )
                return res.success
            },
            transfer: async(wikiId:number, uid:number, verifyPwd?:string)=>{
                const res = await this.httpClient.request(
                    "/api/WikiItem/Transfer",
                    "postForm",
                    {wikiId, uid, verifyPwd},
                    "转让成功",
                    true
                )
                return res.success
            },
            loadSimple: async(id:number)=>{
                const res = await this.httpClient.request(
                    "/api/WikiItem/LoadSimple",
                    "get",
                    {id:id});
                if(res.success){
                    return res.data as Array<WikiParaDisplay>
                }
            },
            loadFull: async(id:number)=>{
                const res = await this.httpClient.request(
                    "/api/WikiItem/LoadFull",
                    "get",
                    {id:id});
                if(res.success){
                    return res.data as Array<WikiParaDisplay>
                }
            },
            insertPara:async(req:{id:number,afterOrder:number,copySrc?:number,type:WikiParaType}) => {
                const res = await this.httpClient.request(
                    "/api/WikiItem/InsertPara",
                    "postForm",
                    req,
                    "成功插入新段落",
                    true)
                if(res.success){
                    return res.data as Array<WikiParaDisplay>
                }
            },
            insertParaAndGetId:async(req:{id:number,afterOrder:number,type:WikiParaType}) => {
                const res = await this.httpClient.request(
                    "/api/WikiItem/InsertParaAndGetId",
                    "postForm",
                    req,
                    "成功插入新段落",
                    true)
                if(res.success){
                    return res.data as {newlyCreatedParaId:number}
                }
            },
            setParaOrders:async(req:{id:number,orderedParaIds:number[]})=>{
                const res = await this.httpClient.request(
                    "/api/WikiItem/SetParaOrders",
                    "postRaw",
                    req,
                    "成功修改顺序",
                    true)
                if(res.success){
                    return res.data as Array<WikiParaDisplay>
                }
            },
            removePara:async(req:{id:number,paraId:number})=>{
                const res = await this.httpClient.request(
                    "/api/WikiItem/RemovePara",
                    "postForm",
                    req,
                    "成功删除",
                    true)
                if(res.success){
                    return res.data as Array<WikiParaDisplay>
                }
            },
            index:async(req:IndexQuery)=>{
                const res = await this.httpClient.request(
                    "/api/WikiItem/Index",
                    "postRaw",
                    req,
                )
                if(res.success){
                    return res.data as IndexResult;
                }
            },
            createInDir:async(title:string,urlPathName:string,dirId:number)=>{
                const res = await this.httpClient.request(
                    "/api/WikiItem/CreateInDir",
                    "postForm",
                    {title,urlPathName,dirId},
                    "创建成功",
                    true)
                return res.success;
            },
            create:async(title:string,urlPathName:string)=>{
                const res = await this.httpClient.request(
                    "/api/WikiItem/Create",
                    "postForm",
                    {title,urlPathName},
                    "创建成功",
                    true)
                return res.success;
            },
            createWithIdPath:async(title:string)=>{
                const res = await this.httpClient.request(
                    "/api/WikiItem/CreateWithIdPath",
                    "postForm",
                    {title},
                    "创建成功",
                    true)
                if(res.success){
                    return res.data as number;
                }
            },
            createInDirWithIdPath:async(title:string,dirId:number)=>{
                const res = await this.httpClient.request(
                    "/api/WikiItem/CreateInDirWithIdPath",
                    "postForm",
                    {title,dirId},
                    "创建成功",
                    true)
                if(res.success){
                    return res.data as number;
                }
            },
            removeFromDir:async(wikiId:number,dirId:number)=>{
                const res = await this.httpClient.request(
                    "/api/WikiItem/RemoveFromDir",
                    "postForm",
                    {wikiId,dirId},
                    "移出成功",
                    true)
                return res.success
            },
            delete:async(id:number, verifyPwd?:string)=>{
                const res = await this.httpClient.request(
                    "/api/WikiItem/Delete",
                    "postForm",
                    {id, verifyPwd},
                    "删除成功",
                    true)
                return res.success
            },
            setDenyTouristView:async(wikiId:number,deny:boolean)=>{
                const resp = await this.httpClient.request(
                    "/api/WikiItem/SetDenyTouristView","postForm",
                    {id:wikiId, deny:deny}, deny?"已禁止游客观看":"已允许游客观看", true
                )
                return resp.success;
            },
            setSealed:async(wikiId:number,sealed:boolean)=>{
                const resp = await this.httpClient.request(
                    "/api/WikiItem/SetSealed","postForm",
                    {id:wikiId, sealed:sealed}, "设置成功", true
                )
                return resp.success;
            },
            getInfoById:async(wikiId:number)=>{
                const res = await this.httpClient.request(
                    "/api/WikiItem/GetInfoById",
                    "get",
                    {id:wikiId}
                )
                if(res.success){
                    return res.data as WikiItem
                }
            },
            viewDirLocations:async(urlPathName:string)=>{
                const resp = await this.httpClient.request(
                    "/api/WikiItem/ViewDirLocations",
                    "get",
                    {urlPathName}
                )
                if(resp.success)
                    return resp.data as WikiInDirLocationView
            }
        },
        wikiPara:{
            setFileParaFileId:async(paraId:number,fileId:number)=>{
                const resp = await this.httpClient.request(
                    "/api/WikiPara/SetFileParaFileId",
                    "get",
                    {paraId,fileId},
                    "成功为段落设置文件",
                    true
                )
                return resp.success
            },
            setInfo:async(paraId:number,nameOverride:string|null)=>{
                const resp = await this.httpClient.request(
                    "/api/WikiPara/SetInfo",
                    "postForm",
                    {paraId, nameOverride},
                    "成功设置段落名称",
                    true
                )
                return resp.success
            },
            viewParaRawContent:async(paraId:number)=>{
                const resp = await this.httpClient.request(
                    "/api/WikiPara/ViewParaRawContent",
                    "get",
                    {paraId}
                )
                if(resp.success){
                    return resp.data as WikiParaRawContentRes
                }
            },
            convertXlsxToAuTable:async(paraId:number)=>{
                const resp = await this.httpClient.request(
                    "/api/WikiPara/ConvertXlsxToAuTable",
                    "postForm",
                    {paraId},
                    "转换成功",
                    true
                )
                return resp.success;
            }
        },
        wikiTitleContain:{
            getAll:async(req:WikiTitleContainGetAllRequest)=>{
                const res = await this.httpClient.request(
                    "/api/WikiTitleContain/GetAll",
                    "postRaw",
                    req)
                if(res.success){
                    return res.data as WikiTitleContainListModel
                }
            },
            setAll:async(req:WikiTitleContainSetAllRequest)=>{
                const res = await this.httpClient.request(
                    "/api/WikiTitleContain/SetAll",
                    "postRaw",
                    req,
                    "已成功设置链接",
                    true)
                return res.success
            },
            autoFill:async(objId:number, containType:WikiTitleContainType, content:string)=>{
                const res = await this.httpClient.request(
                    "/api/WikiTitleContain/AutoFill",
                    "postForm",
                    {objId, containType, content},
                    undefined,
                    true)
                if(res.success){
                    return res.data as WikiTitleContainAutoFillResult
                }
            }
        },
        wikiSelected: {
            getList: async()=>{
                const res = await this.httpClient.request(
                    "/api/WikiSelected/GetList",
                    "get"
                )
                if(res.success)
                    return res.data as WikiSelectedDto[]
            },
            insert: async(ws:WikiSelectedDto)=>{
                const res = await this.httpClient.request(
                    "/api/WikiSelected/Insert",
                    "postForm",
                    ws,
                    "新建成功",
                    true
                )
                return res.success
            },
            edit: async(ws:WikiSelectedDto)=>{
                const res = await this.httpClient.request(
                    "/api/WikiSelected/Edit",
                    "postForm",
                    ws,
                    "编辑成功",
                    true
                )
                return res.success
            },
            remove: async(id:number)=>{
                const res = await this.httpClient.request(
                    "/api/WikiSelected/Remove",
                    "postForm",
                    {id},
                    "移除成功",
                    true
                )
                return res.success
            },
        }
    }
    wikiParsing={
        wikiTemplate:{
            getList:async()=>{
                const res = await this.httpClient.request(
                    "/api/WikiTemplate/GetList",
                    "get"
                )
                if(res.success){
                    return res.data as WikiTemplateListItem[]
                }
            },
            add:async(name:string)=>{
                const res = await this.httpClient.request(
                    "/api/WikiTemplate/Add",
                    "postForm",
                    {name},
                    "成功添加")
                return res.success
            },
            edit:async(id:number)=>{
                const res = await this.httpClient.request(
                    "/api/WikiTemplate/Edit",
                    "get",
                    {id}
                )
                if(res.success){
                    return res.data as WikiTemplate
                }
            },
            editExe:async(data:WikiTemplate)=>{
                const res = await this.httpClient.request(
                    "/api/WikiTemplate/EditExe",
                    "postRaw",
                    data,
                    "保存成功"
                )
                return res.success
            },
            remove:async(id:number)=>{
                const res = await this.httpClient.request(
                    "/api/WikiTemplate/Remove",
                    "get",
                    {id},
                    "删除成功"
                )
                return res.success
            },
            preview:async(data:WikiTemplate)=>{
                const res = await this.httpClient.request(
                    "/api/WikiTemplate/Preview",
                    "postRaw",
                    data
                );
                if(res.success){
                    return res.data as WikiTemplatePreviewResponse
                }
            }
        },
        wikiParsing:{
            getParsedWiki: async(pathName:string)=>{
                const res = await this.httpClient.request(
                    "/api/WikiParsing/GetParsedWiki",
                    "getStream",{pathName})
                if(res.success){
                    return res.data as WikiParsingResult
                }
            },
            getWikiDisplayInfo: async(pathName:string)=>{
                const res = await this.httpClient.request(
                    "/api/WikiParsing/GetWikiDisplayInfo",
                    "get",{pathName})
                if(res.success){
                    return res.data as WikiDisplayInfo
                }
            },
            getRulesCommons: async(ruleNames:string[])=>{
                const res = await this.httpClient.request(
                    "/api/WikiParsing/GetRulesCommons",
                    "postRaw",
                    ruleNames)
                if(res.success){
                    return res.data as WikiRulesCommonsResult
                }
            },
            getRecommend: async(pathName:string)=>{
                const res = await this.httpClient.request(
                    "/api/WikiParsing/GetRecommends",
                    "get",{pathName})
                if(res.success){
                    return res.data as WikiRecommendModel
                }
            }
        }
    }
    textSection = {
        textSection:{
            createForPara:async (req:{paraId:number}) => {
                const res = await this.httpClient.request(
                    "/api/TextSection/CreateForPara",
                    "postForm",
                    req,undefined,true)
                if(res.success){
                    return res.data as {CreatedId:number}
                }
            },
            edit:async(id:number)=>{
                const res = await this.httpClient.request(
                    "/api/TextSection/Edit",
                    "get"
                    ,{id:id})
                if(res.success){
                    return res.data as TextSection
                }
            },
            editExe:async(textSection:TextSection)=>{
                const res = await this.httpClient.request(
                    "/api/TextSection/EditExe",
                    "postRaw",
                    textSection,
                    "已保存修改",
                    true)
                return res.success;
            },
            getMeta:async(id:number)=>{
                const res = await this.httpClient.request(
                    "/api/TextSection/GetMeta",
                    "get",
                    {id});
                if(res.success){
                    return res.data as TextSectionMeta
                }
            },
            preview:async(textSecId:number,content:string)=>{
                const res = await this.httpClient.request(
                    "/api/TextSection/Preview",
                    "postForm",
                    {id:textSecId,content:content});
                if(res.success){
                    return res.data as TextSectionPreviewResponse;
                }
            }
        }
    }
    table = {
        freeTable:{
            load:async(id:number)=>{
                const resp = await this.httpClient.request(
                    "/api/FreeTable/Load",
                    "get",
                    {id}
                )
                if(resp.success){
                    return resp.data as FreeTable
                }
            },
            getMeta:async(id:number)=>{
                const res = await this.httpClient.request(
                    "/api/FreeTable/GetMeta",
                    "get",
                    {id});
                if(res.success){
                    return res.data as FreeTableMeta
                }
            },
            createForPara:async (paraId:number) => {
                const resp = await this.httpClient.request(
                    "/api/FreeTable/CreateForPara",
                    "get",
                    {'paraId':paraId},
                    undefined,true
                )
                if(resp.success){
                    return resp.data as {CreatedId:number}
                }
            },
            saveInfo:async(id:number,title:string)=>{
                const resp = await this.httpClient.request(
                    "/api/FreeTable/SaveInfo",
                    "postForm",
                    {id,title},
                    "修改成功",
                    true
                );
                return resp.success;
            },
            saveContent:async(id:number,data:string)=>{
                const resp = await this.httpClient.request(
                    "/api/FreeTable/SaveContent",
                    "postForm",
                    {id,data},
                    undefined,
                    true
                )
                return resp
            }
        }
    }
    files = {
        fileItem: {
            getInfo:async(id:number)=>{
                const resp = await this.httpClient.request(
                    "/api/FileItem/GetInfo",
                    "get",
                    {id}
                );
                if(resp.success){
                    return resp.data as FileItem
                }
            },
            getDetail:async(id:number)=>{
                const resp = await this.httpClient.request(
                    "/api/FileItem/GetDetail",
                    "get",
                    {id}
                );
                if(resp.success){
                    return resp.data as FileItemDetail
                }
            },
            save:async(file: StagingFile, dist:string)=>{
                const req:FileUploadRequest = {
                    ToSave:file.file,
                    DisplayName:file.displayName,
                    StorePath:dist,
                    StoreName:file.storeName||"",
                    Hash:file.md5||""
                } 
                const res = await this.httpClient.request(
                    "/api/FileItem/Save",
                    "postForm",
                    req,
                    `成功上传：${truncate(req.DisplayName,{length:8})}`,
                    true);
                if(res.success){
                    return res.data as {CreatedId:number};
                }
            },
            editInfo:async(id:number, name:string)=>{
                const res = await this.httpClient.request(
                    "/api/FileItem/EditInfo",
                    "postForm",
                    {id,name},
                    "修改成功",
                    true
                )
                return res.success
            },
            deleteFile:async(id:number)=>{
                const res = await this.httpClient.request(
                    "/api/FileItem/Delete",
                    "postForm",
                    {id},
                    "删除成功",
                    true
                )
                return res.success
            }
        },
        fileDir: {
            getPathById:async(id:number)=>{
                const res = await this.httpClient.request(
                    "/api/FileDir/GetPathById",
                    "get",
                    {id}
                );
                if(res.success){
                    return res.data as string[]
                }
            },
            shortcuts:async(targetDirId:number)=>{
                const res = await this.httpClient.request(
                    "/api/FileDir/Shortcuts",
                    "get",
                    {targetDirId}
                );
                if(res.success){
                    return res.data as FileDirShortcut[]
                }
            },
            index:async(q: IndexQuery,path?: string[])=>{
                const res = await this.httpClient.request(
                    "/api/FileDir/Index",
                    "postRaw",
                    {
                        Query:q,
                        Path:path || []
                    },
                )
                if(res.success){
                    return res.data as FileDirIndexResult;
                }
            },
            edit:async(id:number)=>{
                const res = await this.httpClient.request(
                    "/api/FileDir/Edit",
                    "get",
                    {
                        id:id
                    },
                )
                if(res.success){
                    return res.data as FileDir;
                }
            },
            editExe:async(req:FileDir)=>{
                const res = await this.httpClient.request(
                    "/api/FileDir/EditExe",
                    "postRaw",
                    req,
                    "编辑成功",
                    true
                )
                if(res.success){
                    return true;
                }
            },
            putInFile:async(dirId:number, fileItemId:number)=>{
                const reqData:PutInFileRequest={
                    DirId:dirId,
                    FileItemId:fileItemId
                }
                const res = await this.httpClient.request(
                    "/api/FileDir/PutInFile",
                    "postRaw",
                    reqData,
                    "成功将文件放入本文件夹",
                    true
                )
                if(res.success){
                    return true;
                }
            },
            putInThings:async(dirId:number, fileItemIds:number[], fileDirIds:number[], wikiItemIds:number[])=>{
                const reqNum = (fileItemIds.length||0) + (fileDirIds.length||0) + (wikiItemIds.length||0)
                if(!reqNum){return;}
                const reqData:PutInThingsRequest={
                    DirId:dirId,
                    FileItemIds:fileItemIds,
                    FileDirIds:fileDirIds,
                    WikiItemIds:wikiItemIds
                }
                const res = await this.httpClient.request(
                    "/api/FileDir/PutInThings",
                    "postRaw",
                    reqData,
                    undefined,
                    true
                )
                if(res.success){
                    const data = res.data as FileDirPutInResult;
                    const num = (data.FileDirSuccess?.length||0) + (data.FileItemSuccess?.length||0) + (data.WikiItemSuccess?.length||0)
                    if(num==reqNum){
                        this.httpClient.httpCallBack("ok",`操作成功`);
                    }
                    if(num<reqNum){
                        if(num>0){
                            this.httpClient.httpCallBack("ok",`${num}个操作成功`);
                        }
                        const failNum = reqNum - num;
                        if(failNum > 1)
                            this.httpClient.httpCallBack("warn",`${failNum}个操作失败`);
                        else if(failNum == 1)
                            this.httpClient.httpCallBack("err", data.FailMsg || "操作失败")
                    }
                    return data
                }
            },
            create:async(parentDir:number,name:string,urlPathName:string,asDir:number)=>{
                const reqData:FileDirCreateRequest = {
                    ParentDir:parentDir,
                    Name:name,
                    UrlPathName:urlPathName,
                    AsDir:asDir
                };
                const res = await this.httpClient.request(
                    "/api/FileDir/Create",
                    "postRaw",
                    reqData,
                    "创建成功",
                    true
                )
                if(res.success){
                    return true;
                }
            },
            delete:async(dirId:number)=>{
                const resp = await this.httpClient.request(
                    "/api/FileDir/Delete",
                    "get",
                    {dirId},
                    "成功删除",
                    true
                );
                if(resp.success){
                    return true;
                }
            }
        },
        material: {
            index: async(q:IndexQuery, onlyMine:boolean)=>{
                const resp = await this.httpClient.request(
                    `/api/Material/Index?onlyMine=${onlyMine}`,
                    "postRaw",
                    q);
                if(resp.success){
                    return resp.data as IndexResult
                }
            },
            add: async(name:string, desc:string|undefined, content:File)=>{
                const resp = await this.httpClient.request(
                    "/api/Material/Add",
                    "postForm",
                    {
                        name, desc,
                        content
                    },
                    "上传成功",
                    true
                )
                return resp.data as number
            },
            editContent: async(id:number, content:File)=>{
                const resp = await this.httpClient.request(
                    "/api/Material/EditContent",
                    "postForm",
                    {
                        id, content
                    },
                    "更改成功",
                    true
                )
                return resp.success
            },
            editInfo: async(id:number, name:string, desc:string|undefined)=>{
                const resp = await this.httpClient.request(
                    "/api/Material/EditInfo",
                    "postForm",
                    {
                        id,name,desc
                    },
                    "更改成功",
                    true
                )
                return resp.success
            },
            delete: async(id:number)=>{
                const resp = await this.httpClient.request(
                    "/api/Material/Delete",
                    "postForm",
                    {id},
                    "删除成功",
                    true
                )
                return resp.success
            }
        },
        customSticker: {
            index: async()=>{
                const resp = await this.httpClient.request(
                    "/api/CustomSticker/Index", "get"
                )
                if(resp.success)
                    return resp.data as CustomStickerItem[]
            },
            add: async(content:File)=>{
                const resp = await this.httpClient.request(
                    "/api/CustomSticker/Add",
                    "postForm",
                    { content },
                    "上传成功",
                    true
                )
                return resp.data as number
            },
            addFromMessage: async(messageId:number, isGroup:boolean)=>{
                const resp = await this.httpClient.request(
                    "/api/CustomSticker/AddFromMessage",
                    "postRaw",
                    { messageId, isGroup },
                    "已加入我的表情包",
                    true
                )
                return resp.data as number
            },
            delete: async(id:number)=>{
                const resp = await this.httpClient.request(
                    "/api/CustomSticker/Delete",
                    "postForm",
                    {id},
                    "删除成功",
                    true
                )
                return resp.success
            }
        }
    }
    diff = {
        diffContent: {
            history: async(type:DiffContentType, objId:number)=>{
                const resp = await this.httpClient.request(
                    "/api/DiffContent/History",
                    "postForm",
                    {
                        type, objId
                    }
                )
                if(resp.success){
                    return resp.data as DiffContentHistoryResult
                }
            },
            historyForWiki: async(wikiPathName:string)=>{
                const resp = await this.httpClient.request(
                    "/api/DiffContent/HistoryForWiki",
                    "postForm",
                    {
                        wikiPathName
                    }
                )
                if(resp.success){
                    return resp.data as DiffContentHistoryResult
                }
            },
            detail: async(diffId:number)=>{
                const resp = await this.httpClient.request(
                    "/api/DiffContent/Detail",
                    "postForm",
                    {
                        diffId
                    }
                )
                if(resp.success){
                    return resp.data as DiffContentDetailResult
                }
            },
            setHidden: async(diffId:number, hidden:boolean)=>{
                const resp = await this.httpClient.request(
                    "/api/DiffContent/SetHidden",
                    "postForm",
                    {
                        diffId, hidden
                    },
                    "操作成功",
                    true
                )
                return resp.success
            }
        }
    }
    messages = {
        comment:{
            create:async(cmt:Comment)=>{
                const resp = await this.httpClient.request(
                    "/api/Comment/Create",
                    "postRaw",
                    cmt,
                    "成功评论",
                    true
                )
                return resp.success
            },
            hide:async(id:number, verifyPwd?:string)=>{
                const resp = await this.httpClient.request(
                    "/api/Comment/Hide",
                    "postForm",
                    {id, verifyPwd},
                    "已删除评论",
                    true
                )
                return resp.success
            },
            setHidden:async(id:number, hidden:boolean)=>{
                const resp = await this.httpClient.request(
                    "/api/Comment/SetHidden",
                    "postRaw",
                    {Id: id, Hidden: hidden},
                    hidden ? "评论已隐藏" : "已取消隐藏",
                    true
                )
                return resp.success
            },
            reportComment:async(commentId:number, content:string)=>{
                const resp = await this.httpClient.request(
                    "/api/Comment/ReportComment",
                    "postRaw",
                    {CommentId: commentId, Content: content},
                    "举报已提交",
                    true
                )
                return resp.success
            },
            report:async(wikiId:number, content:string)=>{
                const resp = await this.httpClient.request(
                    "/api/Comment/Report",
                    "postRaw",
                    {WikiId: wikiId, Content: content},
                    "举报已提交",
                    true
                )
                return resp.success
            },
            view:async(type:CommentTargetType, objId:number)=>{
                const resp = await this.httpClient.request(
                    "/api/Comment/View",
                    "get",
                    {type, objId}
                )
                if(resp.success){
                    return resp.data as CommentViewResult[]
                }
            },
            uploadImage:async(file:File)=>{
                const form = new FormData()
                form.append("file", file, file.name)
                const resp = await this.httpClient.request(
                    "/api/Comment/UploadImage", "postForm", form, "图片已上传", true)
                if(resp.success)
                    return (resp.data as { path: string })?.path ?? ""
                return ""
            },
            downloadImage:async(path:string)=>{
                const resp = await this.httpClient.request(
                    "/api/Comment/Image", "download", {path})
                if(resp.success)
                    return resp.data as Blob
                return undefined
            }
        },
        notification:{
            get: async(skip: number)=>{
                const req: NotificationGetRequest = {
                    Skip: skip
                }
                const resp = await this.httpClient.request(
                    "/api/Notification/Get", "postRaw" ,req ,"" ,true
                )
                return resp.data as NotifViewResult
            },
            count: async()=>{
                const resp = await this.httpClient.request(
                    "/api/Notification/Count", "get"
                )
                return resp.data as number
            },
            markRead: async(id:number|'all')=>{
                if(id=='all')
                    id = -1;
                const resp = await this.httpClient.request(
                    "/api/Notification/MarkRead", "get", {id}
                )
                return resp.success
            }
        },
        chat:{
            conversations: async()=>{
                const resp = await this.httpClient.request(
                    "/api/Chat/Conversations", "get"
                )
                if(resp.success)
                    return resp.data as ChatConversation[]
            },
            messages: async(userId:number, beforeId = 0, afterId = 0)=>{
                const resp = await this.httpClient.request(
                    "/api/Chat/Messages", "get", {userId, beforeId, afterId}
                )
                if(resp.success)
                    return resp.data as ChatHistory
            },
            send: async(receiverId:number, content:string, quoteType = 0, quoteTargetId = 0)=>{
                const resp = await this.httpClient.request(
                    "/api/Chat/Send", "postRaw", {receiverId, content, quoteType, quoteTargetId}
                )
                if(resp.success)
                    return resp.data as ChatMessage
            },
            sendAttachment: async(
                receiverId:number,
                file:File,
                content:string,
                quoteType = 0,
                quoteTargetId = 0
            )=>{
                const form = new FormData()
                form.append("receiverId", String(receiverId))
                form.append("content", content)
                form.append("quoteType", String(quoteType))
                form.append("quoteTargetId", String(quoteTargetId))
                form.append("file", file, file.name)
                const resp = await this.httpClient.request(
                    "/api/Chat/SendAttachment",
                    "postMultipart",
                    form,
                    undefined,
                    true
                )
                if(resp.success)
                    return resp.data as ChatMessage
            },
            downloadAttachment: async(messageId:number)=>{
                const resp = await this.httpClient.request(
                    "/api/Chat/Attachment", "download", {messageId}
                )
                if(resp.success)
                    return resp.data as Blob
            },
            markRead: async(userId:number)=>{
                const resp = await this.httpClient.request(
                    "/api/Chat/MarkRead", "postForm", {userId}
                )
                return resp.success
            },
            unreadCount: async()=>{
                const resp = await this.httpClient.request(
                    "/api/Chat/UnreadCount", "get"
                )
                if(resp.success)
                    return resp.data as number
            },
            userOnline: async(userId:number)=>{
                const resp = await this.httpClient.request(
                    "/api/Chat/UserOnline", "get", {userId}
                )
                if(resp.success)
                    return resp.data as { UserId: number, Online: boolean }
            },
            typing: async(receiverId:number)=>{
                const resp = await this.httpClient.request(
                    "/api/Chat/Typing", "postRaw", {receiverId}
                )
                return resp.success
            },
            typingState: async(userId:number)=>{
                const resp = await this.httpClient.request(
                    "/api/Chat/TypingState", "get", {userId}
                )
                if(resp.success)
                    return resp.data as { UserId: number, Typing: boolean }
            },
            setPinned: async(userId:number, pinned:boolean)=>{
                const resp = await this.httpClient.request(
                    "/api/Chat/SetPinned", "postForm", {userId, pinned}
                )
                return resp.success
            },
            setMuted: async(userId:number, muted:boolean)=>{
                const resp = await this.httpClient.request(
                    "/api/Chat/SetMuted", "postForm", {userId, muted}
                )
                return resp.success
            },
            search: async(userId:number, opt:{keyword?:string,date?:string,type?:string,senderId?:number})=>{
                const resp = await this.httpClient.request(
                    "/api/Chat/Search", "get",
                    {userId, keyword:opt.keyword, date:opt.date, type:opt.type, senderId:opt.senderId ?? 0}
                )
                if(resp.success)
                    return resp.data as ChatMessage[]
            }
        },
        groupChat:{
            groups: async()=>{
                const resp = await this.httpClient.request(
                    "/api/GroupChat/Groups", "get"
                )
                if(resp.success)
                    return resp.data as GroupChatGroupItem[]
            },
            messages: async(groupId:number, beforeId = 0, afterId = 0)=>{
                const resp = await this.httpClient.request(
                    "/api/GroupChat/Messages", "get", {groupId, beforeId, afterId}
                )
                if(resp.success)
                    return resp.data as GroupChatHistory
            },
            markRead: async(groupId:number)=>{
                const resp = await this.httpClient.request(
                    "/api/GroupChat/MarkRead", "postForm", {groupId}
                )
                if(resp.success)
                    return true
            },
            unreadCount: async()=>{
                const resp = await this.httpClient.request(
                    "/api/GroupChat/UnreadCount", "get"
                )
                if(resp.success)
                    return resp.data as number
            },
            setPinned: async(groupId:number, pinned:boolean)=>{
                const resp = await this.httpClient.request(
                    "/api/GroupChat/SetPinned", "postForm", {groupId, pinned}
                )
                return resp.success
            },
            setMuted: async(groupId:number, muted:boolean)=>{
                const resp = await this.httpClient.request(
                    "/api/GroupChat/SetMuted", "postForm", {groupId, muted}
                )
                return resp.success
            },
            search: async(groupId:number, opt:{keyword?:string,date?:string,type?:string,senderId?:number})=>{
                const resp = await this.httpClient.request(
                    "/api/GroupChat/Search", "get",
                    {groupId, keyword:opt.keyword, date:opt.date, type:opt.type, senderId:opt.senderId ?? 0}
                )
                if(resp.success)
                    return resp.data as GroupChatMessage[]
            },
            send: async(groupId:number, content:string, quoteType = 0, quoteTargetId = 0)=>{
                const resp = await this.httpClient.request(
                    "/api/GroupChat/Send", "postRaw",
                    {groupId, content, quoteType, quoteTargetId}
                )
                if(resp.success)
                    return resp.data as GroupChatMessage
            },
            sendAttachment: async(
                groupId:number,
                file:File,
                content:string,
                quoteType = 0,
                quoteTargetId = 0
            )=>{
                const form = new FormData()
                form.append("groupId", String(groupId))
                form.append("content", content)
                form.append("quoteType", String(quoteType))
                form.append("quoteTargetId", String(quoteTargetId))
                form.append("file", file, file.name)
                const resp = await this.httpClient.request(
                    "/api/GroupChat/SendAttachment", "postForm", form
                )
                if(resp.success)
                    return resp.data as GroupChatMessage
            },
            downloadAttachment: async(messageId:number)=>{
                const resp = await this.httpClient.request(
                    "/api/GroupChat/Attachment", "download", {messageId}
                )
                if(resp.success)
                    return resp.data as Blob
            },
            reaction: async(messageId:number, emojiKey:string)=>{
                const resp = await this.httpClient.request(
                    "/api/GroupChat/Reaction", "postRaw", {messageId, emojiKey}
                )
                if(resp.success)
                    return resp.data as GroupChatReaction[]
            },
            reactors: async(messageId:number, emojiKey:string)=>{
                const resp = await this.httpClient.request(
                    "/api/GroupChat/Reactors", "get", {messageId, emojiKey}
                )
                if(resp.success)
                    return resp.data as GroupChatReactor[]
            },
            presence: async(groupId:number)=>{
                const resp = await this.httpClient.request(
                    "/api/GroupChat/Presence", "postRaw", {groupId}
                )
                return resp.success
            },
            onlineMembers: async(groupId:number)=>{
                const resp = await this.httpClient.request(
                    "/api/GroupChat/OnlineMembers", "get", {groupId}
                )
                if(resp.success)
                    return resp.data as GroupChatOnlineResult
            }
        },
        chatForward:{
            forward: async(sourceKind:number, sourceMessageId:number, targetKind:number, targetId:number)=>{
                const resp = await this.httpClient.request(
                    "/api/ChatForward/Forward", "postForm",
                    {sourceKind, sourceMessageId, targetKind, targetId}
                )
                if(resp.success)
                    return resp.data as ChatForwardResult
            }
        },
        chatModeration:{
            status: async()=>{
                const resp = await this.httpClient.request(
                    "/api/ChatModeration/Status", "get"
                )
                if(resp.success)
                    return resp.data as ChatModerationStatus
            },
            report: async(messageKind:number, messageId:number, reason:string)=>{
                const resp = await this.httpClient.request(
                    "/api/ChatModeration/Report", "postRaw",
                    {MessageKind: messageKind, MessageId: messageId, Reason: reason}
                )
                return resp.success
            },
            reports: async(status?:number)=>{
                const query:any = {skip:0, take:100}
                if(status !== undefined)
                    query.status = status
                const resp = await this.httpClient.request(
                    "/api/ChatModeration/Reports", "get", query
                )
                if(resp.success)
                    return resp.data as ChatReportListResult
            },
            handle: async(reportId:number, valid:boolean)=>{
                const resp = await this.httpClient.request(
                    "/api/ChatModeration/Handle", "postForm",
                    {reportId, valid}
                )
                if(resp.success)
                    return resp.data as {Success:boolean, Message:string}
            },
            directMute: async(target:string, minutes:number, reason:string)=>{
                const resp = await this.httpClient.request(
                    "/api/ChatModeration/DirectMute", "postForm",
                    {target, minutes, reason}
                )
                if(resp.success)
                    return resp.data as ChatDirectMuteResult
            },
            unmute: async(target:string)=>{
                const resp = await this.httpClient.request(
                    "/api/ChatModeration/Unmute", "postForm",
                    {target}
                )
                if(resp.success)
                    return resp.data as ChatDirectMuteResult
            }
        },
        opRecord:{
            get: async(skip:number, user?:number)=>{
                const req: OpRecordGetRequest = {
                    Skip:skip, User:user || -1
                }
                const resp = await this.httpClient.request(
                    "/api/OpRecord/Get", "postRaw", req, undefined, skip>0
                )
                if(resp.success)
                    return resp.data as OpRecordViewResult
            },
            requestView: async(userId:number)=>{
                const resp = await this.httpClient.request(
                    "/api/OpRecord/RequestView", "postForm", {userId}, undefined, true
                )
                return resp.success
            },
            answerViewRequest: async(notificationId:number, accept:boolean)=>{
                const resp = await this.httpClient.request(
                    "/api/OpRecord/AnswerViewRequest", "postForm", {notificationId, accept}, undefined, true
                )
                return resp.success
            },
            getRecordsOfWiki: async(wikiId:number)=>{
                const resp = await this.httpClient.request(
                    "/api/OpRecord/GetRecordsOfWiki", "get", {wikiId}, undefined, true
                )
                if(resp.success)
                    return resp.data as Array<OpRecordViewModel>
            },
        }
    }
    etc = {
        siteStatistics:{
            visit: async()=>{
                const resp = await this.httpClient.request("/api/SiteStatistics/Visit", "get")
                return resp.data as SiteVisitCount | undefined
            },
            today: async()=>{
                const resp = await this.httpClient.request("/api/SiteStatistics/Today", "get")
                return resp.data as SiteVisitCount | undefined
            },
            get: async()=>{
                const res = await this.httpClient.request(
                    "/api/SiteStatistics/Get",
                    "get",
                    {})
                if(res.success){
                    return res.data as SiteStatistics;
                }
            },
        },
        siteAnnouncement:{
            get: async()=>{
                const resp = await this.httpClient.request("/api/SiteAnnouncement/Get", "get")
                if(resp.success){
                    return resp.data as SiteAnnouncementData | null
                }
            },
            saved: async()=>{
                const resp = await this.httpClient.request("/api/SiteAnnouncement/Saved", "get")
                if(resp.success){
                    return resp.data as SiteAnnouncementData | null
                }
            },
            set: async(startDate:string, endDate:string, content:string, link:string)=>{
                const resp = await this.httpClient.request(
                    "/api/SiteAnnouncement/Set",
                    "postForm",
                    {startDate, endDate, content, link},
                    "通知已保存",
                    true
                )
                return resp.success
            },
            clear: async()=>{
                const resp = await this.httpClient.request(
                    "/api/SiteAnnouncement/Clear",
                    "postForm",
                    {},
                    "已清除当前通知",
                    true
                )
                return resp.success
            },
        },
        inviteCode:{
            list: async()=>{
                const resp = await this.httpClient.request("/api/InviteCode/List", "get")
                if(resp.success){
                    return resp.data as InviteCodeItem[]
                }
            },
            create: async(code:string, expireDate:string)=>{
                const resp = await this.httpClient.request(
                    "/api/InviteCode/Create",
                    "postForm",
                    {code, expireDate},
                    "邀请码已添加",
                    true
                )
                return resp.success
            },
            remove: async(id:number)=>{
                const resp = await this.httpClient.request(
                    "/api/InviteCode/Delete",
                    "postForm",
                    {id},
                    "邀请码已删除",
                    true
                )
                return resp.success
            },
            update: async(id:number, code:string, expireDate:string)=>{
                const resp = await this.httpClient.request(
                    "/api/InviteCode/Update",
                    "postForm",
                    {id, code, expireDate},
                    "邀请码已更改",
                    true
                )
                return resp.success
            },
        },
        issue:{
            list: async()=>{
                const resp = await this.httpClient.request("/api/Issue/List", "get")
                if(resp.success){
                    return resp.data as IssueItem[]
                }
            },
            handleReport: async(reportId:number)=>{
                const resp = await this.httpClient.request(
                    "/api/Issue/HandleReport", "postRaw",
                    {ReportId:reportId}, "已处理该举报", true
                )
                return resp.success
            },
            handleViolation: async(recordId:number, accept:boolean)=>{
                const resp = await this.httpClient.request(
                    "/api/Issue/HandleViolation", "postRaw",
                    {RecordId:recordId, Accept:accept}, accept ? "已消除违规" : "已退回重新更改", true
                )
                return resp.success
            },
        },
        wikiViolation:{
            get: async(wikiId:number)=>{
                const resp = await this.httpClient.request("/api/WikiViolation/Get", "get", {wikiId})
                if(resp.success){
                    return resp.data as WikiViolationView | null
                }
            },
            set: async(wikiId:number, clause:string, description:string, hours:number)=>{
                const resp = await this.httpClient.request(
                    "/api/WikiViolation/Set",
                    "postRaw",
                    {WikiId:wikiId, Clause:clause, Description:description, Hours:hours},
                    "违规提醒已发送",
                    true
                )
                return resp.success
            },
            answer: async(notificationId:number, accept:boolean)=>{
                const resp = await this.httpClient.request(
                    "/api/WikiViolation/Answer",
                    "postRaw",
                    {NotificationId:notificationId, Accept:accept},
                    accept ? "已消除违规" : "已退回重新更改",
                    true
                )
                return resp.success
            },
        },
        security:{
            listLoginRestrictions: async()=>{
                const resp = await this.httpClient.request("/api/Security/ListLoginRestrictions", "get")
                if(resp.success){
                    return resp.data as LoginRestrictionItem[]
                }
            },
            restrictLogin: async(target:string, verifyPwd:string)=>{
                const resp = await this.httpClient.request(
                    "/api/Security/RestrictLogin",
                    "postForm",
                    {target, verifyPwd},
                    "已限制该用户登录",
                    true
                )
                if(resp.success){
                    return resp.data as {Id:number,Name:string}
                }
            },
            unrestrictLogin: async(target:string, verifyPwd:string)=>{
                const resp = await this.httpClient.request(
                    "/api/Security/UnrestrictLogin",
                    "postForm",
                    {target, verifyPwd},
                    "已取消限制登录",
                    true
                )
                if(resp.success){
                    return resp.data as {Id:number,Name:string}
                }
            },
            logoutAll: async(verifyPwd:string)=>{
                const resp = await this.httpClient.request(
                    "/api/Security/LogoutAll",
                    "postForm",
                    {verifyPwd},
                    "所有用户已退出登录",
                    true
                )
                return resp.success
            },
            forceLogout: async(target:string|undefined, verifyPwd:string)=>{
                const resp = await this.httpClient.request(
                    "/api/Security/ForceLogout",
                    "postForm",
                    {target: target ?? "", verifyPwd},
                    "已退出该账号全部设备",
                    true
                )
                if(resp.success){
                    return resp.data as {Id:number,Name:string}
                }
            }
        },
        adminQuery:{
            user: async(id:number)=>{
                const resp = await this.httpClient.request("/api/AdminQuery/QueryUser", "get", {id})
                if(resp.success){
                    return resp.data as AdminUserDetail
                }
            },
            group: async(id:number)=>{
                const resp = await this.httpClient.request("/api/AdminQuery/QueryGroup", "get", {id})
                if(resp.success){
                    return resp.data as AdminGroupDetail
                }
            },
            wiki: async(id:number)=>{
                const resp = await this.httpClient.request("/api/AdminQuery/QueryWiki", "get", {id})
                if(resp.success){
                    return resp.data as AdminWikiDetail
                }
            },
            material: async(id:number)=>{
                const resp = await this.httpClient.request("/api/AdminQuery/QueryMaterial", "get", {id})
                if(resp.success){
                    return resp.data as AdminMaterialDetail
                }
            },
            file: async(id:number)=>{
                const resp = await this.httpClient.request("/api/AdminQuery/QueryFile", "get", {id})
                if(resp.success){
                    return resp.data as AdminFileDetail
                }
            },
            byLink: async(link:string)=>{
                const resp = await this.httpClient.request("/api/AdminQuery/ResolveLink", "get", {link})
                if(resp.success){
                    const d = resp.data as any
                    return { Kind: d.Kind ?? d.kind, Id: d.Id ?? d.id } as AdminQueryLinkTarget
                }
            },
            searchByName: async(keyword:string)=>{
                const resp = await this.httpClient.request("/api/AdminQuery/SearchByName", "get", {keyword})
                if(resp.success){
                    return resp.data as AdminQuerySearchItem[]
                }
            },
            resetUserPwd: async(id:number, pwd:string, verifyPwd:string)=>{
                const resp = await this.httpClient.request("/api/AdminQuery/ResetUserPwd", "postForm", {id, pwd, verifyPwd}, "密码已重置", true)
                return resp.success
            },
            renameUser: async(id:number, name:string, verifyPwd:string)=>{
                const resp = await this.httpClient.request("/api/AdminQuery/RenameUser", "postForm", {id, name, verifyPwd}, "用户名已修改", true)
                return resp.success
            },
            setUserType: async(id:number, type:number, verifyPwd:string)=>{
                const resp = await this.httpClient.request("/api/AdminQuery/SetUserType", "postForm", {id, type, verifyPwd}, "用户等级已修改", true)
                return resp.success
            },
            setWikiSealed: async(id:number, sealedFlag:boolean, verifyPwd:string)=>{
                const resp = await this.httpClient.request("/api/AdminQuery/SetWikiSealed", "postForm", {id, sealedFlag, verifyPwd}, sealedFlag ? "词条已隐藏" : "词条已解除隐藏", true)
                return resp.success
            },
            renameWiki: async(id:number, title:string, verifyPwd:string)=>{
                const resp = await this.httpClient.request("/api/AdminQuery/RenameWiki", "postForm", {id, title, verifyPwd}, "词条名称已修改", true)
                return resp.success
            },
            setWikiUrlPath: async(id:number, urlPathName:string, verifyPwd:string)=>{
                const resp = await this.httpClient.request("/api/AdminQuery/SetWikiUrlPath", "postForm", {id, urlPathName, verifyPwd}, "词条链接已修改", true)
                return resp.success
            },
            setMaterialHidden: async(id:number, hidden:boolean, verifyPwd:string)=>{
                const resp = await this.httpClient.request("/api/AdminQuery/SetMaterialHidden", "postForm", {id, hidden, verifyPwd}, hidden ? "素材已隐藏" : "素材已取消隐藏", true)
                return resp.success
            },
            deleteMaterial: async(id:number, verifyPwd:string)=>{
                const resp = await this.httpClient.request("/api/AdminQuery/DeleteMaterial", "postForm", {id, verifyPwd}, "素材已删除", true)
                return resp.success
            },
            setFileHidden: async(id:number, hidden:boolean, verifyPwd:string)=>{
                const resp = await this.httpClient.request("/api/AdminQuery/SetFileHidden", "postForm", {id, hidden, verifyPwd}, hidden ? "文件已隐藏" : "文件已取消隐藏", true)
                return resp.success
            },
            deleteFile: async(id:number, verifyPwd:string)=>{
                const resp = await this.httpClient.request("/api/AdminQuery/DeleteFile", "postForm", {id, verifyPwd}, "文件已删除", true)
                return resp.success
            },
            privateChatLog: async(user1:string, user2:string, date:string, skip:number)=>{
                const resp = await this.httpClient.request(
                    "/api/AdminQuery/PrivateChatLog",
                    "get",
                    {user1, user2, date, skip})
                if(resp.success){
                    return resp.data as AdminChatLogResult
                }
            },
            groupChatLog: async(group:string, date:string, skip:number)=>{
                const resp = await this.httpClient.request(
                    "/api/AdminQuery/GroupChatLog",
                    "get",
                    {group, date, skip})
                if(resp.success){
                    return resp.data as AdminChatLogResult
                }
            },
            dailyLog: async(date:string)=>{
                const resp = await this.httpClient.request("/api/AdminQuery/DailyLog", "get", {date})
                if(resp.success){
                    return resp.data as DailyLogItem[]
                }
            },
            humanVerificationFailures: async()=>{
                const resp = await this.httpClient.request("/api/AdminQuery/HumanVerificationFailures", "get")
                if(resp.success){
                    return resp.data as HumanVerificationFailureItem[]
                }
            },
            humanVerificationSetting: async()=>{
                const resp = await this.httpClient.request("/api/AdminQuery/HumanVerificationSetting", "get")
                if(resp.success){
                    return resp.data as HumanVerificationSettingData
                }
            },
            saveHumanVerificationSetting: async(data: HumanVerificationSettingData, verifyPwd:string)=>{
                const resp = await this.httpClient.request(
                    `/api/AdminQuery/SaveHumanVerificationSetting?verifyPwd=${encodeURIComponent(verifyPwd)}`,
                    "postRaw",
                    data,
                    "人机验证设置已保存",
                    true
                )
                return resp.success
            },
            useHumanVerificationDefault: async(verifyPwd:string)=>{
                const resp = await this.httpClient.request(
                    `/api/AdminQuery/UseHumanVerificationDefault?verifyPwd=${encodeURIComponent(verifyPwd)}`,
                    "postRaw",
                    {},
                    "已使用默认预设",
                    true
                )
                return resp.success
            },
            saveHumanVerificationPreset: async(preset: HumanVerificationPreset, verifyPwd:string)=>{
                const resp = await this.httpClient.request(
                    `/api/AdminQuery/SaveHumanVerificationPreset?verifyPwd=${encodeURIComponent(verifyPwd)}`,
                    "postRaw",
                    preset,
                    "预设已保存",
                    true
                )
                return resp.success
            },
            useHumanVerificationPreset: async(name:string, verifyPwd:string)=>{
                const resp = await this.httpClient.request(
                    `/api/AdminQuery/UseHumanVerificationPreset?name=${encodeURIComponent(name)}&verifyPwd=${encodeURIComponent(verifyPwd)}`,
                    "postRaw",
                    {},
                    "已使用预设",
                    true
                )
                return resp.success
            },
            saveHumanVerificationOverride: async(ov: HumanVerificationOverride, verifyPwd:string)=>{
                const resp = await this.httpClient.request(
                    `/api/AdminQuery/SaveHumanVerificationOverride?verifyPwd=${encodeURIComponent(verifyPwd)}`,
                    "postRaw",
                    ov,
                    "单独配置已保存",
                    true
                )
                return resp.success
            },
            setHumanVerificationEnabled: async(enabled:boolean, verifyPwd:string)=>{
                const resp = await this.httpClient.request(
                    "/api/AdminQuery/SetHumanVerificationEnabled",
                    "postForm",
                    {enabled, verifyPwd},
                    enabled ? "人机验证已启用" : "人机验证已禁用",
                    true
                )
                return resp.success
            },
            emailSettings: async()=>{
                const resp = await this.httpClient.request("/api/AdminQuery/EmailSettings", "get")
                if(resp.success){
                    return resp.data as EmailSettingsData
                }
            },
            saveEmailSettings: async(data:{
                enabled:boolean
                smtpHost:string
                smtpPort:number
                enableSsl:boolean
                userName:string
                password:string
                fromAddress:string
                fromDisplayName:string
            }, verifyPwd:string)=>{
                const resp = await this.httpClient.request(
                    "/api/AdminQuery/SaveEmailSettings",
                    "postForm",
                    {...data, verifyPwd},
                    data.enabled ? "邮件服务已启用" : "邮件服务配置已保存",
                    true
                )
                if(resp.success){
                    return resp.data as EmailSettingsData
                }
            },
            remindWiki: async(wikiId:number, content:string)=>{
                const resp = await this.httpClient.request(
                    "/api/AdminQuery/RemindWiki",
                    "postRaw",
                    {WikiId: wikiId, Content: content},
                    "提醒已发送",
                    true
                )
                return resp.success
            },
        },
        adminStatus:{
            status: async(range:string)=>{
                const resp = await this.httpClient.request("/api/AdminStatus/Status", "get", {range})
                if(resp.success){
                    return resp.data as AdminStatusData
                }
            },
            access: async()=>{
                const resp = await this.httpClient.request("/api/AdminStatus/Access", "get")
                if(resp.success){
                    return resp.data as { level:number, updated:string, updatedByName:string }
                }
                return { level: 0, updated: "", updatedByName: "" }
            },
            moment: async(moment:string, window:number)=>{
                const resp = await this.httpClient.request("/api/AdminStatus/AtMoment", "get", {moment, window})
                if(resp.success){
                    return resp.data as AdminStatusMomentData
                }
            },
            saveAccess: async(level:number, verifyPwd:string)=>{
                const resp = await this.httpClient.request(
                    `/api/AdminStatus/SaveAccess?verifyPwd=${encodeURIComponent(verifyPwd)}`,
                    "postForm",
                    { level },
                    "站点状态开放级别已保存",
                    true
                )
                return resp.success
            }
        },
        quickSearch:{
            wikiItem:async(s:string, excludeDir?:number)=>{
                const res = await this.httpClient.request(
                    "/api/QuickSearch/WikiItem",
                    "get",
                    {s, excludeDir}
                )
                if(res.success){
                    return res.data as QuickSearchResult;
                }
            },
            userName:async(s:string)=>{
                const res = await this.httpClient.request(
                    "/api/QuickSearch/UserName",
                    "get",
                    {s}
                )
                if(res.success){
                    return res.data as QuickSearchResult;
                }
            },
            userGroupName:async(s:string)=>{
                const res = await this.httpClient.request(
                    "/api/QuickSearch/UserGroupName",
                    "get",
                    {s}
                )
                if(res.success){
                    return res.data as QuickSearchResult;
                }
            },
            fileItem:async(s:string)=>{
                const res = await this.httpClient.request(
                    "/api/QuickSearch/FileItem",
                    "get",
                    {s}
                )
                if(res.success){
                    return res.data as QuickSearchResult;
                }
            },
            material:async(s:string)=>{
                const res = await this.httpClient.request(
                    "/api/QuickSearch/Material",
                    "get",
                    {s}
                )
                if(res.success){
                    return res.data as QuickSearchResult;
                }
            },
            fileDir:async(s:string)=>{
                const res = await this.httpClient.request(
                    "/api/QuickSearch/FileDir",
                    "get",
                    {s}
                )
                if(res.success){
                    return res.data as QuickSearchResult;
                }
            },
            copyableTextSection:async(s:string)=>{
                const res = await this.httpClient.request(
                    "/api/QuickSearch/CopyableTextSection",
                    "get",
                    {s}
                )
                if(res.success){
                    return res.data as QuickSearchResult;
                }
            },
            copyableFreeTable:async(s:string)=>{
                const res = await this.httpClient.request(
                    "/api/QuickSearch/CopyableFreeTable",
                    "get",
                    {s}
                )
                if(res.success){
                    return res.data as QuickSearchResult;
                }
            }
        },
        wikiCenteredHomePage:{
            get:async(latestCount:number)=>{
                const resp = await this.httpClient.request(
                    "/api/WikiCenteredHomePage/Get",
                    "get",
                    {latestCount}
                );
                if(resp.success){
                    return resp.data as WikiCenteredHomePage
                }
            }
        },
        dailyNews:{
            get:async()=>{
                const resp = await this.httpClient.request(
                    "/api/DailyNews/Get",
                    "get"
                );
                if(resp.success){
                    return resp.data as DailyNews|null
                }
            },
            save:async(reqObj:DailyNewsSaveRequest)=>{
                const resp = await this.httpClient.request(
                    "/api/DailyNews/Save",
                    "postRaw",
                    reqObj,
                    "已保存",
                    true);
                return resp.success;
            },
            images:async()=>{
                const resp = await this.httpClient.request(
                    "/api/DailyNews/Images",
                    "get"
                );
                if(resp.success){
                    return resp.data as Array<DailyNewsImageItem>
                }
            }
        },
        utils:{
            urlPathName:async(input:string)=>{
                const resp = await this.httpClient.request(
                    "/api/Utils/UrlPathName",
                    "get",
                    {input}
                )
                if(resp.success){
                    return resp.data.res as string;
                }
            }
        },
        heartbeat:{
            do:async(req:HeartbeatRequest)=>{
                const resp = await this.httpClient.request(
                    "/api/Heartbeat/Do",
                    "get",
                    req
                )
                return resp.success
            },
            doRangeForWiki:async(wikiId:number)=>{
                const resp = await this.httpClient.request(
                    "/api/Heartbeat/DoRangeForWiki",
                    "get",
                    {wikiId}
                )
                return resp.success
            },
            release:async(req:HeartbeatRequest)=>{
                const resp = await this.httpClient.request(
                    "/api/Heartbeat/Release",
                    "get",
                    req
                )
                return resp.success
            },
            releaseRangeForWiki:async(wikiId:number)=>{
                const resp = await this.httpClient.request(
                    "/api/Heartbeat/ReleaseRangeForWiki",
                    "get",
                    {wikiId}
                )
                return resp.success
            }
        },
        latestWork:{
            get:async(uid=-1)=>{
                const resp = await this.httpClient.request(
                    "/api/LatestWork/Get", "get", {uid}
                )
                if(resp.success){
                    return resp.data as LatestWorkViewItem[]
                }
            },
        },
        searchWikiContent:{
            search:async(str:string)=>{
                if(!str){
                    return;
                }
                const resp = await this.httpClient.request(
                    "/api/WikiContentSearch/Search",
                    "get",
                    {str},
                    undefined, true
                )
                if(resp.success){
                    return resp.data as WikiContentSearchResult
                }
            }
        },
        myWikis:{
            myWikisOverall: async(uid?:number)=>{
                const resp = await this.httpClient.request(
                    "/api/MyWikis/MyWikisOverall",
                    "get",
                    {uid},
                )
                if(resp.success){
                    return resp.data as MyWikisOverallResp
                }
            }
        },
        wikiTopBriefsOfDir:{
            get: async(req:WikiTopBriefOfDirRequest)=>{
                const resp = await this.httpClient.request(
                    "/api/WikiTopBriefsOfDir/Get",
                    "postRaw",
                    req
                )
                if(resp.success){
                    return resp.data as WikiTopBriefOfDirResponse
                }
            }
        }
    }
    split = {
        wikiImportExport:{
            exportMyWikis:async(urlPathNames?:string, verifyPwd?:string)=>{
                const resp = await this.httpClient.request(
                    '/api/WikiImportExport/ExportMyWikis',
                    'download',
                    {urlPathNames, verifyPwd},undefined,true
                )
                if(resp.success){
                    return resp.data as Blob
                }
            },
            exportAllWikis:async(urlPathNames?:string, verifyPwd?:string)=>{
                const resp = await this.httpClient.request(
                    '/api/WikiImportExport/ExportAllWikis',
                    'download',
                    {urlPathNames, verifyPwd},undefined,true
                )
                if(resp.success){
                    return resp.data as Blob
                }
            },
            previewImport:async(file:File)=>{
                const resp = await this.httpClient.request(
                    '/api/WikiImportExport/PreviewImport',
                    'postForm',
                    {file},
                    undefined,
                    true
                )
                if(resp.success){
                    return resp.data as ImportPreview
                }
            },
            checkFileStatus:async(urls:string[])=>{
                const resp = await this.httpClient.request(
                    '/api/WikiImportExport/CheckFileStatus',
                    'postRaw',
                    urls
                )
                if(resp.success){
                    return resp.data as FileStatusResult[]
                }
            },
            importWikis:async(file:File, targetUserId?:number)=>{
                const resp = await this.httpClient.request(
                    '/api/WikiImportExport/ImportWikis',
                    'postForm',
                    {file, targetUserId},
                    '导入成功',
                    true
                )
                if(resp.success){
                    return resp.data as {ImportedCount:number}
                }
            }
        }
    }
    ai = {
        chat: {
            createConversation: async(aiInstanceConfigId:number, title?:string, modelName?:string, currentWikiItemId?:number)=>{
                const resp = await this.httpClient.request(
                    "/api/AiChat/CreateConversation",
                    "postForm",
                    { aiInstanceConfigId, title, modelName, currentWikiItemId }
                )
                if(resp.success){
                    return resp.data as AiConversation
                }
            },
            getConversations: async(aiInstanceConfigId:number, includeArchived?:boolean)=>{
                const resp = await this.httpClient.request(
                    "/api/AiChat/GetConversations",
                    "get",
                    { aiInstanceConfigId, includeArchived }
                )
                if(resp.success){
                    return resp.data as AiConversation[]
                }
                return []
            },
            getArchivedConversations: async(aiInstanceConfigId:number)=>{
                const resp = await this.httpClient.request(
                    "/api/AiChat/GetArchivedConversations",
                    "get",
                    { aiInstanceConfigId }
                )
                if(resp.success){
                    return resp.data as AiConversation[]
                }
                return []
            },
            setConversationPinned: async(conversationId:number, isPinned:boolean)=>{
                const resp = await this.httpClient.request(
                    "/api/AiChat/SetConversationPinned",
                    "postForm",
                    { conversationId, isPinned },
                    isPinned ? "已顶置" : "已取消顶置",
                    true
                )
                return resp.success
            },
            setConversationArchived: async(conversationId:number, isArchived:boolean)=>{
                const resp = await this.httpClient.request(
                    "/api/AiChat/SetConversationArchived",
                    "postForm",
                    { conversationId, isArchived },
                    isArchived ? "已归档" : "已取消归档",
                    true
                )
                return resp.success
            },
            getMessages: async(conversationId:number)=>{
                const resp = await this.httpClient.request(
                    "/api/AiChat/GetMessages",
                    "get",
                    { conversationId }
                )
                if(resp.success){
                    return resp.data as AiMessage[]
                }
                return []
            },
            getGenerationStatus: async(conversationId:number)=>{
                const resp = await this.httpClient.request(
                    "/api/AiChat/GetGenerationStatus",
                    "get",
                    { conversationId }
                )
                if(resp.success){
                    return (resp.data as {isGenerating:boolean}).isGenerating
                }
                return false
            },
            setConversationWikiItem: async(conversationId:number, wikiItemId:number)=>{
                const resp = await this.httpClient.request(
                    "/api/AiChat/SetConversationWikiItem",
                    "postForm",
                    { conversationId, wikiItemId },
                    wikiItemId > 0 ? "已切换为当前词条" : "已解除词条绑定",
                    true
                )
                return resp.success
            },
            getWikiTitle: async(wikiItemId:number)=>{
                const resp = await this.httpClient.request(
                    "/api/AiChat/GetWikiTitle",
                    "get",
                    { wikiItemId }
                )
                if(resp.success){
                    return (resp.data as {title:string|null}).title
                }
                return null
            },
            renameConversation: async(conversationId:number, title:string)=>{
                const resp = await this.httpClient.request(
                    "/api/AiChat/RenameConversation",
                    "postForm",
                    { conversationId, title },
                    "重命名成功",
                    true
                )
                return resp.success
            },
            deleteConversation: async(conversationId:number)=>{
                const resp = await this.httpClient.request(
                    "/api/AiChat/DeleteConversation",
                    "postForm",
                    { conversationId },
                    "删除成功",
                    true
                )
                return resp.success
            }
        },
        instanceConfig: {
            get: async(id:number)=>{
                const resp = await this.httpClient.request(
                    "/api/AiInstanceConfig/Get",
                    "get",
                    { id }
                )
                if(resp.success){
                    return resp.data as AiInstanceConfig
                }
            },
            getList: async(groupId:number)=>{
                const resp = await this.httpClient.request(
                    "/api/AiInstanceConfig/GetList",
                    "get",
                    { groupId }
                )
                if(resp.success){
                    return resp.data as AiInstanceConfigSummary[]
                }
                return []
            },
            getListOfAll: async()=>{
                const resp = await this.httpClient.request(
                    "/api/AiInstanceConfig/GetListOfAll",
                    "get"
                )
                if(resp.success){
                    return resp.data as AiInstanceConfigSummary[]
                }
                return []
            },
            getMyAvailableInstances: async()=>{
                const resp = await this.httpClient.request(
                    "/api/AiInstanceConfig/GetMyAvailableInstances",
                    "get"
                )
                if(resp.success){
                    return resp.data as AiInstanceConfigSummary[]
                }
                return []
            },
            set: async(config:AiInstanceConfigEditModel)=>{
                const resp = await this.httpClient.request(
                    "/api/AiInstanceConfig/Set",
                    "postRaw",
                    config,
                    "保存成功",
                    true
                )
                return resp.success
            },
            del: async(id:number, groupId:number)=>{
                const resp = await this.httpClient.request(
                    "/api/AiInstanceConfig/Delete",
                    "postForm",
                    { id, groupId },
                    "删除成功",
                    true
                )
                return resp.success
            },
            getAvailableModels: async(apiBaseUrl:string, apiKey:string, instanceId?:number)=>{
                const resp = await this.httpClient.request(
                    "/api/AiInstanceConfig/GetAvailableModels",
                    "postRaw",
                    { apiBaseUrl, apiKey, instanceId }
                )
                if(resp.success){
                    return resp.data as AiAvailableModelsResult
                }
            }
        },
        usage: {
            myUsage: async(aiInstanceConfigId:number)=>{
                const resp = await this.httpClient.request(
                    "/api/AiUsage/MyUsage",
                    "get",
                    { aiInstanceConfigId }
                )
                if(resp.success){
                    return resp.data as { TotalTokens: number }
                }
            },
            groupRanking: async(groupId:number, since?:Date)=>{
                const resp = await this.httpClient.request(
                    "/api/AiUsage/GroupRanking",
                    "get",
                    { groupId, since }
                )
                if(resp.success){
                    return resp.data as ConfigUsageSummary[]
                }
                return []
            },
            groupUsageTrend: async(groupId:number, mode:string, instanceId:number)=>{
                const resp = await this.httpClient.request(
                    "/api/AiUsage/GroupUsageTrend",
                    "get",
                    { groupId, mode, instanceId }
                )
                if(resp.success){
                    return resp.data as UsageTrendBucket[]
                }
                return []
            },
            groupRecords: async(groupId:number, instanceId:number, skip:number)=>{
                const resp = await this.httpClient.request(
                    "/api/AiUsage/GroupRecords",
                    "get",
                    { groupId, instanceId, skip }
                )
                if(resp.success){
                    return resp.data as AiUsageRecordViewItem[]
                }
                return []
            },
            conversationMessages: async(groupId:number, conversationId:number)=>{
                const resp = await this.httpClient.request(
                    "/api/AiUsage/ConversationMessages",
                    "get",
                    { groupId, conversationId }
                )
                if(resp.success){
                    return resp.data as AiMessage[]
                }
            },
            conversationInstanceInfo: async(groupId:number, conversationId:number)=>{
                const resp = await this.httpClient.request(
                    "/api/AiUsage/ConversationInstanceInfo",
                    "get",
                    { groupId, conversationId }
                )
                if(resp.success){
                    return resp.data as { InstanceId:number, InstanceName:string|null }
                }
            }
        }
    }
}

export function fileDownloadLink(fileId:number){
    return (import.meta.env.VITE_ApiUrlBase || '') + '/api/FileItem/Download?id=' + fileId
}