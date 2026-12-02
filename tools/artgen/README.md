# 美术资产生成工具（artgen）

给 D225 批量出美术图用。走 **OpenAI 兼容的 `/v1/images/generations`** 接口，密钥放本地 `.env`，
一条命令把 20 张资产（场景 / 图标 / 角色 / UI）生成到 `Assets/Art/` 下，并自动写 `docs/AI素材生成记录.md`。

- 无第三方依赖（只用标准库 + Pillow），不用装 requests
- 已存在的图默认跳过，不会重复花钱；`--force` 才重出
- 中转站不认 `background=transparent` 时自动降级（去掉参数重试 + 洋红抠图兜底）
- 尺寸不匹配（如 1536×1024）会自动 cover/contain 到 1920×1080、512×512

## 一、三步接入

```bat
cd /d D:\gameProject

rem 1) 建配置（只需一次；config.json 已被 gitignore）
copy repo\tools\artgen\config.example.json repo\tools\artgen\config.json

rem 2) 填密钥（只需一次）
copy repo\tools\artgen\.env.example repo\tools\artgen\.env
notepad repo\tools\artgen\.env        rem 把 ARTPROV_API_KEY= 后面换成你的 key

rem 3) 先看清单，再空跑验证，最后正式生成
repo\tools\artgen\run.cmd --list
repo\tools\artgen\run.cmd --dry-run
repo\tools\artgen\run.cmd
```

`run.cmd` 会自动挑一个 Pillow 正常的 Python（详见文末「本机 Python 的坑」）。
习惯直接敲 Python 的话，`py -3 repo\tools\artgen\artgen.py` 等价。

## 二、常用命令

| 命令 | 作用 |
|---|---|
| `run.cmd --list` | 列出 20 条资产、目标路径、是否已存在 |
| `run.cmd --dry-run` | 只打印将要发送的请求体，不调用接口、不写文件 |
| `run.cmd` | 生成全部（已存在的跳过） |
| `run.cmd --only bg_stairs,icon_key` | 只出指定 id |
| `run.cmd --category scene` | 只出某类：`scene` / `icon` / `character` / `ui` |
| `run.cmd --force --only ui_plate_225` | 覆盖重出（花钱，慎用） |
| `run.cmd --write-meta` | 同时写 Unity `.meta`（Sprite、PPU 100） |
| `py -3 repo\tools\artgen\selftest.py` | 离线自检：本地假接口跑完整链路，不花额度 |

## 三、配置说明（`tools/artgen/config.json`）

```json
{
  "base_url": "https://api.openai.com",        // 换成你的中转站根地址，不要带 /v1
  "endpoint_path": "/v1/images/generations",
  "model": "gpt-image-1",                      // 中转站给什么模型名就填什么
  "api_key_env": "ARTPROV_API_KEY",            // 从 .env 里读哪个变量
  "auth": { "header": "Authorization", "scheme": "Bearer" },
  "size_profiles": {
    "landscape": "1536x1024",                  // 出图请求尺寸，按模型支持范围改
    "square": "1024x1024",
    "portrait": "1024x1536"
  },
  "transparent_mode": "api",                   // api=让接口给透明底；chroma=洋红底后本地抠
  "supports_response_format": false,           // 中转要求显式 response_format 时改 true
  "extra_body": {}                             // 需要透传的其它参数，比如 {"quality":"high"}
}
```

换模型只需改 `model` 和 `size_profiles`：

| 模型 | 可用尺寸 |
|---|---|
| `gpt-image-1` | 1024×1024、1536×1024、1024×1536，支持 `background=transparent` |
| `dall-e-3` | 1024×1024、1792×1024、1024×1792，**不支持透明底**（把 `transparent_mode` 改 `chroma`） |
| 中转的 flux / sd 等 | 按服务商文档填，尺寸不支持时脚本会缩放 |

> 提示：`1536x1024` 和 `1024x1024` 是给模型出的尺寸，最终落盘尺寸由 `assets.json` 的 `size` 决定
> （场景统一 1920×1080，图标 512×512），不用指望模型直接出 1080p。

## 三之二、本次接入的站点（65535 / AIHub）

2026-12-01 实测结论，换环境时重新核对：

| 项 | 值 |
|---|---|
| 出图网关 | `https://task.65536.space`（**不是** `api.*`，也不是 `my.65535.space`） |
| 模型 | `gpt-image-2.5`（任务专用分组） |
| 返回格式 | `data[0].url`，结果域可无鉴权直接下载 |
| 单张耗时 | 77–84 s |
| 可用尺寸 | 1024×1024、1536×1024、1024×1536 |
| 透明底 | 支持 `background: transparent`，返回真 RGBA（非硬边） |

