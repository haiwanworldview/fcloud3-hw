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

## 本地运行

```bash
dotnet run --project FCloud3.LocalConsole
```

启动后访问 `http://localhost:7755`。主站后台「管理员操作」页头部提供「本地控制台」入口，新标签页打开该地址（仅本机操作者可访问 localhost）。

## 配置（`appsettings.json`）

| 配置项 | 说明 |
| --- | --- |
| `Console:AllowedEmail` | 唯一允许登录的白名单邮箱 |
| `Console:MainSiteUrl` | 被管理主站地址（默认 `https://hwr.whjmctshb.com`） |
| `Console:DataDir` | 与主站共享的 Data 目录；可用环境变量 `DATA_DIR` 覆盖 |
| `Console:SessionHours` | 控制台会话有效期（小时） |
| `Console:CodeExpireMinutes` | 验证码有效期（分钟） |
| `Console:ResendSeconds` | 重发验证码冷却（秒） |
| `Email:*` | SMTP 发信配置，与主站保持一致 |

## 目录与数据

- 控制台只读共享主站 `Data` 目录下的文件（构建信息、整合日志）。
- 生产部署时，将主站 `Data` 挂载到控制台可访问的路径，并通过 `DATA_DIR` 指向该路径。

## 后续可扩展（待部署拓扑确认）

- 代理主站既有后台接口：用户/禁言/身份等级/站点配置等（需主站管理态凭证）。
- 主站进程启停/重启、数据库迁移与重置（取决于主站部署方式：Docker / systemd / IIS）。
