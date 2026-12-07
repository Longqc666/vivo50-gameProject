# 225：熄灯后

2D 横版校园惊悚·潜行解谜游戏（课程项目，Unity / Windows PC，单机离线）。

深夜熄灯后宿舍楼停电，225 宿舍六人全部幸存。玩家操控其中一人，从 225 房间出发，靠搜集线索、躲藏、观察巡逻规律与操作机关，避开鬼怪，打开楼梯间与一楼出口，带所有室友撤离。

## 文档

| 文档 | 说明 |
|---|---|
| [docs/策划案.md](docs/策划案.md) | 完整策划案 V1.0：定位、玩法规则、关卡、UI、数值、状态、架构、测试用例 |
| [docs/分工表.md](docs/分工表.md) | 六人分工：总览、每人简略分工表、里程碑分工、协作约定 |
| [docs/交互接口说明.md](docs/交互接口说明.md) | 成员4 接口契约：四态与提示、背包、任务标记、躲藏、谜题机关、接入示例 |
| [docs/谜题用例表.md](docs/谜题用例表.md) | 主线谜题链、物品/线索配置、23 条用例与 T03/T06/T07/T08/T11 覆盖 |
| [docs/周会记录.md](docs/周会记录.md) | 周会议题与决议、任务看板、行动项、风险 |
| [docs/成员4-交付清单.md](docs/成员4-交付清单.md) | 成员4 交付物、代码结构、测试证据与待联调事项 |
| [docs/测试/成员4-自测记录.md](docs/测试/成员4-自测记录.md) | 46 条 EditMode 用例的环境、结果、失败修复过程与未覆盖项 |
| [docs/成员1-玩家模块说明.md](docs/成员1-玩家模块说明.md) | 成员1 玩家与镜头模块的接口、参数与自测说明 |
| [docs/成员2-鬼怪AI交付说明.md](docs/成员2-鬼怪AI交付说明.md) | 成员2 鬼怪 AI 四态、感知与抓捕判定说明 |
| [docs/成员2-M4鬼怪动画验收.md](docs/成员2-M4鬼怪动画验收.md) | 成员2 正式鬼怪动画接入、脚底对齐与 68 项回归日志 |
| [docs/测试/成员2-鬼怪AI验证记录.md](docs/测试/成员2-鬼怪AI验证记录.md) | 成员2 的 AI 验证步骤与验证结果截图 |
| [docs/流程与集成接口说明.md](docs/流程与集成接口说明.md) | 成员6 契约：`GameState`/`GameManager`、时间缩放归属、检查点、区域出口、`IGameFlowView` |
| [docs/成员6-交付清单.md](docs/成员6-交付清单.md) | 成员6 交付物、代码结构、异常清单、构建与冒烟证据 |
| [docs/测试/成员6-自测记录.md](docs/测试/成员6-自测记录.md) | 成员6 的 41 条 EditMode、构建与 29 项冒烟断言、失败修复过程 |
| [docs/测试/T01-T12-验收汇总.md](docs/测试/T01-T12-验收汇总.md) | T01–T12 当前状态（自动化通过 / 待人工 / 依赖未提交）与问题清单 |
| [docs/素材清单.md](docs/素材清单.md) | 成员5 的音频素材参数配置与使用登记 |
| [docs/资源清单.md](docs/资源清单.md) | 素材来源、授权与修改登记（含两张场景图的 AI 核验表） |
| [docs/角色表现接入说明.md](docs/角色表现接入说明.md) | 角色帧的导入规格、`D225.Characters` 表现模块、场景接入与重建命令 |
| [docs/测试/场景预览/](docs/测试/场景预览/) | 联调场景与正式流程的运行截图（宿舍 / 走廊 / HUD / 结算页） |
| [docs/原件/](docs/原件/) | 策划案 docx 原件存档 |

## 分工速览

