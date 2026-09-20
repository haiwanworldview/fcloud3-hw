import { Router } from "vue-router";
import { addToRouter } from "@/utils/routerAdd";
import AiChatPage from "../AiChatPage.vue";
import AiInstanceListPage from "../AiInstanceListPage.vue";
import AiInstanceEditPage from "../AiInstanceEditPage.vue";
import AiUsagePage from "../AiUsagePage.vue";
import AiConversationHistoryPage from "../AiConversationHistoryPage.vue";
import AiGuide from "../AiGuide.vue";

export function addAi(r: Router) {
    addToRouter(r, routes);
}

const routes = [
    {
        path: "/AiChat/:aiInstanceConfigId(\\d+)?/:conversationId(\\d+)?",
        component: AiChatPage,
        props: true,
        name: "aiChat"
    },
    {
        path: "/AiInstance/ListOfGroup/:groupId(\\d+)",
        component: AiInstanceListPage,
        props: true,
        name: "aiInstanceList"
    },
    {
        path: "/AiInstance/All",
        component: AiInstanceListPage,
        props: true,
        name: "aiInstanceAll"
    },
    {
        path: "/AiInstance/Create",
        component: AiInstanceEditPage,
        props: true,
        name: "aiInstanceCreate"
    },
    {
        path: "/AiInstance/Edit/:instanceId(\\d+)",
        component: AiInstanceEditPage,
        props: true,
        name: "aiInstanceEdit"
    },
    {
        path: "/AiUsage/OfGroup/:groupId(\\d+)",
        component: AiUsagePage,
        props: true,
        name: "aiUsage"
    },
    {
        path: "/AiUsage/OfInstance/:instanceId(\\d+)",
        component: AiUsagePage,
        props: true,
        name: "aiUsageOfInstance"
    },
    {
        path: "/AiConversationHistory/:conversationId(\\d+)",
        component: AiConversationHistoryPage,
        props: true,
        name: "aiConversationHistory"
    },
    {
        path: "/AiGuide",
        component: AiGuide,
        props: true,
        name: "aiGuide"
    }
];
