# 3DBilliards

基于 Unity 的 3D 台球游戏（计算机图形学大作业）。场景、球桌与 UI 全部在运行时生成，支持人机对战、本地双人、简化中八规则、击球点加塞、回放和昼夜变化。

**当前版本：v1.1.1**

## v1.1.1 亮点

- 台面升级为 **程序化台布材质**：可无缝平铺的织纹 albedo + normal，近看有细密斜纹、纤维颗粒和轻微布面光泽，中远景保持低对比。
- 台面改用带 **米制 UV** 的专用布面网格，解决内置 Cube 的 0–1 UV 直接把贴图拉满 2.54×1.27 台面的拉伸问题；原 Bed Cube 保留。
- 台布继续使用 `Standard` 材质，不新增 shader；法线贴图按 linear 创建并开启 `_NORMALMAP`，smoothness 压到布面范围。
- **库边统一使用同一块台布材质**，自建库边网格补上米制 UV 与切线。
- 贴图只在 `TableBuilder.BuildMaterials()` 中生成一次，不进入逐帧更新。
- 整理重复实现：人类与 AI 共用击球换算 `ApplyShot()`，台面可用边界收进 `TableLayout.MaxBallX/MaxBallZ`，并删除已失效的 `cushionColor` 字段。
- v1.1.0 的人机对战、模式选择、规则、物理、回放、昼夜和 UI 行为保持不变。

## 运行环境

- Unity 6000.0.22f1，内置渲染管线（Built-in Render Pipeline）
- Windows 10/11，键鼠

### 在编辑器中运行

1. 用 Unity Hub 添加并打开工程目录 `D:\3DBilliards`。
2. 打开 `Assets/Scenes/SampleScene.unity`。
3. 点 Play，进入主菜单。

### 打包

Unity 菜单 `Billiards > Build Windows`，输出 `Build/3DBilliards.exe`。打包脚本见 `Assets/Editor/BuildGame.cs`，会把 `Standard`、`Sprites/Default` 加入 Always Included Shaders，并检查球 shader 是否可加载。

### 从仓库克隆后

仓库不提交 `*.csproj`、`*.sln`、`Library/`、`Build/`。clone 后先用 Unity 打开一次工程，生成 csproj 并导入 Library 与包依赖；`.meta` 已随仓库提交。

命令行编译检查（需要 Unity 先导入过新脚本，或临时把新 `.cs` 加进 `Assembly-CSharp.csproj`）：

```powershell
dotnet build Assembly-CSharp.csproj -v:q -nologo
```

## 游戏模式

### 人机对战

- 玩家 1 是人类，玩家 2 是 AI“台球bot”。
- 开局由人类开球；之后按 `MatchController` 的分组、犯规、轮换、8 号与胜负规则推进。
- AI 回合：
  - 相机进入自由观察模式，可用右键拖动 / WASD / 空格 / 左 Ctrl 观察。
  - 显示 AI 的球杆、瞄准线、幽灵球和右下角击球点红点。
  - 选好击球点后会停留约 1.8 秒再出杆，方便看清 AI 的选择。
  - 玩家不能用鼠标蓄力抢杆；`Tab` 可手动切换观察模式。
- AI 犯规后，人类正常获得自由球；人类犯规后，AI 会自己把白球放到合法位置再击球。

### 本地双人

- 保持原来的热座双人：玩家 1 / 玩家 2 轮流击球。
- AI 完全不参与、不切换观察模式；规则与操作保持原热座双人行为（碰撞法线修复对人机/本地都生效）。

模式选择、暂停恢复、`R` 重开、`P` 回放后都会保留当前模式。

## 操作方式

| 操作 | 按键 / 鼠标 |
| --- | --- |
| 开始游戏 | 主菜单“开始游戏” → 选择人机对战 / 本地双人 |
| 转动视角、调整击球方向 | 按住鼠标右键左右拖动 |
| 显示瞄准线 | 按住鼠标右键 |
| 蓄力 / 击球 | 按住鼠标左键蓄力，松开击球 |
| 选择击球点（加塞） | 在右下圆盘内按住左键拖动红点 |
| 自由球摆放 | 移动鼠标选位，左键放置 |
| 暂停 / 继续 | Esc |
| 自由观察模式 | Tab 进入 / 退出；WASD 平移，空格上升，左 Ctrl 下降，左 Shift 加速 |
| 回放 | 对局结束后按 P；回放中按 P 或 Esc 退出 |
| 重新开始 | 对局结束或回放中按 R（原地复位，不重载场景） |

主菜单提供“开始游戏 / 设置 / 教程 / 退出”。设置页可调转向灵敏度、自由飞行速度、固定时间、跟随系统时间、时间流速、月光与路灯强度、云量、太阳与环境光亮度，并可选择是否记住设置。

