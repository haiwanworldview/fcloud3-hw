import { padStart } from 'lodash-es'

export function getTimeStamp(){
    return (new Date()).getTime()/1000
}
export function getTimeStampMs(){
    return (new Date()).getTime()
}
export class TimedLock{
    ms:number
    time:number
    constructor(ms:number){
        this.ms = ms;
        this.time = 0;
    }
    isOk(){
        const now = getTimeStampMs();
        if(now - this.time > this.ms){
            this.time = now;
            return true;
        }
        return false;
    }
}
export function timeReadable(type:'ymd'|'ymdhm'='ymd'){
    const t = new Date()
    const y = t.getFullYear().toString()
    let m = (t.getMonth()+1).toString()
    let d = t.getDate().toString()
    m = padStart(m, 2, '0')
    d = padStart(d, 2, '0')
    if(type==='ymd')
        return `${y}${m}${d}`
    let hour = t.getHours().toString()
    let min = t.getMinutes().toString()
    hour = padStart(hour, 2, '0')
    min = padStart(min, 2, '0')
    return `${y}${m}${d}_${hour}${min}`
}

const pad2 = (n: number) => String(n).padStart(2, '0')

/**
 * 将消息时间原始字符串格式化为 YYYY/MM/DD-HH:mm:ss
 * 兼容 "yyyy-MM-dd HH:mm:ss" 与 ISO 字符串；解析失败时原样返回
 */
export function formatMessageTime(raw: string | null | undefined): string {
    if (!raw) return ''
    const normalized = raw.includes('T') ? raw : raw.replace(' ', 'T')
    const d = new Date(normalized)
    if (Number.isNaN(d.getTime())) return raw
    return `${d.getFullYear()}/${pad2(d.getMonth() + 1)}/${pad2(d.getDate())}-${pad2(d.getHours())}:${pad2(d.getMinutes())}:${pad2(d.getSeconds())}`
}