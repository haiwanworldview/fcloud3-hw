import toolsSource from './Tools.vue?raw'

/**
 * 工具数量：直接数「实用工具」页面源码里 .toolItem 区块的个数。
 * 这样在 Tools.vue 里新增/删除一个工具，首页统计会自动跟着变，不用再手改数字。
 */
export const toolCount = (toolsSource.match(/class="toolItem"/g) ?? []).length