踩过的坑：

1. `api.65536.space` 是对话网关，对图像模型返回 `403 this group is not served by this gateway`，
   出图必须用 `task.65536.space`。
2. `my.65535.space` 是控制台网页，不是 API。真实网关域名可以 `GET /api/endpoints` 拿到，
   图像模型要选「任务」类地址。
3. 机器上的系统代理会让 Python urllib 走代理，而代理根证书不在 Python CA 库里，
   报 `CERTIFICATE_VERIFY_FAILED`。本工具默认直连（`"proxy": "none"`），直连失败才回退系统代理。
4. 该 key 属于任务专用分组，`/v1/usage` 查余额不可用（官方文档写明只有非任务分组能查）。
5. 计费按 image token，单张 `output_tokens_details.image_tokens` 约 500–1400；
   余额紧张时用 `--only` / `--category` 分批，已生成的文件会自动跳过不会重复扣。

## 三之三、横版构图必须显式要求

模型默认会把场景画成「摄影透视」，角色贴上去会穿帮。`assets.json` 里的 `category_style.scene`
已经固定了「平视侧视 / 无消失点 / 底部一条水平地面带」；调整画风时别把这段删掉。
对照样本：`D225_BG_Stairs_AI.png` 就是改过之后的平视版。

## 三之三点五、参考图生图（一致性关键）

同一角色的多帧如果逐张独立生成，脸、衣服、体型都会漂。中转站支持 `POST /v1/images/edits`
（multipart，带参考图），实测一致性远好于纯文生图。

在 `assets.json` 的条目里加一行 `"reference": "Assets/Art/Characters/xxx.png"` 就会走 edits：

```json
{
  "id": "char_player_walk_3",
  "reference": "Assets/Art/Characters/D225_Char_Player_Walk1.png",
  "prompt": "Change only the pose: ... Everything else stays exactly the same as the reference image",
  "transparent": true
}
```

要点：

- prompt 要写成**指令**（「只改腿的相位，其余照搬参考图」），不是描述整张画面
- 参考图必须是**同风格、同角色**的一张，一般是该动作族的第 1 帧
- `background: transparent` 照常生效，edits 也能出透明底

17 帧角色动画就是用这套跑出来的（走路 4 帧、跑步 4 帧、鬼怪走路 4 帧、追逐 2 帧、扑击 1 帧等）。

## 三之三点六、场景地面线对齐

AI 生成的背景，地面线高度常常不一致（走廊 84%、楼梯间 90%、设备间 88%），
而场景里所有区域共用同一个 `FloorY`，角色会浮空或陷进地板。

`align_floor.py` 把背景内容整体上移，让地面线落回 **84.1%**（与二楼走廊一致）：

```bat
py -3 repo\tools\artgen\align_floor.py                                   :: 自动检测并处理 Art/Level 下所有 _AI 背景
py -3 repo\tools\artgen\align_floor.py --only D225_BG_Stairs_AI.png --line 0.90
py -3 repo\tools\artgen\align_floor.py --dry-run
```

- 自动检测靠亮度突变，地砖纹理复杂的图会误判（比如设备间的排水格栅），
  这种就用 `--line` 手动指定当前地面线（0–1）
- 底部被让出的那一条用原图最后几行拉伸填补并压暗，看起来像地板继续延伸
- 原图会自动备份成同目录的 `*_before_align.png`，确认无误后删掉即可

当前五张场景背景的地面线都在 84.1%：走廊、宿舍、楼梯间、门厅、设备间。

## 三之四、角色动画帧与归一化

角色帧是逐张独立生成的，模型每次给的人物大小、脚底位置都不一样，直接播会上下跳。
`normalize_frames.py` 负责把它们统一：

```bat
py -3 repo\tools\artgen\normalize_frames.py            :: 生成到 Assets/Art/Characters/Anim/
py -3 repo\tools\artgen\normalize_frames.py --dry-run   :: 只打印缩放信息
```

规则：

- **每组用站姿帧定一个统一缩放系数**，其余帧沿用 —— 前倾/腾空的帧不会被强行拉到同高度
  （否则跑步帧会被放大 25%，播放时角色会突然变大，这是踩过的坑）
- 只按 alpha 阈值 > 24 计算包围盒，避免极淡噪点把人物「算大」
- 输出画布 1440×1536，脚底距底边 28 px，水平居中 → Unity 里 Sprite pivot 设
  **Bottom Center** 即可所有帧共用同一锚点
- 主角目标身高 1180 px，鬼怪 1345 px（鬼怪设定更高）

