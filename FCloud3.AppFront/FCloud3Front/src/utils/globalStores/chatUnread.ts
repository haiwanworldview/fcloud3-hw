import { Ref, ref } from "vue";
import { defineStore } from "pinia";
import { Api } from "../com/api";
import { useIdentityInfoStore } from "./identityInfo";
import { UserType } from "@/models/identities/user";

const chatUnreadPollIntervalSec = 10;

//消息未读消息数量（私聊+群聊，自动轮询，供顶栏消息入口显示红点）
export const useChatUnreadStore = defineStore('chatUnread', ()=>{
    let api:Api|undefined
    let showTopbar:Ref<boolean>|undefined
    let initialized = false
    const unreadChatCount = ref(0)
    const idenStore = useIdentityInfoStore();

    function setupStore(apiInstance:Api, showTopbarStatus:Ref<boolean>){
        if(initialized)
            return
        initialized = true
        api = apiInstance;
        showTopbar = showTopbarStatus;
        setTimeout(() => refresh(), 1000) //初始化时立即查询一次
        setInterval(() => refresh(), chatUnreadPollIntervalSec*1000) //每隔x秒查询一次
    }

    function canQuery():boolean{
        const type = idenStore.iden?.Type ?? UserType.Tourist
        return !!showTopbar?.value && !!api && (idenStore.iden?.Id ?? 0) > 0
            && type >= UserType.Member
    }

    async function refresh():Promise<void>{
        if(!canQuery()){
            unreadChatCount.value = 0;
            return
        }
        const [priv, grp] = await Promise.all([
            api!.messages.chat.unreadCount(),
            api!.messages.groupChat.unreadCount()
        ]);
        //顶栏消息红点 = 私聊未读 + 群聊未读（免打扰会话已由后端排除，@我 仍计入）
        unreadChatCount.value = (priv ?? 0) + (grp ?? 0);
    }

    function setCount(count:number){
        unreadChatCount.value = Math.max(count, 0);
    }

    function decrease(amount = 1){
        unreadChatCount.value = Math.max(unreadChatCount.value - amount, 0);
    }

    function clear(){
        unreadChatCount.value = 0;
    }

    function enforceRefresh(){
        refresh()
    }

    return { setupStore, setCount, decrease, clear, enforceRefresh, unreadChatCount }
})
