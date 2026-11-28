import { useRouter } from "vue-router";

export function useMessageRoutesJump(){
    const router = useRouter();
    const jumpToNotifs = () => {
        router.push({name:"notifs"});
    }
    const jumpToGroupChat = (groupId?:number) => {
        if(groupId && groupId > 0)
            router.push({name:"groupChat", params:{groupId}})
        else
            router.push({name:"groupChat"})
    }
    return { jumpToNotifs, jumpToGroupChat }
}