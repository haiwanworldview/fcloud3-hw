<template>
<Teleport to="body">
    <div class="reportDialogMask" @click.self="close">
        <div class="reportDialog">
            <div class="dialogHead">
                <div class="dialogTitle">举报聊天内容</div>
                <button class="dialogClose" :disabled="submitting" @click="close">×</button>
            </div>
            <div class="dialogBody">
                <div class="contextBox">
                    <div class="contextLabel">{{ contextTitle }}</div>
                    <div class="contextDetail">{{ contextDetail }}</div>
                </div>
                <label class="reasonLabel" for="chatReportReason">举报理由</label>
                <textarea id="chatReportReason" v-model="reason" maxlength="500"
                    placeholder="请说明违规情况，例如辱骂、骚扰、广告等（至少2个字）"
                    :disabled="submitting"></textarea>
                <div class="reasonFoot">
                    <span class="reasonTip">提交后由超管及以上核实，请勿恶意举报</span>
                    <span class="reasonCount">{{ reason.trim().length }}/500</span>
                </div>
                <div v-if="errorMessage" class="errorText">{{ errorMessage }}</div>
            </div>
            <div class="dialogFoot">
                <button class="cancelBtn" :disabled="submitting" @click="close">取消</button>
                <button class="submitBtn" :disabled="submitting || reason.trim().length < 2"
                    @click="submit">{{ submitting ? '提交中…' : '提交举报' }}</button>
            </div>
        </div>
    </div>
</Teleport>
</template>

<script setup lang="ts">
import { ref } from 'vue';

const props = defineProps<{
    contextTitle: string
    contextDetail: string
    submitting: boolean
    errorMessage?: string
}>()
const emit = defineEmits<{
    (e:'submit', reason:string):void
    (e:'close'):void
}>()
const reason = ref('')

function submit(){
    if(props.submitting || reason.value.trim().length < 2)
        return
    emit('submit', reason.value.trim())
}
function close(){
    if(props.submitting)
        return
    emit('close')
}
</script>

<style scoped>
.reportDialogMask{position:fixed;left:0;right:0;top:0;bottom:0;background:#0008;z-index:2000;display:flex;align-items:center;justify-content:center;padding:18px}
.reportDialog{width:min(520px,94vw);background:#fff;border-radius:14px;box-shadow:0 20px 50px #0003;overflow:hidden;display:flex;flex-direction:column}
.dialogHead{display:flex;align-items:center;justify-content:space-between;padding:16px 20px;border-bottom:1px solid #eee}
.dialogTitle{font-size:17px;font-weight:700;color:#222}
.dialogClose{border:0;background:transparent;font-size:24px;line-height:1;color:#888;cursor:pointer}
.dialogBody{padding:18px 20px 10px;display:flex;flex-direction:column;gap:10px}
.contextBox{background:#f6f8fb;border:1px solid #e4eaf2;border-radius:10px;padding:10px 12px}
.contextLabel{font-size:12px;color:#667;margin-bottom:4px}
.contextDetail{font-size:13px;color:#334;line-height:1.6;white-space:pre-wrap;word-break:break-word;max-height:110px;overflow:auto}
.reasonLabel{font-size:13px;font-weight:600;color:#333}
textarea{width:100%;box-sizing:border-box;height:110px;resize:vertical;border:1px solid #d9e0e9;border-radius:10px;padding:10px 12px;font-size:13px;line-height:1.6;outline:none;font-family:inherit}
textarea:focus{border-color:#4f8cff;box-shadow:0 0 0 3px #4f8cff1a}
.reasonFoot{display:flex;justify-content:space-between;gap:10px;font-size:12px;color:#8a93a2}
.reasonCount{white-space:nowrap}
.errorText{background:#fff1f0;border:1px solid #ffd7d0;color:#c4382f;border-radius:8px;padding:8px 10px;font-size:12px}
.dialogFoot{display:flex;justify-content:flex-end;gap:10px;padding:14px 20px 18px}
.cancelBtn,.submitBtn{border:0;border-radius:8px;padding:9px 18px;font-size:13px;cursor:pointer}
.cancelBtn{background:#f0f2f5;color:#555}
.submitBtn{background:#e5484d;color:#fff}
.cancelBtn:disabled,.submitBtn:disabled{opacity:.55;cursor:not-allowed}
</style>