## 对局规则

- 双人轮流；本地双人为热座，人机对战为玩家 1 vs 台球bot。
- 开球：未进球时至少 4 颗球碰库，否则犯规；开球进球则继续，局面仍开放。
- 开放局面：首次合法进球确定分组——全色 1–7 或花色 9–15。
- 定组后必须先碰己方球；打进己方球继续，打进对方球犯规。
- 犯规判定：白球落袋、白球没碰到任何球、先碰不该碰的球、无进球且无球碰库。犯规后对手获得自由球并换手。
- 清完己方组后可打黑 8：合法进黑 8 获胜，犯规进黑 8 判负。
- 对局结束按 P 回放本局，按 R 重开；结算界面回主菜单后再“开始游戏”会开新局。

## AI 行为

`BilliardAI` 的职责只有“看局面 + 选球/选袋/选力度 + 让 `CueController` 击球”，除自由球摆白球外，不直接改球的位置或速度。

- **合法目标**：直接调用 `MatchController.IsLegalTarget()`，不复制分组规则。未分组时只能打 1–7 / 9–15；定组后只打己方组；己方清台后才打 8 号。
- **进球搜索**：对每颗合法目标球 × 6 个袋口计算幽灵球位置，过滤切角过薄、白球路线/目标球路线被挡的线路。
- **力度**：按 `BallMotion` 的滑行→滚动摩擦模型估算“目标球刚好能到袋口”的最低力度，同时限制单个物理步的位移不超过碰撞弦长，避免高速穿透目标球。
- **安全球**：没有可靠进球线路时，选最近、线路最干净的目标球直接撞，保证第一碰合法。
- **开球**：需要 AI 开球时瞄准 `TableLayout.FootSpot`，高力度；正常对局仍由人类开球。
- **自由球**：先收集 HeadSpot + 网格候选点，按“能直接进球 / 清晰第一碰 / 不贴库不贴袋”评分，再从评分靠前的候选里随机选一个，避免每次摆在同一处。
- **击球点**：根据目标袋方向给左右塞（`hitOffset.x`）；左右塞只影响撞库后的旋转，不改变出球方向。高/低杆仍由人类在击球点圆盘里使用。
- **节奏**：球全部停稳后才计划；观察 0.25s + 计算 0.55s + 亮出球杆/击球点后停留 1.8s 再出杆；出杆后等所有球停下再决定是否继续。
- **不抢杆**：`CueController.Update()` 最前面处理 AI 分支，AI 回合绕过观察模式隐藏球杆的逻辑，同时跳过人类鼠标输入；回放/暂停/游戏结束时立即释放控制。

## 技术要点

- **运行时生成场景**：`SceneBuilder.Build()` 依次调用岛体、观景台、栏杆、海面、造景、凉亭、植被、码头 8 个 Builder；`SceneUtil` 统一 primitive 的命名、父级、材质和 Collider 清理。
- **程序化地形**：岛体是一张 160 段的环形网格，高度由平台、断崖、海底三段函数生成；`IslandTerrain.shader` 按坡度和高度混合沙/岩纹理，湿沙带跟随 `SeaBuilder.Level`。
- **程序化网格与纹理**：场景物件由 `MeshFactory`（Disc / Annulus / Lathe / LatheArc / Tube）和 `ProcTexture`（StoneTiles / Ground / WaveNormal / Cloth）生成，不依赖外部模型；唯一的外部贴图是球号图集。
- **台布材质**：`ProcTexture.Cloth()` 生成 512×512 的可无缝平铺贴图。albedo 以 `clothColor` 为基调，叠加 2/2 斜纹、经纬向纤维和低频斑驳，平均亮度保持在 1 附近；normal 由同一张高度场差分得到，并用 `Texture2D(..., true)` 按 linear 模式创建。台面由 4 顶点、2 三角形的 `ClothBed` 网格呈现，UV = 台面 x/z ÷ 0.30m，位于 Bed 顶面上方 1mm；材质为 `Standard`，smoothness 0.16，`_BumpScale` 0.45，并显式开启 `_NORMALMAP`。库边复用同一材质，`CushionSegment` 按面朝向生成米制 UV，`ClothUV` 与 `BuildClothBed` 共用 `ClothTile` 常量。
- **自定义 shader**：海面用两层滚动法线 + 菲涅尔 + 太阳光路 + 近岸浅色；天空盒 `DuskSky` 与 `TimeOfDay` 同步太阳方向和颜色；台球用 `BilliardBall` 绘制花色条带和号码图集。
- **台球物理**：不使用 Unity 的 Rigidbody / Collider。`BallMotion` 在 FixedUpdate 里自行积分速度、摩擦和自旋，并处理库边与袋口；`BilliardPhysics` 以执行顺序 50 统一求解球-球碰撞（位置修正 + 动量守恒）。
- **扫掠接触法线**：球-球碰撞不再直接用穿透后的球心连线当法线，而是用相对运动直线与目标球 2R 碰撞圆的“进入交点”求接触法线；只在两球相互接近时使用。这样高速切球不会因为一个物理步的穿透把目标球带偏。
- **击球**：`CueController` 把蓄力映射为初速度，把击球点偏移映射为角速度，实现高低杆和左右塞；人类松手和 AI 出杆都调用同一个 `ApplyShot()`，不再各写一份。
- **昼夜**：`TimeOfDay` 用关键帧调色板驱动太阳、天空、海面与环境光；夜里点亮 11 盏点光源，阴影关闭以控制开销。
- **输入与 UI**：使用新 Input System；场景里没有 EventSystem，由 `MainMenuUI` 运行时创建；所有 UI 由代码构建，中文字体优先用 `MiSans-Bold.ttf`，缺失时回退系统雅黑；HUD 顶部一行分组球带显示双方剩余组球，文字带黑描边。
- **共用查询**：`BallMotion.FindAll()` / `FindCue()` / `AnyMoving()` 统一球数组、白球查找和“是否有球在动”的阈值；`MatchController.IsLegalTarget()` / `PlayerName()` 统一合法目标与玩家显示名；`CueController.IsFreeSpot()` 统一自由球摆放校验；`TableLayout.MaxBallX/MaxBallZ` 统一球心可到达的台面边界。各控制器不再各写一份。

