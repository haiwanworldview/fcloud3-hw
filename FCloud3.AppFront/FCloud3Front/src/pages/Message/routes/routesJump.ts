import { useRouter } from "vue-router";

export function useMessageRoutesJump(){
    const router = useRouter();
    const jumpToNotifs = () => {
        router.push({name:"notifs"});
    }
    const jumpToChat = (userId?:number) => {
        if(userId && userId > 0)
            router.push({path:"/chat", query:{userto:String(userId)}})
        else
            router.push("/chat")
    }
    const jumpToChatAll = () => {
        router.push("/chatall")
    }
    const jumpToGroupChat = (groupId?:number) => {
        if(groupId !== undefined && groupId !== null)
            router.push({name:"groupChat", params:{groupId}})
        else
            router.push({name:"groupChat"})
    }
    return { jumpToNotifs, jumpToChat, jumpToChatAll, jumpToGroupChat }
}