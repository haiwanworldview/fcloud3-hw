export const prefix = 'F3CAROUSEL:1:'
export interface Slide {src:string; name:string}
export interface Carousel {
    seconds:number
    width:number
    height:number
    fit:'contain'|'cover'
    slides:Slide[]
}
export const limits = {seconds:[1,3600],width:[120,2400],height:[80,1600]}
export function bounded(key:keyof typeof limits, n:number) {
    const [min,max] = limits[key]
    return Math.max(min, Math.min(max, Math.round(n)))
}
// Only accept single files from the local storage routes, never arbitrary URLs.
export function localImage(src:unknown):src is string {
    if(typeof src !== 'string') return false
    try {
        return /^\/(wikiFile|material|upload|forum|test)\/[^/\\?#%\u0000-\u001f]+\.(png|jpe?g|gif|webp|avif|bmp|svg)$/i.test(decodeURIComponent(src))
    } catch {return false}
}
export function readCarousel(value:string):Carousel {
    const cfg:Carousel = {seconds:5,width:800,height:450,fit:'contain',slides:[]}
    if (!value.startsWith(prefix)) return cfg
    try {
        const raw = JSON.parse(value.slice(prefix.length))
        for(const key of ['seconds','width','height'] as const)
            if(Number.isFinite(raw?.[key])) cfg[key]=bounded(key,raw[key])
        if(raw?.fit==='cover') cfg.fit='cover'
        if(Array.isArray(raw?.slides)) for(const item of raw.slides){
            if(localImage(item?.src) && typeof item.name==='string')
                cfg.slides.push({src:item.src,name:item.name.slice(0,128)})
            if(cfg.slides.length===50) break
        }
    }catch { /* Keep empty or incomplete sections editable. */ }
    return cfg
}