| 成员 | 模块 | 负责内容 | 分支 |
|---|---|---|---|
| 练悦 | 玩家与镜头 | 移动/奔跑耐力/碰撞、镜头跟随、操作教学 | `feature/player` |
| 庞延新 | 鬼怪 AI | 巡逻—调查—追逐—返回状态机、视听感知、抓捕判定 | `feature/enemy` |
| 彭靖毅 | 关卡 | 225 宿舍、二楼走廊、楼梯门厅灰盒与碰撞/检查点 | `feature/level` |
| 庞华杰 | 交互与解谜 | 拾取/背包、条件交互、保险丝与门禁谜题（负责人） | `feature/puzzle` |
| 廖浩廷 | UI 与音画 | 菜单/HUD/对话、音效接入、灯光氛围 | `feature/ui` |
| 何奕佳 | 流程与集成 | 状态机、任务状态、场景衔接、检查点、构建回归 | `feature/integration` |

每人计划工作量约 1/6；个人贡献以 Git 提交、资源文件与测试证据核验。详细任务、交付物与验收用例见 [docs/分工表.md](docs/分工表.md)。

## 里程碑

| 阶段 | 目标 | 门槛 |
|---|---|---|
| M1 玩法原型 | 移动、交互、灰盒走廊、基础鬼怪触发 | 可重复完成「探索—躲避—拾取」 |
| M2 功能开发 | 谜题链、HUD、AI 追踪、失败重试 | 主任务可从 225 房间连续推进 |
| M3 整合修改 | 串联三段区域，补对话/音画/检查点 | 不依赖编辑器即可完整试玩 |
| M4 最终验收 | Windows 构建、演示、材料归档 | 可启动、可通关、文档一致 |

## 开发环境

- Unity 2022.3.62f3c1（已建工程并锁定；Product Name `D225`，Company `vivo50`）
- 包依赖：`com.unity.test-framework 1.1.33`、`com.unity.ugui 1.0.0`，其余为内置模块
- C#、Git；键鼠输入；不引入在线账号、云服务或付费插件

## 快速开始

1. 用 Unity Hub 以 **2022.3.62f3c1** 打开仓库根目录（工程根即仓库根）。
2. 生成成员4 的物品配置与可交互物 Prefab：菜单 `D225/生成交互与谜题资源`（生成器已入库，可重复执行）；角色帧用菜单 `D225/角色/生成角色帧资源` 导入并生成帧集，再用 `D225/角色/主角接入正式美术` 把主角 Prefab 的色块占位换成角色帧（七个正式场景共用该 Prefab）。
3. **完整流程**：打开 `Assets/Scenes/Scene_Boot.unity` 按 Play → 主菜单点「开始」→ A 区宿舍 → B 区走廊 → C 区门厅 → 结算。
   构建时启动场景同理（Build Settings 第 0 位是 `Scene_Boot`，其后 A → B → C）。
4. **单区调试**：直接打开 `Scene_A_Dorm` / `Scene_B_Corridor` / `Scene_C_Hall` 按 Play 即可，流程不接管、行为与以前一致；
   联调场景仍是 `Assets/Scenes/D225_Sandbox_Puzzle.unity`（**A / D 移动、Shift 奔跑、E 交互**）。
5. **重新生成流程资源**（界面预制体 / 主菜单场景 / Build Settings）：菜单 `D225/流程/*`，或批处理
   `Unity.exe -batchmode -quit -projectPath . -executeMethod D225.Flow.EditorTools.D225FlowSceneBuilder.BuildAll`。
6. 跑测试：`Window > General > Test Runner > EditMode > Run All`，当前应为 **111/111** 通过
   （成员4 的 48 条 + 成员6 的 53 条 + 角色表现的 10 条）。
7. **构建后冒烟**：`Build/Windows/D225.exe -d225-smoke -logFile Build/smoke.log`，应输出
   `SMOKE PASS`（主菜单→A 区没手电被门拦→拿到手电进 B→暂停→门禁拦截→被抓重试→C→出口结算→主菜单，35 项断言；
   冒烟期间会冻结 B 区鬼怪，保证脚本走位不被真抓捕打断）。
8. 接入交互：玩家挂 `Inventory` 并实现 `IHidableActor`，按 [docs/交互接口说明.md](docs/交互接口说明.md) 第 5 节调用 `IInteractable`；
   任务进度可直接拖 `Assets/Prefabs/Items/D225_QuestController.prefab` 作为场景根。

