# FCloud3

本项目为一个介于论坛和 wiki 之间的系统，允许用户编辑内容（词条），以及相关的各种设置

本项目架构
- 后端 asp.net Core (.net10) 
- 前端 vue3 (TypeScript + Vite + Sass)

## 后端

- FCloud3.App 应用项目
- FCloud3.DbContexts 数据库上下文项目
- FCloud3.Diff 词条差异生成器项目
- FCloud3.Entities 实体类项目
- FCloud3.Repos repository 项目
    - 特殊情况除外，所有类都应继承 RepoBase&lt;T&gt;，并以 XxxRepo 命名
- FCloud3.Services 服务类项目
    - 所有类都应以 XxxService 命名
- FCloud3.WikiPreprocessor 词条解析器（本软件语法转为html）

### 注意事项

- 尽量使用新版 C# 语法（主构造函数，集合表达式）
- 改完后通过 dotnet build 验证编译是否通过
- 如果需要二次开发且维持 upstream：必须在单独的 DbContext 中创建和修改新的实体类，使用分离的迁移目录，与项目原有的 DbContext 和迁移保持隔离，不要动原有的实体类和迁移目录！如果不确定当前是不是维持 upstream 的二开：在相关修改前询问用户确认

### EF Core 迁移与数据库更新

- FCloud3.DbContexts 中的 `FCloudSqliteContextFactory` / `FCloudSqlServerContextFactory` 是 `IDesignTimeDbContextFactory` 设计时工厂，里面的连接字符串是写死的占位值
    - **关键**：自 EF Core 9 起，只要项目中存在 `IDesignTimeDbContextFactory` 实现，`dotnet ef` 就直接使用工厂，不会构建应用宿主（即使指定 `--startup-project FCloud3.App` 也一样），因此**永远不会读取 appsettings 中的 `Db` 节配置**
    - 工厂占位连接串的危害：SqlServer 工厂会连本机假实例导致异常；Sqlite 工厂的相对路径基于**启动项目目录**（`dotnet ef` 以 `--startup-project` 指定的项目目录为工作目录，而非命令运行目录），可能把迁移打到错误位置的库文件
- `dotnet ef` 命令必须带 `--startup-project FCloud3.App`：`Microsoft.EntityFrameworkCore.Design` 包只被 FCloud3.App 引用，缺省会报错（即使如此，上下文仍由设计时工厂创建，不读 appsettings）
- `migrations add` 不需要连数据库，用工厂生成迁移没问题，无需 `--connection`：
    - `dotnet ef migrations add <迁移名称> --project FCloud3.DbContexts --startup-project FCloud3.App --context FCloudSqliteContext`
    - `dotnet ef migrations add <迁移名称> --project FCloud3.DbContexts --startup-project FCloud3.App --context FCloudSqlServerContext`
- 因此开发时执行 `database update` 必须通过 `--connection` 显式传入目标数据库的连接字符串（从 appsettings 的 `Db:ConnStr` 复制）：
    - `dotnet ef database update --project FCloud3.DbContexts --startup-project FCloud3.App --context FCloudSqliteContext --connection "Data Source=Data/SqliteFiles/fcloud3.db"`
    - `dotnet ef database update --project FCloud3.DbContexts --startup-project FCloud3.App --context FCloudSqlServerContext --connection "<sqlserver连接串>"`
    - 注意 Sqlite 连接串中的相对路径基于 `--startup-project` 目录（即 FCloud3.App），而非命令运行目录，因此换目录执行不会打错库（`--project` 等路径参数仍相对命令运行目录）

## 前端

- style 统一使用 `<style lang="scss" scoped>`
- FicKit TransportPaint 模块的编辑器页面由 `@fickit/transportpaint` 包提供，作为约定：`dev`/`build` 不会自动复制页面，首次使用或升级该包后需手动执行一次 `pnpm run copy:transportpaint`（复制到 `public/transportpaint`，该目录已被 gitignore）
- src/models 定义接口传输的数据结构（目录结构与后端 FCloud3.App/Controllers 大致保持一致，应 ls/dir 确认）
- src/pages 所有页面（目录结构同上，应 ls/dir 确认）
    - 怎么注册路由：参考 src\pages\Diff\routes 目录的内容