### 脚本执行顺序

| 顺序 | 脚本 | 职责 |
| --- | --- | --- |
| 0 | `BallMotion` | 单球积分、摩擦、自旋、库边/袋口 |
| 50 | `BilliardPhysics` | 球-球碰撞求解 |
| 60 | `CueController` | 人类瞄准/蓄力/击球，AI 球杆接口 |
| 70 | `MatchController` | 分组、犯规、轮换、8 号、胜负、合法目标 |
| 75 | `BilliardAI` | AI 状态机、选球/选袋/力度/左右塞 |
| 80 | `CameraRig` | 跟拍、观察模式、回放相机 |
| 90 | `ReplaySystem` | 逐帧记录与回放 |
| 200 | `MainMenuUI` | 主菜单、模式选择、设置、教程、暂停 |

`HudUI` 使用默认顺序，球带刷新放在 `LateUpdate`，保证读到本帧 `MatchController` 结算后的状态。

## 目录结构

```text
Assets/
├─ InputSystem_Actions.inputactions
├─ Editor/
│  └─ BuildGame.cs             打包入口
├─ Scenes/
│  └─ SampleScene.unity        空场景，内容运行时生成
├─ Scripts/
│  ├─ TableBuilder.cs          入口：先建场景，再建球桌、台布与 16 颗球
│  ├─ BallMotion.cs            单球运动、摩擦、库边/袋口；共用球查询
│  ├─ BilliardPhysics.cs       球-球碰撞求解、扫掠接触法线
│  ├─ BilliardAI.cs            人机对战 AI
│  ├─ MatchController.cs       分组、犯规、轮换、胜负、合法目标
│  ├─ CueController.cs         瞄准、蓄力、球杆、自由球、AI 接口
│  ├─ CameraRig.cs             跟拍、观察模式、回放相机
│  ├─ HudUI.cs                 分组球带、力度条、击球点面板、提示
│  ├─ MainMenuUI.cs            主菜单、模式选择、设置、教程、暂停
│  ├─ ReplaySystem.cs          逐帧记录与回放
│  ├─ TimeOfDay.cs             昼夜、太阳/月亮、路灯与环境光
│  └─ Scene/
│     ├─ SceneBuilder.cs       按固定顺序调用 8 个 Builder
│     ├─ SceneUtil.cs          Group / Primitive / Standard 的共用封装
│     ├─ IslandBuilder.cs      岛体地形、台阶、岩柱、乱石
│     ├─ DeckBuilder.cs        观景台
│     ├─ BalustradeBuilder.cs  栏杆与立柱
│     ├─ SeaBuilder.cs         海面
│     ├─ PropsBuilder.cs       棕榈、路灯
│     ├─ PavilionBuilder.cs    凉亭
│     ├─ NatureBuilder.cs      灌木、岸边礁石
│     ├─ PierBuilder.cs        木码头
│     ├─ MeshFactory.cs        程序化网格（圆盘/圆环/旋转体/圆筒）
│     └─ ProcTexture.cs        程序化纹理（砖、地面、水面法线、台布）
├─ Resources/
│  ├─ Shaders/                 IslandTerrain / Sea / DuskSky / BilliardBall
│  ├─ Font/MiSans-Bold.ttf     中文字体
│  └─ images/Balls/            球号图集
├─ Packages/
└─ ProjectSettings/
```