改目标身高或加新帧，编辑脚本顶部的 `GROUPS` 即可。

## 三之五、Unity 侧接入

帧的导入和播放参数由工程内的 Editor 生成器负责，不用手调：

- `Assets/Scripts/Characters/Editor/D225CharacterArtSetup.cs` —— 把 `Anim/` 下的帧设为 Sprite
  （脚底 pivot、PPU 按世界身高换算），生成 `Assets/Data/Characters/D225_PlayerFrames.asset`
  和 `D225_EnemyFrames.asset` 两张帧集
- `Assets/Scripts/Characters/CharacterSpriteAnimator.cs` —— 运行时按 `CharacterClip` 的 fps
  循环取帧，不依赖 Animator Controller
- `PlayerCharacterVisual` 按刚体水平速度切 Idle/Walk/Run 并翻面；
  `EnemyCharacterVisual` 由敌人 AI 调 `SetPose(Chase / Lunge)`

在 Unity 里执行：菜单 **D225/角色/生成角色帧资源**，然后打开
`Assets/Scenes/D225_CharacterShowcase.unity` 按 Play 核对。

当前播放参数（改帧清单就在 `D225CharacterArtSetup.cs` 里）：

| 动作 | 帧数 | fps | 循环 |
|---|---|---|---|
| 主角 Idle | 1 | 1 | 是 |
| 主角 Walk | 4（Walk1→Walk3→Walk2→Walk4） | 8 | 是 |
| 主角 Run | 4（Run1→Run4） | 12 | 是 |
| 鬼怪 Idle | 1 | 1 | 是 |
| 鬼怪 Walk | 4（Walk1→Walk3→Walk2→Walk4） | 6 | 是 |
| 鬼怪 Chase | 2 | 10 | 是 |
| 鬼怪 Lunge | 1 | 6 | 否 |

**加帧后记得同步这里的文件名数组**，否则新帧不会被导入；漏文件会直接抛
`FileNotFoundException` 并指出缺哪个。

## 四、20 条资产清单

改需求就编辑 `tools/artgen/assets.json`：`prompt` 换描述、`size` 换尺寸、`enabled: false` 关掉某条。

| ID | 类别 | 输出文件 | 用途 |
|---|---|---|---|
| `bg_corridor` | 场景 | `Art/Level/D225_BG_Corridor_AI.png` | B 区二楼走廊（重制候选） |
| `bg_stairs` | 场景 | `Art/Level/D225_BG_Stairs_AI.png` | 楼梯间（A→B/C 过渡） |
| `bg_lobby` | 场景 | `Art/Level/D225_BG_Lobby_AI.png` | 一楼门厅 + 出口（终点区） |
| `bg_dorm` | 场景 | `Art/Level/D225_BG_Dorm_AI.png` | 225 宿舍（重制候选） |
| `bg_utility` | 场景 | `Art/Level/D225_BG_Utility_AI.png` | 设备间（保险丝盒） |
| `icon_flashlight` | 图标 | `Art/Items/D225_Icon_Flashlight.png` | 手电 |
| `icon_fuse` | 图标 | `Art/Items/D225_Icon_Fuse.png` | 保险丝 |
| `icon_key` | 图标 | `Art/Items/D225_Icon_StairKey.png` | 楼梯间钥匙 |
| `icon_clue_note` | 图标 | `Art/Items/D225_Icon_Clue_DormNote.png` | 线索：宿舍便签 |
| `icon_clue_bulletin` | 图标 | `Art/Items/D225_Icon_Clue_Bulletin.png` | 线索：公告栏 |
| `icon_clue_shiftlog` | 图标 | `Art/Items/D225_Icon_Clue_ShiftLog.png` | 线索：值班表 |
| `char_player_side` | 角色 | `Art/Characters/D225_Char_Player_Side.png` | 主角侧面全身（Sprite 参考） |
| `char_player_portrait` | 角色 | `Art/Characters/D225_Char_Player_Portrait.png` | 主角对话立绘 |
| `char_enemy_patrol` | 角色 | `Art/Characters/D225_Char_Enemy_Patrol.png` | 鬼怪巡逻形态 |
| `char_enemy_chase` | 角色 | `Art/Characters/D225_Char_Enemy_Chase.png` | 鬼怪追逐形态 |
| `ui_mainmenu_bg` | UI | `Art/UI/D225_UI_MainMenu_BG.png` | 主菜单背景（中间留空） |
| `ui_interact_badge` | UI | `Art/UI/D225_UI_InteractBadge.png` | 交互提示底板（[E] 字样由文字层叠） |
| `ui_fail_bg` | UI | `Art/UI/D225_UI_Fail_BG.png` | 失败/重试页 |
| `ui_ending_bg` | UI | `Art/UI/D225_UI_Ending_BG.png` | 通关结算页 |
| `ui_plate_225` | UI | `Art/UI/D225_UI_Plate_225.png` | 「225」门牌特写（唯一含数字，必须人工核对） |

