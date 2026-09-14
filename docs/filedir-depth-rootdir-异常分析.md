# FileDir 冗余字段（Depth / RootDir）异常问题分析

## 问题现象

一些顶级目录（RootDir 为自身）被移动到其他目录内后，其冗余字段未能正确更新：

- `ParentDir` 正确（树状结构无误）
- `Depth` / `RootDir` 停留在移动前的旧值（如 Depth=0、RootDir=自身）
- 可通过 `fileDirService.ManualFixInfoForAll` 修复

## 背景：三个字段的含义

`FCloud3.Entities/Files/FileDir.cs`：

| 字段 | 含义 |
| --- | --- |
| `ParentDir` | 父目录 Id，`0` 表示顶级目录。目录树的唯一权威结构 |
| `RootDir` | 所属顶级目录的 Id（冗余加速字段），顶级目录为自身 Id |
| `Depth` | 目录深度（冗余加速 + 业务约束），顶级目录为 0，`InfoCheck` 限制最大 10 |

## 正常移动流程

`FileDirService.MoveDirsIn`（`FCloud3.Services/Files/FileDirService.cs:384-399`）：

1. 直接修改被移动目录的 `Depth`/`ParentDir`/`RootDir`，经 `TryUpdateParentForRange` → `UpdateRange` 存库（同时刷新 `Updated`）
2. 调用 `FileDirRepo.UpdateDescendantsInfoFor` 递归修正所有子孙的 `Depth`/`RootDir`

## 问题根源：缓存增量同步漏行

第 2 步的修正计算（`FCloud3.Repos/Files/FileDirRepo.cs:173-228`）**不查数据库**，而是通过 `CachedItemsByIds` / `CachedItemsByPred` 从 `RepoBaseCache` 的**进程级静态缓存** `CacheDict` 取数。

缓存能否反映第 1 步刚写入的值，取决于 `SynchronizeDictIfNecessary`（`FCloud3.Repos/RepoBaseCache.cs`）的两道**严格大于**门槛：

- 同步门槛：`lastUpdateInDb > latestUpdatedInDict`（LastUpdate 表时间 > 缓存字典中所有条目 `Updated` 的最大值）
- 行过滤：`Existing.Where(x => x.Updated > latestUpdatedInDict)`

`latestUpdatedInDict` 是从静态共享字典的**内容**反推出的水位，而非"上次同步时刻"的记录。只要某行的新 `Updated ≤` 该水位，它就永远不会被重新拉取。

### 可行触发场景

1. **相同时间戳**：`UpdateRange` 使用 `DateTime.Now`，Windows 上分辨率约 15.6ms；SqlServer `datetime` 列为 1/300 秒精度（且会向上舍入）。两次写入落在同一时间刻度时，后一次写入对缓存不可见。快速连续移动目录、批量操作时容易踩中。
2. **并发请求交错**：请求 A 移动目录（事务未提交），请求 B 此时写入并同步缓存，水位被抬到 B 的时间戳 t2；A 提交后自己重新同步时门槛 `t2 > t2` 不成立 → 跳过 → A 刚移动的目录在缓存里仍是旧状态。
3. **时钟回拨**（NTP 校时等）：之后一段时间内所有写入的 `Updated` 都小于水位，全部不可见。

`CacheModelBase.Updated` 上的 TODO 注释已承认此脆弱性："数据库的 Updated 字段必须每次更新数据都设为当时时间，不能不设，否则会造成缓存不同步"。

## 缓存过期后如何演变成异常

`UpdateDescendantsInfoFor` 私有方法拿到过期的 master 缓存条目后有两种走向：

- **旧状态自洽**（ParentDir=0、RootDir=自身、Depth=0，即移动前的顶级目录状态）：`FileDirRepo.cs:185` 的修正分支不触发；`setChildrenDepth` 用旧的 `Depth=0`/`RootDir=自身` 计算子代，发现子代"已经和算出来的一样"→ 不产生任何变更 → **整棵子树的 Depth/RootDir 停留在移动前的旧树上**。
- **旧状态不自洽**（缓存里 ParentDir=0 但 RootDir≠自身，例如该目录此前已有异常）：修正分支生成"RootDir=自身、Depth=0"的变更；公开方法（`FileDirRepo.cs:160-169`）通过 `GetRangeByIds` 拿到**同一 DbContext 正在追踪的同一个实体实例**，把旧值覆盖掉 `MoveDirsIn` 刚写入的正确值后 `UpdateRange` 存库 → **被移动目录自身直接变成 RootDir=自身、Depth=0、ParentDir=新父级**，与观察到的异常形态吻合。

### 放大因素

- **异常传播**：`MoveDirsIn` 中 `setDepth`/`setRoot` 取自目标目录 `dist` 的当前值（`FileDirService.cs:384-385`），不校验其正确性。某目录数据损坏后，之后移入它下面的目录会继承错误值。
- **修复工具也依赖该缓存**：`ManualFixInfoForAll` 走同一条 `UpdateDescendantsInfoFor` 路径，若运行时缓存恰好过期，它也可能算错甚至写错。

### 测试覆盖缺口

现有测试（`FCloud3.Repos.Test/Files/FileDirRepoTest.cs:160-217`）只覆盖单线程、且手动 bump `Updated` 的 happy path，覆盖不到上述时序/并发场景，因此单测全绿但生产会出异常。