## 第三方资源与授权

- **MiSans-Bold.ttf**：小米开源 MiSans 字体，`Assets/Resources/Font/`。
- **球号图集**：自制球号图集，`Assets/Resources/images/Balls/`。
- **Unity 内置资源**：primitive 网格、`Standard` / `Sprites/Default` shader 等，遵循 Unity 许可。

除上述内容外，场景网格、纹理和 shader 均为项目内生成或编写。

## 更新日志

### v1.1.1

**新增**

- `ProcTexture.Cloth()`：生成可无缝平铺的台布 albedo + normal 贴图；2/2 斜纹、沿经纬方向拉长的纤维、低频斑驳和细颗粒共同构成织纹，normal 由同一高度场差分而来。
- 台面新增 `ClothBed` 布面网格：局部 y = +0.001m，4 顶点 / 2 三角形，UV 按米制生成，保留原 `Bed` Cube 作为台面侧面。
- 库边网格补上按面朝向生成的米制 UV 与 `RecalculateTangents()`，和台面共用同一块台布材质。

**调整**

- 台面材质从纯色 `Standard` 改为带 albedo / normal 的 `Standard`：smoothness 0.16，`_BumpScale` 0.45，显式开启 `_NORMALMAP`；台布贴图和材质只生成一次。
- 贴图尺寸 512，`ClothTile = 0.30m`，`normalStrength = 0.75`，albedo 平均色保持在原 `clothColor` 附近。
- 库边与台面使用同一材质后不再单独着色；删除不再使用的 `cushionColor` 字段，台布颜色统一由 `clothColor` 驱动。
- 整理重复实现：人类松手和 AI `AiShoot()` 共用 `CueController.ApplyShot()`；球心可到达边界统一到 `TableLayout.MaxBallX/MaxBallZ`。

**修复**

- 修复台面直接使用内置 Cube 的 0–1 UV 铺 2.54×1.27 贴图时明显拉伸的问题。

### v1.1.0

**新增**

- 开始游戏增加模式选择：人机对战 / 本地双人 / 返回主菜单。
- 新增 `BilliardAI`：幽灵球选球/选袋、力度估算、安全球、开球、自由球摆放、左右塞。
- 人机模式 AI 回合进入观察模式，显示球杆、瞄准线、幽灵球和击球点红点；选好击球点后停留约 1.8 秒再出杆。
- AI 自由球自动摆位；AI 犯规后人类正常获得自由球。
- 人机模式显示名改为“玩家 / 台球bot”；8 号结算改为“恭喜xxx获胜”。
- AI 自由球从前 5 个候选点中随机选择，避免每次摆在同一处。

**调整**

- AI 进球搜索改为 `dot >= 0.5` 的切角限制、`2R + 1.5mm` 的路线余量、按滑行/滚动摩擦估算力度，并限制单步穿透。
- 人机模式、本地双人模式、暂停恢复、`R` 重开、`P` 回放后均保留当前模式。
- 球查找、运动判断、合法目标、自由球校验、玩家显示名统一到共用入口，删除重复实现与未使用的击球点圆盘贴图代码。

**修复**

- 修复 `BilliardPhysics` 用穿透后球心连线当碰撞法线，导致切球方向偏移、AI 进球率低的问题。
- 修复结算界面按 Esc 回主菜单后再“开始游戏”仍停留在上一局结算界面的问题。

### v1.0.1

**新增**

- HUD 顶部居中一行分组球带：左右两侧分别显示玩家 1 / 玩家 2 的剩余组球，当前玩家一侧高亮。
- 8 号球在本组清完后显示在靠玩家名的一侧；未分组时球带隐藏。
- 球带号码改用 `Assets/Resources/images/Balls/BallNumbers-1.png` 图集，和 3D 球共用同一套号码；花色球为白底 + 中间彩色横带。
- HUD 与主菜单的浅色文字统一加黑色描边。
- 新增 `TableBuilder.BallNumberCell()`，3D 球与 HUD 共用 4×4 号码格映射。

**调整**

- HUD 的比赛事件与操作提示合并到球带下方一行显示；分组前会临时提示当前击球玩家。
- 移除左上角玩家/消息文本，轮到谁和分组信息改由球带展示。
- `R` 重开改为原地复位：只恢复 16 颗球和比赛/球杆/回放状态，不再重载场景，避免程序化场景重建造成的卡顿。
- 进入回放时清空上一局的比赛事件 hint，只显示回放操作提示。

**修复**

- 修复回放中按 Esc 退出后，再按 Esc 无法打开暂停菜单的问题。
- 修复 `R` 重开后主菜单/暂停 UI 丢失、Esc 无响应的问题。
