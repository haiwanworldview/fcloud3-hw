import { Router } from "vue-router";
import { addToRouter } from "@/utils/routerAdd"
import Currency from "../Currency.vue";
import Article from "../Article.vue";
import TransportPaint from "../TransportPaint.vue";
import BusDisplay from "../BusDisplay.vue";
import HaiwanCalendar from "../HaiwanCalendar.vue";

export function addFicKit(r:Router){
    addToRouter(r,routes);
}

const routes = [
    {
        path:"/FicKit/Currency",
        component: Currency,
        name: 'fickit-currency'
    },
    {
        path:"/FicKit/Article",
        component: Article,
        name: 'fickit-article'
    },
    {
        path:"/FicKit/TransportPaint",
        component: TransportPaint,
        name: 'fickit-transportpaint'
    },
    {
        path:"/FicKit/BusDisplay",
        component: BusDisplay,
        name: 'fickit-busdisplay'
    },
    {
        path:"/FicKit/HaiwanCalendar",
        component: HaiwanCalendar,
        name: 'fickit-haiwancalendar'
    },
    {
        path:"/FicKit/TransportPaint/MyDesigns",
        component: TransportPaint,
        props: { page: 'my-designs' },
        name: 'fickit-transportpaint-mydesigns'
    },
    {
        path:"/FicKit/TransportPaint/Admin",
        component: TransportPaint,
        props: { page: 'admin' },
        name: 'fickit-transportpaint-admin'
    },
    {
        path:"/FicKit/TransportPaint/RoofCalibrator",
        component: TransportPaint,
        props: { page: 'roof-calibrator' },
        name: 'fickit-transportpaint-roofcalibrator'
    },
    {
        path:"/FicKit/TransportPaint/TemplateGenerator",
        component: TransportPaint,
        props: { page: 'template-generator' },
        name: 'fickit-transportpaint-templategenerator'
    }
]