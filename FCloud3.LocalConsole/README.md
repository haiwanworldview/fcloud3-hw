# FCloud3.LocalConsole（7755 本地管理控制台）

独立于主站进程运行的本地管理控制台，监听 `http://0.0.0.0:7755`，浏览器访问即可进入。
进入前需通过邮箱 + 验证码门禁；仅白名单邮箱 `3759403663@qq.com` 可登录。

## 门禁与安全

- 访问 `/` 先到验证页：输入邮箱后，由既有 SMTP 配置（`haiwanworldview@sina.com`）向登记邮箱发送 6 位验证码。
- 仅当**邮箱等于白名单地址**且**验证码正确**时才下发会话 Cookie（HttpOnly，浏览器会话级：关闭浏览器即清除；服务端仍按 `Console:SessionHours` 校验有效期）。
- 退出登录立即作废服务端会话并清除 Cookie；再次进入需重新验证码。
- 邮箱不符、验证码错误或过期等任一情况，均写入与主站共享的整合日志：
  - 动作：`consoleIntrusion`
  - 对象：`侵入7755端口`
  - 详情记录：尝试邮箱、正确验证码、填写的错误验证码、发生阶段。
- 日志文件与主站同一份：`Data/SecurityActionLog/actions.json`，可在主站后台整合日志中查看。

## 功能面板

登录后为多面板控制台，全部经后端访问主站，前端不直接持有主站凭证：

- **概览**：主站地址与健康状态、部署信息、邮件配置、快捷入口。
- **站点状态 / 流量**：按 1 小时～全部时间范围拉取主站 `AdminStatus/Status`，展示请求次数、路径数、请求/响应/总流量、访问趋势、热门路径 Top 30、HTTP 状态码分布。
- **数据查询**：按 ID 查询用户/用户组/词条/素材/文件；站内链接解析；按名称搜索；私聊/群聊聊天记录查看；另可加载全屏通知、邀请码、限制登录、人机验证设置、人机验证失败记录、邮件设置、举报审核、每日操作日志、反馈列表、每日新闻等后台只读数据。
- **后台操作**：
  - 账号登录态：强制下线、限制/解除限制登录、全部退出登录；
  - 用户：修改等级、重置密码、修改用户名；
  - 词条：封存/解封、改名、改链接、发送提醒；
  - 素材/文件：隐藏/取消隐藏、删除；
  - 聊天举报：判定有效/无效、直接禁言、解除禁言；
  - 反馈问题：处理举报、消除违规、退回；联动封存/解封词条、隐藏/解除隐藏评论。
  - 高危操作需填写站长密码（`verifyPwd`），由主站密码确认过滤器校验。
- **站点配置**：全屏通知（读取/保存/清除）、邀请码（新增/更新/删除）、邮件服务配置、人机验证（总开关、套用默认/命名预设、保存预设、完整设置与单独配置的原始 JSON）、每日新闻（主标题/链接/主图 + 小新闻列表）。
- **日志**：入侵记录（7755 端口）与整合日志（最近）。
- **维护**：部署与运行环境、主站后端可达性、数据库文件信息、Docker socket 状态；并可经主站 Init 接口执行下列维护动作。

### Init / 维护动作（MasterAdminCode 可手动重输重试）

| 分组 | 动作 |
| --- | --- |
| 数据库初始化 | `InitDb`（结构 Migrate） |
| 种子数据 | `InitWikis`、`InitUser`、`InitFileDirs`（仅空库写入） |
| 数据修复 | `FileDirSystemFix`、`FileDirSystemLoopFix`、`NameLengthFix`、`RmDupGroupRelations`、`GroupGC`、`SetUpdateToLastActive` |
| 重建索引（大负担） | `WikiTitleContainAutoFill`、`EnforceParseAll` |
| 单用户组删除 | `GroupDelete?name=<用户组名>` |

> InitController 路由为 `Init/{code}/[action]`，不走全局 `/api` 前缀。进入维护面板时会把后台配置的 `Console:MasterAdminCode` 自动填充到输入框；若主站返回「MasterAdminCode错误」，说明自动填充的 code 不对，可在框内手动改为正确 code 后重试该动作（清空则仍回退到后台配置值）。该 code 仅用于当次请求路由，不写入整合/入侵日志。

