# shared_parts/ — 共享部件素材（独立小图）

所有模板共用的部件独立小图目录。小图要求：透明底、只含部件本身（如单个轮子、单个后视镜、单个车顶设备），尺寸任意（渲染时按标定锚点的 w/h 缩放）。

## 部件类型注册表（types.json）

`shared_parts/types.json` 是全局部件类型注册表，**按「交通工具类别」分组**（如 `bus` 公交、`airplane` 飞机），结构：

```json
{ "categories": [
  { "id": "bus", "name": "公交", "types": [ { "id": "wheels", "name": "车轮", "color": "#FF0000", ... } ] },
  { "id": "airplane", "name": "飞机", "types": [ ... ] }
] }
```

- **类别隔离色号空间**：色号冲突只在同类别内校验（后端 409），不同交通工具可用各自色号互不干扰——飞机类别内可自由用橙色/绿色做机翼/发动机，不受公交 7 色限制；
- **模板组声明类别**：`templates/config.json` 组条目带 `vehicle: "airplane"`（缺省视为 `bus`），设计器/标定工具按类别加载类型与色号表；
- **类型可增改删**（管理端「部件类型」面板 / `/api/admin/types`）：名称随意改、色号可改、可新增自定义类型（kind 默认 `shared`，走通用「共享小图 + 标定锚点」渲染）；新增类型可**手动指定 ID**（可选，不填自动生成）；
- 内置 6 类（轮/镜/顶/头/尾/门）不可删除；不同类别可有同名同色类型（如公交与飞机的 fronts/roof 各归各的类别）。

## 目录约定

```
shared_parts/
├── wheels/     # 轮子小图，如 wheel_1.png（单个轮子）
├── mirrors/    # 后视镜小图，如 mirror_1.png
├── roof/       # 车顶设备小图，如 roof_1.png
├── fronts/     # （预留）车头 side 小图
├── backs/      # （预留）车尾 side 小图
└── doors/      # （预留）车门 side 小图
```

## 如何在 parts/config.json 中启用共享部件

在 `templates/<folder>/parts/config.json` 的对应分组里把条目标记为 `shared: true`，`file` 相对 `shared_parts/`：

```json
{
  "wheels": [
    { "id": "wheel_shared_1", "name": "共享轮1", "file": "wheels/wheel_1.png", "shared": true, "type": "wheel" }
  ],
  "mirrors": [
    { "id": "mirror_shared_1", "name": "共享镜1", "file": "mirrors/mirror_1.png", "shared": true, "type": "mirror", "colorable": true }
  ],
  "roof": [
    { "id": "roof_shared_1", "name": "共享顶1", "file": "roof/roof_1.png", "shared": true, "type": "roof", "colorable": true }
  ],
  "fronts": [
    { "id": "front_shared_1", "name": "共享车头1", "detail": "fronts/front_1_detail.png", "side": "fronts/front_1_side.png", "shared": true, "colorable": true }
  ],
  "backs": [
    { "id": "back_shared_1", "name": "共享车尾1", "detail": "backs/back_1_detail.png", "side": "backs/back_1_side.png", "shared": true, "colorable": true }
  ]
}
```

- `shared: true` → 用「共享小图 + 标定锚点」绘制；
- 缺省 / 旧式条目（无 `shared` 字段，`file` 相对 `parts/<view>/`）→ 走旧逻辑整画布大图，完全兼容旧模板；
- `type` 可选（`wheel|mirror|roof|front|back`，单复数均可），缺省用所在分组名；锚点键固定为分组名：`wheels` / `mirrors` / `roof` / `fronts` / `backs`；
- 共享的 fronts/backs 条目：`side` 走共享小图 + 锚点（画在左右视图），`detail` 仍按视图大图加载（front/back 视图整面替换用）。

## 标定色号表（前端识别用，容差 ±15）

