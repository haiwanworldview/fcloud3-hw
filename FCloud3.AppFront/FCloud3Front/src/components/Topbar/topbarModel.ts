export interface TopbarModel {
    Items: TopbarModelItem[]
}

export interface TopbarModelItem{
    Title: string
    Link?: string
    IsActive?: boolean
    SubItems?: TopbarModelSubItem[]
}

export interface TopbarModelSubItem{
    Title: string
    Link: string
    MembersOnly?: boolean
}

export async function getTopbarModel(): Promise<TopbarModel> {
    const model: TopbarModel = {
        Items: [
            {
                Title: "主页",
                Link: "/HomePage"
            },
            {
                Title: "通知",
                SubItems: [
                    {
                        Title: "本平台使用规定的补充",
                        Link: "/rules"
                    },
                    {
                        Title: "私服修改通知",
                        Link: "/w/notice-20261025"
                    }
                ]
            },
            {
                Title: "聊天",
                SubItems: [
                    {
                        Title: "私聊",
                        Link: "/chat",
                        MembersOnly: true
                    },
                    {
                        Title: "群聊",
                        Link: "/GroupChat",
                        MembersOnly: true
                    }
                ]
            },
            {
                Title: "创作",
                SubItems: [
                    {
                        Title: "所有作品",
                        Link: "/d"
                    },
                    {
                        Title: "我的词条",
                        Link: "/MyWikis"
                    },
                    {
                        Title: "素材列表",
                        Link: "/materials"
                    },
                    {
                        Title: "正文搜索",
                        Link: "/WikiContentSearch"
                    },
                    {
                        Title: "AI 助手",
                        Link: "/AiChat"
                    },
                    {
                        Title: "语法指南",
                        Link: "/GrammarHelp"
                    },
                    {
                        Title: "插件列表",
                        Link: "/wikiPlugins"
                    },
                    {
                        Title: "嵌入三方",
                        Link: "/wikiIframeWhitelist"
                    },
                    {
                        Title: "问题反馈",
                        Link: "/wikiBugHelp"
                    },
                    {
                        Title: "使用帮助",
                        Link: "/help"
                    }
                ]
            },
            {
                Title: "用户",
                SubItems:[
                    {
                        Title: "我的",
                        Link: "/u",
                    },
                    {
                        Title: "用户组",
                        Link: "/UserGroup"
                    },
                    {
                        Title: "用户列表",
                        Link: "/UserList"
                    },
                    {
                        Title: "用户登录",
                        Link: "/Login"
                    }
                ]
            },
            {
                Title: "更多",
                SubItems: [
                    {
                        Title: "站外工具",
                        Link: "/Tools"
                    },
                    {
                        Title: "地形飞行",
                        Link: "/Terraflight",
                        MembersOnly: true
                    },
                    {
                        Title: "公交电显",
                        Link: "/FicKit/BusDisplay",
                        MembersOnly: true
                    },
                    {
                        Title: "海岏历换算",
                        Link: "/FicKit/HaiwanCalendar"
                    },
                    {
                        Title: "线路绘图",
                        Link: "http://aarc.hwr.jowei19.com/"
                    },
                    {
                        Title: "货币换算",
                        Link: "/FicKit/Currency"
                    },
                    {
                        Title: "涂装设计",
                        Link: "/FicKit/TransportPaint",
                        MembersOnly: true
                    },
                    {
                        Title: "海岏文库",
                        Link: "/FicKit/Article",
                        MembersOnly: true
                    },
                    {
                        Title: "关于",
                        Link: "/About"
                    }
                ]
            }
        ]
    }
    return Promise.resolve(model)
}
