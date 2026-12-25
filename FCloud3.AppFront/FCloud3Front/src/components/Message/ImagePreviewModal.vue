<script setup lang="ts">
import { onMounted, onUnmounted } from 'vue';

const props = defineProps<{
    src: string;
    title?: string;
}>();
const emit = defineEmits<{
    (e: 'close'): void;
}>();

function close() {
    emit('close');
}

function onKeydown(e: KeyboardEvent) {
    if (e.key === 'Escape')
        close();
}

onMounted(() => document.addEventListener('keydown', onKeydown));
onUnmounted(() => document.removeEventListener('keydown', onKeydown));
</script>

<template>
    <Teleport to="body">
        <div class="imagePreviewMask" @click.self="close">
            <button class="previewClose" title="关闭" @click="close">×</button>
            <figure class="previewFigure">
                <img class="previewImg" :src="src" :alt="title || '图片预览'" @click.stop="close" />
                <figcaption v-if="title" class="previewCaption">{{ title }}</figcaption>
            </figure>
        </div>
    </Teleport>
</template>

<style scoped lang="scss">
.imagePreviewMask {
    position: fixed;
    inset: 0;
    z-index: 1000;
    display: flex;
    align-items: center;
    justify-content: center;
    padding: 32px;
    background: rgba(15, 23, 42, .82);
}
.previewFigure {
    margin: 0;
    display: flex;
    flex-direction: column;
    align-items: center;
    gap: 10px;
    max-width: 100%;
    max-height: 100%;
}
.previewImg {
    max-width: 100%;
    max-height: calc(100vh - 80px);
    object-fit: contain;
    border-radius: 10px;
    box-shadow: 0 18px 50px rgba(0, 0, 0, .45);
    cursor: zoom-out;
    user-select: none;
}
.previewCaption {
    color: #e2e8f0;
    font-size: 13px;
    max-width: 80vw;
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
}
.previewClose {
    position: absolute;
    top: 20px;
    right: 24px;
    width: 38px;
    height: 38px;
    border: none;
    border-radius: 10px;
    background: rgba(255, 255, 255, .14);
    color: #fff;
    font-size: 22px;
    line-height: 1;
    cursor: pointer;
    &:hover { background: rgba(255, 255, 255, .28); }
}
</style>