| 色号 | 部件 | 适用视图 |
| --- | --- | --- |
| `#FF0000` 纯红 | 前轮 | left / right |
| `#00FF00` 纯绿 | 后轮 | left / right |
| `#0000FF` 纯蓝 | 后视镜 | left / right（也可 front） |
| `#FFFF00` 纯黄 | 车顶设备 | left / right / front / back |
| `#FF00FF` 洋红 | 车头 side | left / right（也可 front） |
| `#00FFFF` 青色 | 车尾 side | left / right（也可 back） |

- 标定图命名：`templates/<folder>/calib_<view>.png`（如 `templates/template1/calib_left.png`），与对应视图同尺寸；
- 图上用纯色块标出部件位置即可，底可为透明或白色（识别时忽略背景）；
- 同一颜色可有多个色块（如两个后视镜、多个轮子），每个色块识别为一个锚点。

## 锚点文件格式（templates/<folder>/calib.json）

由「标定工具」（template-generator.html）自动生成/更新，也可手工编辑：

```json
{
  "left": {
    "wheels":  [ { "x": 1250, "y": 2420, "w": 760, "h": 760, "color": "red" } ],
    "mirrors": [ { "x": 240,  "y": 600,  "w": 220, "h": 160, "color": "blue" } ],
    "roof":    [ { "x": 5200, "y": 420,  "w": 900, "h": 300, "color": "yellow" } ]
  },
  "front": {
    "roof": [ { "x": 3000, "y": 900, "w": 2400, "h": 500, "color": "yellow" } ]
  }
}
```

- 键：视图名 → 部件类型（`wheels`/`mirrors`/`roof`）→ 锚点数组；
- 每个锚点：`(x, y)` = 中心坐标，`w/h` = 显示尺寸（色块外接矩形）；
- `color` 仅用于标定工具预览显示，渲染不依赖；
- right 视图：优先读 right 自己的锚点，无则自动镜像 left（中心翻转 `x' = 画布宽 - x`），所以可只标 left；
- 共享条目若找不到锚点 → 该部件不绘制（不报错），其余照常。

## 与「模板版本体系」的关系

- `templates/config.json` 支持「组（group）→ 版本（variant）」两级；旧格式条目（直接 `folder`/`views`）自动视为单版本组；
- 每个版本有独立目录（`folder`），各自持有 `views`、`parts/config.json`、`calib.json`；
- **roof / doors 为版本专属**：每个版本的 parts/config.json 只列出该版本可用的车顶/车门条目，切换版本即切换可选款式，天然隔离；
- **wheels / mirrors 保持共享**（`shared: true` + 标定锚点），跨版本通用；
- **fronts / backs 可共享也可版本专属**，按各版本 parts/config.json 实际配置决定。

## 标定工具入口

浏览器打开 `template-generator.html`（设计器同端口，如 `http://localhost:8080/template-generator.html`）：
1. 选模板 + 视图；
2. 上传 `calib_<view>.png` 标定图；
3. 点「识别色块」→ 自动列出锚点（可预览框、可删除多余项）；
4. 点「保存标定」（需 admin 登录）→ 写入 `templates/<folder>/calib.json`。

保存接口：`POST /api/admin/templates/:id/calibration`，body `{ view, anchors }`（admin 权限，文件系统存储，不涉及数据库）。

## 无 mask 模式（涂装蒙版自动生成）

视图可以不提供 `mask.png`（上传向导里蒙版为可选）。缺 mask 时前端进入「无 mask 模式」：从该视图 `detail.png` 的**纯白色像素**（R/G/B 均 ≥240 且 alpha>0）自动生成涂装蒙版，作为 `destination-in` 裁剪区域。

**detail 素材规范（无 mask 模式下）**：

- 车身/涂装区必须填**纯白（255,255,255 附近）**——该区域会被涂装覆盖；
- 非涂装区（玻璃、车灯、彩绘线条等）用**其他颜色或透明**——不会被涂装覆盖，且会以 detail 细节层叠加在涂装之上；
- 建议与部件改色（白像素→目标色）同思路：白色 = 可涂/可换色区域。

有 `mask.png` 的旧视图完全走原逻辑，不受影响；生成结果按源图缓存，不重复扫描。
