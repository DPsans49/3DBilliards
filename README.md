# 3DBilliards

基于 Unity 的 三维台球游戏（计算机图形学大实验用）。场景与球桌在运行时生成，支持双人本地轮流、简化中八规则、击球点加塞、回放和昼夜变化。

**当前版本：v1.0.1**

## 运行环境

- Unity 6000.0.22f1，内置渲染管线（Built-in Render Pipeline）
- Windows 10/11，键鼠

### 在编辑器中运行

1. 用 Unity Hub 添加并打开工程目录 `D:\3DBilliards`。
2. 打开 `Assets/Scenes/SampleScene.unity`。
3. 点 Play。

### 打包

Unity 菜单 `Billiards > Build Windows`，输出 `Build/3DBilliards.exe`。打包脚本见 `Assets/Editor/BuildGame.cs`，会把 `Standard`、`Sprites/Default` 加入 Always Included Shaders，并检查球 shader 是否可加载。

### 从仓库克隆后

因为仓库不提交 `*.csproj`、`*.sln`、`Library/`、`Build/`。clone 后先用 Unity 打开一次工程，生成 csproj 并导入 Library 与包依赖；`.meta` 已随仓库提交。

## 操作方式

| 操作                   | 按键 / 鼠标                                                       |
| ---------------------- | ----------------------------------------------------------------- |
| 转动视角、调整击球方向 | 按住鼠标右键左右拖动                                              |
| 显示瞄准线             | 按住鼠标右键                                                      |
| 蓄力 / 击球            | 按住鼠标左键蓄力，松开击球                                        |
| 选择击球点（加塞）     | 在右下圆盘内按住左键拖动红点                                      |
| 自由球摆放             | 移动鼠标选位，左键放置                                            |
| 暂停 / 继续            | Esc                                                               |
| 自由观察模式           | Tab 进入 / 退出；WASD 平移，空格上升，左 Ctrl 下降，左 Shift 加速 |
| 回放                   | 对局结束后按 P；回放中按 P 或 Esc 退出                            |
| 重新开始               | 对局结束或回放中按 R                                              |

主菜单提供“开始游戏 / 设置 / 教程 / 退出”。设置页可调转向灵敏度、自由飞行速度、固定时间、跟随系统时间、时间流速、月光与路灯强度、云量、太阳与环境光亮度，并可选择是否记住设置。

## 对局规则

- 双人本地轮流（热座）。
- 开球：未进球时至少 4 颗球碰库，否则犯规；开球进球则继续，局面仍开放。
- 开放局面：首次合法进球确定分组——全色 1–7 或花色 9–15。
- 定组后必须先碰己方球；打进己方球继续，打进对方球犯规。
- 犯规判定：白球落袋、白球没碰到任何球、先碰不该碰的球、无进球且无球碰库。犯规后对手获得自由球并换手。
- 清完己方组后可打黑 8：合法进黑 8 获胜，犯规进黑 8 判负。
- 对局结束按 P 回放本局，按 R 重开。

## 目录结构

```text
Assets/
├─ InputSystem_Actions.inputactions
├─ Editor/
│  └─ BuildGame.cs             打包入口
├─ Scenes/
│  └─ SampleScene.unity        空场景，内容运行时生成
├─ Scripts/
│  ├─ TableBuilder.cs          入口：先建场景，再建球桌与 16 颗球
│  ├─ BallMotion.cs            单球运动、摩擦、库边/袋口判定
│  ├─ BilliardPhysics.cs       球-球碰撞求解
│  ├─ MatchController.cs       分组、犯规、轮换、胜负
│  ├─ CueController.cs         瞄准、蓄力、球杆、自由球
│  ├─ CameraRig.cs             跟拍、观察模式、回放相机
│  ├─ HudUI.cs                 分组球带、力度条、击球点面板、提示
│  ├─ MainMenuUI.cs            主菜单、设置、教程、暂停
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
│     └─ ProcTexture.cs        程序化纹理（砖、地面、水面法线）
├─ Resources/
│  ├─ Shaders/                 IslandTerrain / Sea / DuskSky / BilliardBall
│  ├─ Font/MiSans-Bold.ttf     中文字体
│  └─ images/Balls/            球号图集
├─ Packages/
└─ ProjectSettings/
```

## 技术要点

- **运行时生成场景**：`SceneBuilder.Build()` 依次调用岛体、观景台、栏杆、海面、造景、凉亭、植被、码头 8 个 Builder；`SceneUtil` 统一 primitive 的命名、父级、材质和 Collider 清理。
- **程序化地形**：岛体是一张 160 段的环形网格，高度由平台、断崖、海底三段函数生成；`IslandTerrain.shader` 按坡度和高度混合沙/岩纹理，湿沙带跟随 `SeaBuilder.Level`。
- **程序化网格与纹理**：场景物件由 `MeshFactory`（Disc / Annulus / Lathe / LatheArc / Tube）和 `ProcTexture`（StoneTiles / Ground / WaveNormal）生成，不依赖外部模型；唯一的外部贴图是球号图集。
- **自定义 shader**：海面用两层滚动法线 + 菲涅尔 + 太阳光路 + 近岸浅色；天空盒 `DuskSky` 与 `TimeOfDay` 同步太阳方向和颜色；台球用 `BilliardBall` 绘制花色条带和号码图集。
- **台球物理**：不使用 Unity 的 Rigidbody / Collider。`BallMotion` 在 FixedUpdate 里自行积分速度、摩擦和自旋，并处理库边与袋口；`BilliardPhysics` 以执行顺序 50 统一求解球-球碰撞（位置修正 + 动量守恒）。
- **击球**：`CueController` 把蓄力映射为初速度，把击球点偏移映射为角速度，实现高低杆和左右塞。
- **昼夜**：`TimeOfDay` 用关键帧调色板驱动太阳、天空、海面与环境光；夜里点亮 11 盏点光源，阴影关闭以控制开销。
- **输入与 UI**：使用新 Input System；场景里没有 EventSystem，由 `MainMenuUI` 运行时创建；所有 UI 由代码构建，中文字体优先用 `MiSans-Bold.ttf`，缺失时回退系统雅黑；HUD 顶部一行分组球带显示双方剩余组球，文字带黑描边。

## 第三方资源与授权

- **MiSans-Bold.ttf**：小米开源 MiSans 字体，`Assets/Resources/Font/`。
- **球号图集**：自制球号图集，`Assets/Resources/images/Balls/`。
- **Unity 内置资源**：primitive 网格、`Standard` / `Sprites/Default` shader 等，遵循 Unity 许可。

除上述内容外，场景网格、纹理和 shader 均为项目内生成或编写。

## 更新日志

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
