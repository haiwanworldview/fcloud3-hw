import { useRouter } from "vue-router"

export function useAiRoutesJump() {
    const router = useRouter();
    const jumpToAiChatRoute = (aiInstanceConfigId?: number, conversationId?: number) => {
        return {
            name: "aiChat",
            params: {
                aiInstanceConfigId: aiInstanceConfigId?.toString(),
                conversationId: conversationId?.toString()
            }
        };
    };
    const jumpToAiChat = (aiInstanceConfigId?: number, conversationId?: number) => {
        router.push(jumpToAiChatRoute(aiInstanceConfigId, conversationId));
    };
    const jumpToAiInstanceListRoute = (groupId: number) => {
        return { name: "aiInstanceList", params: { groupId: groupId.toString() } };
    };
    const jumpToAiInstanceList = (groupId: number) => {
        router.push(jumpToAiInstanceListRoute(groupId));
    };
    const jumpToAiInstanceCreateRoute = (groupId: number) => {
        return { name: "aiInstanceCreate", query: { groupId: groupId.toString() } };
    };
    const jumpToAiInstanceCreate = (groupId: number) => {
        router.push(jumpToAiInstanceCreateRoute(groupId));
    };
    const jumpToAiInstanceEditRoute = (instanceId: number) => {
        return { name: "aiInstanceEdit", params: { instanceId: instanceId.toString() } };
    };
    const jumpToAiInstanceEdit = (instanceId: number) => {
        router.push(jumpToAiInstanceEditRoute(instanceId));
    };
    const jumpToAiUsageRoute = (groupId: number, instanceId?: number) => {
        if (instanceId) {
            return { name: "aiUsageOfInstance", params: { instanceId: instanceId.toString() } };
        }
        return { name: "aiUsage", params: { groupId: groupId.toString() } };
    };
    const jumpToAiUsage = (groupId: number, instanceId?: number) => {
        router.push(jumpToAiUsageRoute(groupId, instanceId));
    };
    const jumpToAiConversationHistoryRoute = (groupId: number, conversationId: number) => {
        return {
            name: "aiConversationHistory",
            params: { conversationId: conversationId.toString() },
            query: { groupId: groupId.toString() }
        };
    };
    const jumpToAiConversationHistory = (groupId: number, conversationId: number) => {
        router.push(jumpToAiConversationHistoryRoute(groupId, conversationId));
    };
    const jumpToAiGuideRoute = () => {
        return { name: "aiGuide" };
    };
    const jumpToAiGuide = () => {
        router.push(jumpToAiGuideRoute());
    };
    return {
        jumpToAiChatRoute,
        jumpToAiChat,
        jumpToAiInstanceListRoute,
        jumpToAiInstanceList,
        jumpToAiInstanceCreateRoute,
        jumpToAiInstanceCreate,
        jumpToAiInstanceEditRoute,
        jumpToAiInstanceEdit,
        jumpToAiUsageRoute,
        jumpToAiUsage,
        jumpToAiConversationHistoryRoute,
        jumpToAiConversationHistory,
        jumpToAiGuideRoute,
        jumpToAiGuide
    };
}
