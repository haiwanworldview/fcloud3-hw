import { Router } from "vue-router";
import Notifications from "../Notifications.vue";
import Chat from "../Chat.vue";
import ChatAll from "../ChatAll.vue";
import GroupChat from "../GroupChat.vue";
import { addToRouter } from "@/utils/routerAdd";

export function addMessages(r:Router){
    addToRouter(r,routes);
}

const routes = [
    {
        path:"/notifications",
        component: Notifications,
        name:"notifs"
    },
    {
        path:"/chat",
        component: Chat,
        name:"chat"
    },
    {
        path:"/chatall",
        component: ChatAll,
        name:"chatAll"
    },
    {
        path:"/GroupChat/:groupId(\\d+)?",
        component: GroupChat,
        props: true,
        name:"groupChat"
    }
]