- src\utils\com\api.ts 定义所有的 api 调用代码，是一个对象，其对象结构和 Controllers 保持一致，且返回值通过 as + src/models 中定义的类型确定
    - 如果需要为其添加请求，先读取 src\utils\com\httpClient.ts，了解 request 函数用法
- import { injectApi, injectPop } from '@/provides';
    - 在页面中使用 const api = injectApi() 获取上述的 api 对象，进行数据交互
    - 在页面中使用 const pop = injectPop() 获取“信息显示”组件的引用
        - pop.value.show("不能提交空评论", "failed"); "success"|"failed"|"warning"|"info"
- 包管理器应该使用 pnpm@11，如果本地没有 pnpm 或版本不对，从 npmmirror.com 安装指定版本的 pnpm

### 构建前端

当用户要求构建前端，运行 `node FCloud3.AppFront\buildFront.mjs`

## TransportPaint（FicKit 涂装设计器）初始化

TransportPaint 页面与素材不进 git（由 npm 包物化），克隆仓库或更新相关包后需要执行以下初始化：

1. **素材物化**（`FCloud3.AppFront/tp-assets` 目录）：
    - `pnpm install` 安装声明的素材包（`@fickit/tp-sync` + `@fickit/tp-all` 或按需的 `@fickit/tp-*`）
    - `pnpm sync:tp` 把素材物化到 `FCloud3.App/Assets/FicKit/TransportPaint`（目标由该目录 package.json 的 `fickitTransportPaint.dataPath` 指定；增量物化，不会删除多余文件）
2. **前端页面物化**（`FCloud3.AppFront/FCloud3Front` 目录）：
    - `pnpm install` 安装 `@fickit/transportpaint`
    - `pnpm copy:transportpaint` 把包内 5 个 html 页面 + tp-boot.js 复制到 `public/transportpaint`（该目录已 gitignore；若因新发布版本被 pnpm 供应链策略 minimumReleaseAge 拦截，可直接运行 `node node_modules/@fickit/transportpaint/scripts/copy-pages.js public/transportpaint`，效果相同）
3. **后端**：appsettings 的 `FicKit:TransportPaint` 节配置 `DataPath`（可变数据，启动时自动建库）与 `AssetsPath`（上一步物化的素材目录），缺少配置则模块不启用

宿主包装页为 `src/pages/FicKit/TransportPaint.vue`，与 iframe 内页面的 postMessage 通信约定（身份下发 fickit:auth、登录 fickit:login、跳转 fickit:nav）详见 npm 包 `@fickit/transportpaint` 的 README

## 从 upstream 同步

如果用户要求“从 upstream 同步”：
- 检查当前是否在非 master 分支
- 检查当前是否有名为 upstream 的 git 远程，如果没有则创建它：https://gitee.com/au114514/fcloud3
- 检查当前是否有名为 up-master 的 git 分支，如果没有则创建它，跟踪 upstream 的 master 分支
- 对 up-master 运行一次 pull
- 把 up-master 分支 merge 到当前分支
- 如果出现意外情况，例如当前 origin 和 upstream 的 url 一样，或者当前在 master 分支，则不做任何操作，除非用户进一步指示
- 如果遇到冲突，手动解决（关于逻辑的冲突尽量 upstream 优先、关于样式冲突的尽量本地优先）并告知用户有哪些改动丢失，询问需不需要补回来
- 如果没有冲突，则合并完成后 push 当前分支
- push 完分支后，进入 FCloud3.AppFront 目录，运行 `node buildFront.mjs`

### 注意事项

- 除非迫不得已，否则不得使用 any 和 as，使用后必须向用户报告
- 改完后通过 `npm run type-check` 验证类型检查是否通过