> 联调场景由菜单 `D225/生成交互联调场景` 生成，背景为 `Assets/Art/Level` 下两张场景图；生成时需关闭其他占用该工程的 Unity 实例。

## 仓库结构

```
Assets/
  Scripts/Core/       成员6：GameState/GameManager、任务状态、检查点、区域出口、构建后冒烟
  Scripts/Flow/       成员6：界面适配（包装 UiRouter）、抓捕→失败流程桥
  Scripts/Player/     成员1：移动/耐力/交互入口/躲藏/噪声/动画
  Scripts/Enemy/      成员2：巡逻—调查—追逐—返回四态、感知、抓捕判定
  Scripts/Interact/   成员4：交互契约、四态交互物、背包、拾取/线索、躲藏点、谜题机关
  Scripts/Quest/      成员4：PuzzleFlag、IQuestLog、任务目标
  Scripts/UI/         成员5：界面路由、HUD、字幕、灯光
  Scripts/Audio/      成员5：AudioManager、SfxDirector
  Scripts/Characters/ 角色表现：帧动画播放器、主角/鬼怪表现组件与帧集编辑器工具
  Scripts/Sandbox/    成员4：联调场景的交互入口、镜头与 HUD（Player 已换用角色帧）
  Editor/D225/        成员3 关卡生成器、成员2 AI 验证工具、成员6 流程装配器
  Data/Items/         物品与线索配置（ItemData）
  Data/Characters/    主角/鬼怪帧集（CharacterFrameSet）
  Prefabs/Items/      可交互物 / 机关 / 任务根 Prefab
  Prefabs/UI/         D225_Canvas（成员5 整包界面）+ D225_FlowMenu（流程外壳，嵌套前者）
  Prefabs/Enemy/      成员2 鬼怪 Prefab
  Art/Level/          A 区宿舍、B 区走廊两张场景背景（AI 生图，已登记）
  Art/Characters/     主角/鬼怪原始帧与 Anim 归一化帧（AI 生图，已登记）
  Art/Placeholder/    自制色块占位图
  Scenes/             Scene_Boot（流程启动）+ Scene_A/B/C（正式三段关卡）+ 联调/测试场景
  Tests/Interact/     成员4 的 46 条 EditMode 用例
  Tests/Core/         成员6 的 41 条 EditMode 用例
  Tests/Characters/   7 条角色动画 EditMode 用例
Packages/             依赖清单（test-framework、ugui）
ProjectSettings/      工程设置（Unity 2022.3.62f3c1；Build Settings 启动场景 = Scene_Boot）
docs/                 策划、分工、接口、用例、周会、测试与资源登记
```

脚本分区与分工一致：`Scripts/Core`（成员6）、`Scripts/Player`（1）、`Scripts/Enemy`（2）、
`Scenes`（3）、`Scripts/Interact` 与 `Scripts/Quest`（4）、`Scripts/UI` 与 `Scripts/Audio`（5）。

## 协作

- `main` 保持可运行；功能在 `feature/*` 分支开发，合并前由另一名成员检查。
- 提交说明：`修改对象 — 完成内容 — 验证方式`。
- 同一 Scene 同一时间只由一人编辑；`Library`、`Temp`、`Logs` 与构建缓存不入库。
- 素材登记来源与授权；AI 辅助内容按课程要求填写核验记录。

## 场景预览

联调场景（A 区 225 宿舍 / B 区二楼走廊）由场景相机渲染，仅用于核对背景与交互物位置。

正式流程的运行画面（由构建后冒烟自动截取，见 [成员6-自测记录](docs/测试/成员6-自测记录.md) 第 9 节）：

![流程·A 区 HUD](docs/测试/场景预览/流程-A区HUD.png)

![流程·结算页](docs/测试/场景预览/流程-结算页.png)

联调场景参考图：

![联调场景·宿舍](docs/测试/场景预览/联调场景-宿舍.png)

![联调场景·走廊](docs/测试/场景预览/联调场景-走廊.png)

角色帧对照（主角：站立 / 走路 / 奔跑）：

![角色·主角帧](docs/测试/场景预览/角色-主角帧.png)