风格由 `assets.json` 的 `global_style` 统一控制（**手绘线稿 + 平涂 + 排线阴影**，米白/灰绿低饱和，对齐已有的
`D225_BG_Dorm.png` / `D225_BG_Corridor.png`），`category_style` 再按类别补构图约束，每条 prompt 只写画面内容。

## 五、出图之后（Unity 侧）

1. 新图是 `*_AI.png`，**不会覆盖**现有的 `D225_BG_Dorm.png` / `D225_BG_Corridor.png`
   （这两个被 `D225SandboxSceneBuilder.cs` 硬编码引用，直接覆盖会让联调场景换图）。
2. 满意了再替换：先备份原图，再把 `_AI` 文件改成原文件名，Unity 里 `Reimport`。
   或者保留 `_AI` 命名，改 `D225SandboxSceneBuilder.cs` 里的两个常量。
3. 导入设置：Texture Type = Sprite，Pixels Per Unit = 100，背景图 Max Size ≥ 2048、
   压缩可选；图标/角色记得勾 **Alpha Is Transparency**、关 Mipmap。
   用 `--write-meta` 生成的 `.meta` 已经是这套设置（Sprite / PPU 100 / alpha 透明）。
4. 角色的两张鬼怪图是两次独立生成，**一致性需要人工比对**；必要时用 `--only char_enemy_chase --force`
   配合同一 prompt 反复抽，或后续接图生图（`extra_body` 里透传参考图参数）。

## 六、常见报错对照

| 现象 | 原因 / 处理 |
|---|---|
| `缺少 API Key` | 没建 `.env`，或变量名和 `api_key_env` 不一致 |
| `HTTP 401` | key 错 / 过期 / 中转要 `sk-` 前缀 |
| `HTTP 404` | `base_url` 多写了 `/v1`，或中转路径不是 `/v1/images/generations` |
| `HTTP 400 model not found` | `model` 名字填错，问中转站要可用模型列表 |
| `HTTP 400 size` | 该模型不支持这个尺寸，改 `size_profiles` |
| `HTTP 429` | 触发限流，脚本会自动退避重试；仍失败就隔一会儿分批跑 |
| 返回里没有 `b64_json`/`url` | 中转返回结构不同，把完整响应贴出来改 `extract_image` |
| `! 接口返回不透明图且背景不是洋红` | 该中转不支持透明底。把 `transparent_mode` 改 `"chroma"` 后 `--force` 重跑 |
| 图里出现乱码文字 | 生图模型画文字不可靠。图标/UI 已在 prompt 里写 `no text`；`ui_plate_225` 必须人工确认是「225」 |
| 出图很慢 | `gpt-image-1` 单张 30–90s 正常，`request_timeout_sec` 默认 300s |

## 七、课程合规

每张图生成后会自动写入 `docs/AI素材生成记录.md`：文件路径、模型、请求尺寸、完整提示词、
生成时间、SHA256。这对应策划案 §13「AI 生成素材需说明使用方式和人工复核」和资源清单第 4 节的要求。

还需要人做的事：

- 在记录文档的「人工复核」一栏填复核人、是否可用、修改说明；
- 把记录里的信息同步进 `docs/资源清单.md` 第 4 节的 AI 核验表（或改成「见 AI素材生成记录.md」）；
- 提交时确认 `.env` 没进 git（已在 `.gitignore` 里）。

## 八、本机 Python 的坑

这台机器的 `py -3` 是 **Python 3.14.0a5（预览版）**，配的 Pillow 12.0.0 二进制不兼容，
连 `ImageDraw.ellipse` 都会 `access violation` 崩溃（不是脚本问题）。

`run.cmd` 会先探测 `py -3` 的 Pillow 能不能用，不能就退回一个正常的解释器（本机是 DSH 自带的 3.12 + Pillow 12.3）。
想自己修：

```bat
py -3 -m pip install --upgrade pillow
rem 仍然崩的话，装个稳定版 Python 3.12 并建 venv：
py -3.12 -m venv .venv
.venv\Scripts\python -m pip install pillow
```

（另外 `selftest.py` 里所有绘图都在主线程预生成，就是因为这个 3.14 预览版多线程下 Pillow 会崩。）