## 代理机制

控制台后端通过 `/api/proxy/{主站路径}` 反向访问主站后端：

- 后端用与主站一致的 JWT 密钥，为配置的站长用户签发长效 JWT，注入 `Authorization` 头后转发；前端不接触密钥。
- 透传方法、查询串与请求体，主站响应原样返回；主站的身份等级限制与密码确认仍然生效。
- 本地联调时主站后端地址为 `http://localhost:8099`；生产通过 `Console:MainSiteApiBase` 指向主站后端。

## 本地运行

控制台是**独立于主站的 dotnet 进程**，需随主站一起启动；主站后端需先在本地 `http://localhost:8099` 运行，控制台再启动后才能正常代理后台接口。

```bash
# 先启动主站后端，再启动控制台（也可在仓库根目录执行 start-local.sh 同时拉起两者）
dotnet run --project FCloud3.LocalConsole
```

- **本地根路径调试**：直接访问 `http://localhost:7755`（此时 `Console:PathBase` 可置空，控制台同时兼容根路径与配置子路径）。
- **生产同源挂载**：控制台经主站反向代理挂到同源子路径 `/console/`，访问 `https://<主站域名>/console/`。主站后台「管理员操作」页头部的「本地控制台」入口按当前站点地址拼接 `/console/`，新标签页打开；若浏览器拦截弹窗或控制台进程未启动，按钮会给出可见提示。

## 反向代理挂载（生产）

生产上主站与控制台是两个进程，由主站前置反代把 `/console/` 转发到本机 `127.0.0.1:7755`，**转发时保留 `/console/` 前缀**（控制台后端以 `PathBase=/console` 识别）。示例配置见：

- nginx：`deploy/console-nginx.conf.example`
- Caddy：`deploy/console-caddyfile.example`

> 注意：`localhost:7755` 在浏览器里永远指向访问者本机，前端无法改成服务器地址；因此生产环境必须由主站前置反代暴露 `/console/` 子路径，而不是让浏览器直连服务器的 7755 端口。控制台会话 Cookie 的 `Path` 与挂载子路径一致，仅在 `/console/` 下携带。

## 配置（`appsettings.json`）

| 配置项 | 说明 |
| --- | --- |
| `Console:PathBase` | 挂载子路径基址（生产反代 `/console/` 时为 `/console`；本地根路径调试可置空） |
| `Console:AllowedEmail` | 唯一允许登录的白名单邮箱 |
| `Console:MainSiteUrl` | 被管理主站前台地址 |
| `Console:MainSiteApiBase` | 被管理主站后端 API 地址（本地 `http://localhost:8099`） |
| `Console:AdminUserId` | 代理主站接口时扮演的站长用户 Id |
| `Console:MasterAdminCode` | 主站 MasterAdminCode，用于初始化等大批量敏感操作 |
| `Console:JwtDomain` / `Console:JwtSecretKey` | 与主站一致的 JWT 主体/受众与签名密钥 |
| `Console:DataDir` | 与主站共享的 Data 目录；可用环境变量 `DATA_DIR` 覆盖 |
| `Console:SessionHours` | 控制台会话有效期（小时） |
| `Console:CodeExpireMinutes` | 验证码有效期（分钟） |
| `Console:ResendSeconds` | 重发验证码冷却（秒） |
| `Email:*` | SMTP 发信配置，与主站保持一致 |

## 目录与数据

- 控制台只读共享主站 `Data` 目录下的文件（构建信息、整合日志、数据库文件）。
- 生产部署时，将主站 `Data` 挂载到控制台可访问的路径，并通过 `DATA_DIR` 指向该路径。

## 部署前提（待拓扑确认）

- **Docker 容器启停/重启**：需在控制台容器内挂载 `/var/run/docker.sock`，当前未挂载时面板仅显示状态、不可操作。
- 生产环境务必在 `appsettings.Production.json` 中使用独立的 JWT 密钥与 MasterAdminCode，不要沿用本地值。