## 修复方向建议

1. `UpdateDescendantsInfoFor` 的 master 数据（及其子孙）改为直接查数据库，或对涉及的 id 强制刷新缓存条目后再计算，不依赖可能过期的共享缓存。 **（已实施）**
2. 缓存水位改为记录"上次同步时的 LU 表值"（存为静态字段），而不是用缓存内容的最大 `Updated` 反推——后者在等值时间戳下必然漏行。 **（已实施）**
3. `MoveDirsIn` 中对 `dist.Depth`/`dist.RootDir` 做 sanity check，阻断异常传播。 **（已实施）**

## 已实施的修复

修复方向 1：`UpdateDescendantsInfoFor` 私有方法（`FCloud3.Repos/Files/FileDirRepo.cs`）的计算数据源由静态缓存改为直接查数据库：

- master 数据：`CachedItemsByIds(masters)` → `ConvertToCacheModel(Existing.Where(x => masters.Contains(x.Id)))`
- 子孙查找：`CachedItemsByPred(x => x.ParentDir == dir.Id)` → `ConvertToCacheModel(Existing.Where(x => x.ParentDir == dir.Id))`

由于 `MoveDirsIn` 在调用本方法前已 `SaveChanges`，数据库中即为刚写入的最新移动结果，计算不再受缓存滞后影响。已验证：`FileDirRepoTest` 全部 27 个测试通过，解决方案编译无错误。

修复方向 2：`RepoBaseCache`（`FCloud3.Repos/RepoBaseCache.cs`）的增量同步水位由"缓存内容的最大 `Updated`"（`LatestUpdatedInDict` 属性）改为静态字段 `LastSyncWatermark`，记录上次同步时从 LastUpdate 表读到的值：

- 同步门槛：`lastUpdateInDb > LastSyncWatermark`（语义不变，但水位不再被并发写入的行抬高）
- 行过滤 / 删除行过滤：`Updated > watermark`（首次同步即水位为 default 时为 `>=`，全量拉取）
- 每次成功同步后将水位更新为本次读到的 LU 表值；`ClearCache` 同时重置水位（保证测试重置之处的全量重同步行为不变）

原机制的关键缺陷：同步拉取是无上界的（`Updated > 旧水位` 的所有行），并发下字典会含有晚于"上次同步决策时点"写入的行，用其最大 `Updated` 反推的水位随之被抬高，若此后的写入时间戳不超过这个被抬高的水位（等值时间戳），同步门槛永远跳过 → 该行永远漏同步。新机制下水位只反映"上次同步时的 LU 表值"，不会被缓存内容污染。

已验证：`FCloud3.Repos.Test` 全部 88 个测试通过（含 `RepoBaseCacheTest` 对同步次数/拉取行数的精确断言），`FCloud3.Services.Test` 全部 85 个测试通过（含 `AuthGrantServiceTest` 的同步计数断言），解决方案编译无错误。

修复方向 3：`FileDirService.MoveDirsIn`（`FCloud3.Services/Files/FileDirService.cs`）中，被移动目录的 `setDepth`/`setRoot` 不再直接沿用目标目录 `dist` 存储的 `Depth`/`RootDir`，而是先通过 `GetChainItemsById` 溯源目标目录的实际目录链：

- 若 `dist.Depth != 链长-1` 或 `dist.RootDir != 链首Id`，说明目标目录本身已是异常数据，中止移动并提示"目标目录数据异常，请联系管理员修复后重试"，避免异常传播给被移动目录及其所有子孙
- 校验通过时使用链上算出的值（`链长` 与 `链首Id`），而非 `dist` 存储的冗余字段

已验证：解决方案编译无错误，`FCloud3.Services.Test` 85 个、`FCloud3.Repos.Test` 88 个测试全部通过。

### 残余限制的修复：单调时间戳（问题 1+3，已实施）

新增 `MonotonicClock`（`FCloud3.Repos/Etc/MonotonicClock.cs`）：进程内单调递增的时钟，`Now()` 返回 `max(DateTime.Now, 上次发号 + 1 tick)`（`Interlocked` CAS 发号保证并发下严格递增）。`RepoBase` 中全部 12 处写入时间戳生成点（`time ?? DateTime.Now`，覆盖 Add/Update/UpdateRange/UpdateTime/Remove 系列）统一改为 `time ?? MonotonicClock.Now()`。

由此保证：同一时钟刻度内的连续写入、系统时钟回拨期间的写入，其 `Updated` 仍然严格递增，修复方向 2 的严格大于门槛在单进程假设下（静态缓存字典本身已假设单进程）不再有漏行窗口。时间戳最多领先真实时钟几个 tick（几百纳秒），无实际影响。

已验证：解决方案编译无错误，全部测试套件通过（Repos.Test 88、Services.Test 85、Diff.Test 93、WikiPreprocessor.Test 282、Sso.Test 27）。

### 残余限制

- **并发事务交错**：若请求 A 的行在请求 B 同步拉取之后才提交，且 A 的写入时间戳小于当前水位，A 的行会被漏掉。彻底修复需要写入后直接使自身写入的缓存条目失效/更新（该机制曾在 fa1afdd 中移除，涉及基类签名与事务提交时序，改动面大、风险高，暂不修复；触发窗口很窄，且修复方向 1 已使最关键的修正计算不依赖缓存）。