角色帧对照（鬼怪：站立 / 巡逻 / 追逐 / 扑击）：

![角色·鬼怪帧](docs/测试/场景预览/角色-鬼怪帧.png)

## 状态

**可以直接玩的链路**：`Scene_Boot`（主菜单）→ A 区宿舍 → B 区二楼走廊 → C 区楼梯门厅 → 结算 → 返回主菜单。
Windows 构建可启动，构建后冒烟 **35 项断言** 通过；EditMode **111/111** 通过。

| 模块 | 状态 | 证据 |
|---|---|---|
| 策划与文档 | 已就位 | 策划案 V1.0、分工表、接口说明、用例表、周会记录 |
| 关卡（成员3） | 七个正式场景：A 宿舍 / B 走廊 / C 楼梯门厅 + 邻室 222/224/226 + 设备间，背景 + 碰撞 + 门/检查点，EntryX 已统一 | `Assets/Scenes/Scene_A_Dorm` / `B_Corridor` / `C_Hall` / `Room_*` |
| 交互与解谜（成员4） | 契约、拾取/背包、四态交互、保险丝→配电箱→门禁→出口谜题链、躲藏点、12 个 Prefab、48 条用例（含 2 条道具图标） | [交付清单](docs/成员4-交付清单.md) |
| 玩家与镜头（成员1） | 移动/耐力/碰撞、镜头跟随、交互入口、躲藏、噪声、动画与教学 | [模块说明](docs/成员1-玩家模块说明.md) |
| 鬼怪 AI（成员2） | 巡逻—调查—追逐—返回四态、视听感知、抓捕判定；已摆入 B 区设备间（C 区最新关卡数据里无鬼怪） | [交付说明](docs/成员2-鬼怪AI交付说明.md)、[验证记录](docs/测试/成员2-鬼怪AI验证记录.md) |
| UI 与音画（成员5） | `D225_Canvas` 整包界面（菜单/暂停/失败/结局/HUD）、字幕、音效接线、灯光三段预设 | [素材清单](docs/素材清单.md) |
| 流程与集成（成员6） | 六态状态机、任务状态、场景衔接与出口、检查点（含落盘）、失败重试、构建与回归 | [交付清单](docs/成员6-交付清单.md)、[接口说明](docs/流程与集成接口说明.md) |
| 美术（AI 生成） | 8 张场景背景（6 张 AI 重制 + 2 张早期）、4 张角色立绘 + 17 帧动画、6 张道具图标、5 张 UI 图 | [资源清单](docs/资源清单.md)、[AI素材生成记录](docs/AI素材生成记录.md) |

### 已知缺口（不算完成）

- **鬼怪只摆在 B 区**：B 区设备间与值班台之间 1 只，用正式鬼怪帧动画；A 区宿舍为安全区，C 区按 12-07 的关卡数据没有鬼怪。被抓→失败→重试的流程由冒烟用 `NotifyPlayerCaught` 覆盖（冒烟期间冻结鬼怪以免打断脚本走位），**真实被鬼怪抓到的这次仍要人工试玩一次**。
- **HUD 读数与非开发机验收**：HUD 已随流程界面进包并可自动绑定（见 `docs/测试/场景预览/流程-A区HUD.png`），
  但耐力/提示的实际数值与「非开发机跑包」仍需人工验收，见 [T01–T12 汇总](docs/测试/T01-T12-验收汇总.md)。
- **T01/T02/T12 人工项**：手感、耐力耗尽/恢复读数、完整通关试玩与演示录屏仍需人工补；自动化的逻辑层用例与冒烟已覆盖 T03/T07/T08/T09/T10/T11。
- 美术：8 张场景背景、4 张角色立绘 + 17 帧动画、6 张道具图标、5 张 UI 图已由 AI 生成并登记（见 [资源清单](docs/资源清单.md)、[AI素材生成记录](docs/AI素材生成记录.md)）；6 张道具图标已接入道具 Prefab 与 `ItemData.icon`，主角 Prefab 已换正式角色帧，UI 图已接主菜单/失败/结算页；配电箱/楼梯门/出口开关/储物柜仍是占位色块。
