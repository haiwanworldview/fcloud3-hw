import { defineStore } from "pinia";
import { ref } from "vue";

export type AiUsageVizType = 'none' | '8h' | '24h' | '7d' | '8w'

export const useAiUsageVisualizationStore = defineStore('aiUsageVisualization', () => {
    const showPie = ref(true)
    const vizType = ref<AiUsageVizType>('none')
    return { showPie, vizType }
}, {
    persist: {
        key: 'aiUsageVisualization'
    }
})
