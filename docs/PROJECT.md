# Project Baseline

## Product direction

The product is **AI Desktop Companion**, a Windows desktop companion platform. The repository and executable retain the engineering name \`BichonDesktopPet\` for now; no rename is needed during the MVP phase.

The Bichon Frise is the first built-in avatar. The long-term platform may support different animals, stylized human characters, and user-imported legal assets. Different character types will eventually have different rigs, action capabilities, and behavior profiles.

## Platform baseline

- Target OS: Windows 10/11 x64.
- Technology: .NET 10 / WPF.
- Desktop-pet window: transparent, borderless, 280 × 360 DIP, topmost by default.
- Character presentation: local PNG images with a vector fallback.
- User settings and avatar catalog: local JSON under LocalAppData.
- M0–M3 behavior operation is local and does not require an AI/network service.

## M0 and M1 — accepted baseline

The user confirmed M1 acceptance after the settings-window layout fix. The baseline includes Bichon PNG display, vector fallback, dragging, position persistence, click/gift feedback, snow, decorative lights, system tray, settings, local persistence and diagnostics.

The settings-window layout fix passed Windows CI: [run #65](https://github.com/wenzhong0606-dev/DesktopPet/actions/runs/45942365232). The user subsequently confirmed local acceptance.

## M2 — multiple image avatars (accepted)

**Status: user acceptance passed.**

The implementation includes:

- \`AvatarProfile\`: stable ID, display name, species/type, image path, built-in flag and creation time.
- \`AvatarCatalogService\`: versioned JSON catalog, built-in Bichon seeding, image import, deletion, path validation and local storage.
- \`AvatarManagerWindow\`: import, list, switch, delete and restore-default UI.
- Main-window and system-tray entry points for role management.
- \`PetSettings.ActiveAvatarId\`: remembers the selected role.
- PNG/JPG/JPEG/BMP import, up to 20 MB per image, with extension/signature checks and WPF decode validation.
- Imported images are copied into the current user's LocalAppData folder; repository artwork is not modified.
- The built-in Bichon cannot be deleted.

The user explicitly confirmed M2 acceptance. Windows CI for the M2 baseline passed Release build and all 17 automated tests: [run #97](https://github.com/wenzhong0606-dev/DesktopPet/actions/runs/45944152242).

Only Bichon artwork is bundled. Other roles are added by local import.

## M3-A — lightweight behavior system (accepted)

The first implementation is committed to \`main\`. Windows CI passed on commit `5db5f4dd135f9226665f4defc187c8fe5767ff1d`: Release build with 0 warnings and 0 errors, 30/30 tests passed ([run #124](https://github.com/wenzhong0606-dev/DesktopPet/actions/runs/45946659068)).

The implementation includes:

- \`PetBehaviorEngine\` is platform-independent and deterministic; callers provide timestamps so state transitions can be unit-tested without WPF timers.
- States: Idle, Greeting, Happy, Excited and Sleepy.
- Startup and tray restore trigger Greeting.
- Single clicks trigger Happy; gift interactions and three rapid clicks trigger Excited.
- Transient states return to Idle after their duration. Sixty seconds without interaction transitions to Sleepy.
- Interaction wakes the companion; tray restore triggers Greeting and resets inactivity.
- \`PetBehaviorPresentationResolver\` maps state to a status message and a separate visual-effect identifier, with species-aware wording for dog, cat and rabbit.
- The WPF host renders subtle whole-image breathing, bounce, wiggle and sleepy sway effects.
- The behavior timer is owned by MainWindow and stopped/disposed during application exit.
- Unit tests cover transitions, timing, repeated clicks, wake behavior and species presentation mapping.

**Honest visual limitation:** current role assets are static images. M3 first increment transforms the whole image; it does not animate individual limbs, tail, eyes or mouth. Real frame-sequence or rigged animation is a later increment after suitable assets are supplied.

### M3 first-increment acceptance (passed)

- Windows Release build and all automated tests pass.
- Startup shows a brief greeting, then idle breathing.
- Single click shows a happy response.
- Gift interaction and rapid repeated clicks show an excited response.
- After 60 seconds without interaction the role enters sleepy sway.
- Clicking or restoring from the tray wakes the role.
- Imported dog/cat/rabbit roles display the corresponding status wording.
- M1/M2 functions remain intact: drag, snow, lights, settings, tray, avatar import/switch/delete and persistence.
- No sustained CPU usage or animation continues after application exit.

## M3-B — per-avatar identity and persona system (accepted)

The first vertical slice is committed to \`main\`:

- Add a separate \`PersonaProfile\` attached to each \`AvatarProfile\`, rather than mixing personality fields into the behavior engine.
- Add optional \`Breed\` metadata while keeping \`Species\` as the broader type.
- Upgrade the local avatar catalog from schema v1 to v2. Existing avatar IDs, image paths, image files, names, species and creation timestamps are preserved; existing settings and selected-avatar ID are not rewritten by the migration.
- Migrate missing persona data to safe defaults. Preserve customized built-in Bichon identity/persona on subsequent loads.
- Protect future catalog versions from being overwritten: a catalog created by a newer schema is opened read-only by this version.
- Add a WPF editor reachable from the role manager for built-in and imported avatars.
- Configure pet nicknames, self-reference, user address, up to three free-form personality traits, speech style, response length, emoji level and up to five catchphrases.
- Validate profile lengths/counts and persist changes atomically through the existing catalog save path.
- Connect MainWindow to the active avatar's persona. The local resolver rotates through bounded templates per avatar/state and adjusts tone using speech style, personality traits, nicknames, catchphrases, response length and emoji preference.
- Keep the existing species-only resolver overload as a compatibility fallback.

**Scope boundary:** this is deterministic local template selection, not AI conversation. It does not understand arbitrary user text, retain dialogue memory, or make network requests.

### M3-B acceptance (passed)

- Windows Release build and all automated tests pass.
- Existing v1 catalog migrates to v2 without losing avatar IDs, source images, image paths or selected-avatar settings.
- Built-in and imported avatars can each save and reload their own persona.
- Nicknames, self-reference, user address, traits, speech style, response length, emoji level and catchphrases validate and persist.
- More than three traits or invalid field lengths are rejected without corrupting the previous profile.
- Different avatars produce distinct messages; repeated same-state reactions rotate through alternatives before repeating.
- M3-A behavior states/effects and M1/M2 desktop functions remain intact.
- No AI, voice, 3D, network access or cloud storage is introduced.

## M3-C — companion identity and Qwen provider foundation (accepted)

**Goal:** begin separating the persistent companion individual from the avatar currently used to display it, and prepare the first AI provider without making the desktop pet dependent on network access.

Windows Release CI passed on commit `527edd58cec592d7c3a43775c587d151c26a1c44`: build with 0 warnings and 0 errors; 61/61 automated tests passed ([run #224](https://github.com/wenzhong0606-dev/DesktopPet/actions/runs/45960178698)). The user confirmed M3 acceptance on 2026-11-27.

Implementation:

- Add \`CompanionIdentity\` with a stable ID, current avatar link, display name, initial-persona snapshot and an evolving-personality placeholder.
- Store companion identities in \`%LOCALAPPDATA%\\BichonDesktopPet\\companions.db\`, separate from the existing avatar catalog and settings JSON.
- Create a local interaction journal for pet clicks, gift interactions and tray wake events. Raw user conversation text is not recorded.
- Archive companion identity/history when an avatar is deleted instead of automatically deleting its accumulated history.
- Add the provider-neutral \`IAiChatProvider\` contract and a non-streaming Qwen Chat Completions implementation.
- Default provider configuration is Qwen, model \`qwen-plus\`, endpoint \`https://dashscope.aliyuncs.com/compatible-mode/v1/chat/completions\`.
- Read the API key from \`Qwen__ApiKey\` or the optional local file \`%LOCALAPPDATA%\\BichonDesktopPet\\appsettings.Local.json\`; environment variables override file values.
- M3-C initialized the provider without invoking it. M4-A now calls it only after the user explicitly sends a message; startup still sends no AI request, and no API key is required for existing offline features.

**Important limitations:** this is not yet a chat experience. \`EvolvingPersonalityJson\` remains an empty placeholder; interaction events are not yet converted into memories; no semantic retrieval, automatic memory extraction or autonomous personality growth is implemented.

### M3-C acceptance (passed)

- Windows Release build and all 61 automated tests pass with 0 warnings and 0 errors.
- Existing settings, avatar catalog, avatar IDs and imported images remain untouched.
- On first run, each existing avatar receives one stable companion ID in the separate SQLite database.
- Restarting the app preserves companion IDs and local interaction events.
- Deleting an imported avatar archives its companion record and keeps the interaction journal.
- The app starts and all offline features work when no Qwen API key is configured.
- The exact Qwen defaults are \`qwen-plus\` and the configured DashScope compatible endpoint.
- The API key is loaded locally and never committed or written to logs.
- No Qwen request is sent during startup. Optional location/weather requests occur only after the user explicitly enables weather reminders.

### Next increment

M4-A now includes the explicit text conversation UI, bounded context builder and local paginated chat history. Remaining M4-A work is driven by Windows user acceptance and conversation UX hardening. M4-B will add memory formation/retrieval and gradual personality development using the stable companion ID, independently of the Qwen provider.

## Local storage

- Settings: \`%LOCALAPPDATA%\\BichonDesktopPet\\settings.json\`
- Companion identities, interaction journal and paginated chat history: %LOCALAPPDATA%\\BichonDesktopPet\\companions.db
- Avatar catalog: \`%LOCALAPPDATA%\\BichonDesktopPet\\avatars\\catalog.json\`
- Imported image: \`%LOCALAPPDATA%\\BichonDesktopPet\\avatars\\{avatar-id}\\avatar.{extension}\`

## Milestones

- M0: image-based desktop pet display — accepted.
- M1: reliable daily-use image desktop pet — user acceptance passed.
- M2: multiple image avatars and local avatar management — user acceptance passed.
- M3: local behavior, per-avatar persona profiles, persistent companion identity, local interaction journal and Qwen provider foundation — M3-C accepted by the user on 2026-11-27.
- M4-A: explicit AI text interaction and compact context construction using Qwen `qwen-plus` by default.
- M4-B: local memory formation/retrieval and gradual, evidence-based personality development.
- M5: push-to-talk voice interaction and speech output.
- M6: single-character real-time 3D technical validation.
- M7: user-imported GLB/glTF static avatar support.
- M8: rig profiles and character-specific animation expansion.
- M9: optional character sharing/ecosystem, only after earlier stages are validated.

See [PRODUCT_DEFINITION_AND_MVP_ROADMAP_V1.md](PRODUCT_DEFINITION_AND_MVP_ROADMAP_V1.md), [M2_AVATAR_MANAGEMENT.md](M2_AVATAR_MANAGEMENT.md), [M3_BEHAVIOR_SYSTEM.md](M3_BEHAVIOR_SYSTEM.md) and [M3B_PERSONA_SYSTEM.md](M3B_PERSONA_SYSTEM.md), [M3C_COMPANION_FOUNDATION.md](M3C_COMPANION_FOUNDATION.md) and [QWEN_CONFIGURATION.md](QWEN_CONFIGURATION.md).


## 12. M4-A — AI 认知与文字交流（进行中）

M3 已于 2026-11-27 经用户确认全部验收通过并正式关闭。当前研发阶段为 M4-A。

M4-A 首个垂直切片（已实现；Windows CI 通过，待用户本机验收）：
- 从桌宠右键菜单和系统托盘菜单显式打开独立聊天窗口。
- 复用现有 `IAiChatProvider` / Qwen `qwen-plus`，不在启动时发送请求。
- 将宠物首个昵称和当前 PersonaProfile 构建为 system context；不把角色管理名称或内部行为/动画状态发送给模型。
- 每次请求仅附带当前聊天窗口内最近 12 条 user/assistant 消息；单条上下文消息限制为 2,000 字符。
- 发送前明确提示：用户消息、宠物昵称/人格设定和最近对话会发送至 Qwen 云端处理；内部动画状态不进入模型上下文；提醒用户不要输入敏感信息。
- 聊天会话和 user/assistant 消息保存在本机现有 `companions.db` 的独立 `chat_sessions` / `chat_messages` 表中，不写入交互事件日志，也不做长期记忆提取。
- 每个伙伴身份独立保存会话；再次打开聊天窗口会恢复该角色最近一次会话，并支持切换、删除会话和清空当前角色全部聊天记录。
- 历史消息采用 SQLite keyset pagination：首次只加载最近 30 条，点击“加载更早消息”时再查询上一页；单页上限 100 条，消息列表启用 WPF 虚拟化。
- 用户消息先写入本地数据库再发送给 Qwen；AI 回复收到后写入本地数据库。关闭窗口或重启应用不会删除已保存记录。
- 未配置 API Key 时，当前日期/时间/星期问题仍可由本机时钟离线回答；其他 AI 对话明确提示需要配置密钥。
- 请求超时、取消、网络错误和 Provider 错误均提供用户可见反馈。
- 聊天窗口采用克制的桌面对话工作区视觉：中性色背景、细分隔线、充足留白和轻量消息底色；保留键盘发送与历史分页虚拟化。
- `AvatarProfile.Name` 仅为角色管理标签；`PersonaProfile.Nicknames` 第一项是宠物常用名字，后续项是别名。聊天标题、欢迎语和 AI 身份上下文均使用首个昵称，不读取管理标签作为宠物名字。
- 空会话欢迎语由 Core 的 `ChatWelcomeMessageBuilder` 本地生成，读取宠物常用昵称、自称、用户称呼、语言风格和性格；不调用 Qwen、不写入 SQLite，也不加入后续 AI 上下文。

此切片仍不包含流式输出、记忆检索、自动记忆提取、人格成长、语音或 AI 工具调用。聊天记录仅保存在本机 SQLite，不会随历史记录功能自动上传；用户主动发送消息时仍会按 Qwen 请求需要发送当前消息和有限上下文。Windows CI 已通过（114/114 测试，0 警告、0 错误）；仍需用户本机验收后才能关闭本次增量。


### 2026-11-27 — 宠物昵称语义、对话准确性与窗口视觉修订

- `AvatarProfile.Name` 仅为角色管理标签；`PersonaProfile.Nicknames` 第一项是宠物常用名字，后续项是别名。聊天标题、欢迎语、行为问候和 AI 身份上下文均使用首个昵称，不读取管理标签作为宠物名字。
- 聊天窗口采用克制的桌面对话工作区视觉：中性色背景、细分隔线、充足留白和轻量消息底色，不使用传统大圆角气泡或嵌套卡片；保留键盘发送与历史分页虚拟化。
- 角色管理和个性编辑窗口使用同一低装饰度视觉规范，并明确区分管理名称与宠物昵称。
- AI system prompt 将事实准确和直接回答置于角色表达之前，排除内部动画状态与口头禅，并明确禁止动作、神态和表情旁白；回复入库前由 `ChatReplySanitizer` 清理常见括号/星号动作旁白，保留正常解释性括号。


## 13. 本机环境感知与主动关怀（M4-A 增量，已实现待本机验收）

- `SystemClockService` 读取 Windows 本机日期、时间和时区；`LocalTimeQueryHandler` 对明确的当前时间、日期和星期问题直接本地回答，不调用 Qwen、不消耗 Token。普通 AI 对话的上下文也包含本机时间和时区。
- `WindowsActivityMonitor` 只读取 Windows `GetLastInputInfo` 的最近输入空闲时长；不采集按键内容、鼠标坐标、应用名称、窗口标题、网页或文件。该能力默认开启，可在设置中关闭。
- `ActivityRhythmEngine` 不要求填写固定作息：空闲达到 5 分钟即结束连续活跃段；连续活跃约 60 分钟提醒休息，之后至少间隔 90 分钟才可能再次提醒。当前版本是本地会话级规则，不推断睡眠时间，也不建立跨日行为画像。
- IP 自动城市定位和天气提醒默认关闭。天气提醒启用后，用户可手动设置城市（优先级最高），或单独授权 IP 自动定位。
- `NetworkPrivacyInspector` 在本地检查系统代理和已启用的隧道/VPN 网络接口；存在疑似代理/VPN 时不发起 IP 定位。否则调用 IPLogs 的当前出口检测，只有 clean 且分数低于 0.30、`is_vpn` 明确为 false 且没有任何代理/Tor/Relay/Hosting/Satellite 正向标记时才接受城市/国家，再由 Open-Meteo Geocoding 解析城市坐标；自动 IP 城市的时区还必须与 Windows 本机时区相差小于 90 分钟。
- 被识别为匿名网络或可信度不足时，不使用 VPN/代理出口城市；保留上次可信城市（若有），否则要求用户手动指定城市。不会尝试反查 VPN 隧道内的原始公网 IP。
- 仅缓存城市、国家、城市级经纬度、来源和更新时间；不保存原始公网 IP。手动城市覆盖自动 IP 城市。IPLogs 声明其访问日志保留 30 天；启用前在设置中明确告知用户。
- `OpenMeteoWeatherService` 使用 Open-Meteo 地理编码和逐小时预报；`WeatherReminderPolicy` 仅根据真实预报触发降温/添衣、降雨/带伞和高温/补水提示。按类型持久化 6 小时冷却，天气刷新周期为 1 小时；服务失败或数据过期时不生成天气提醒。关闭天气关怀或更改关注城市时会取消在途请求。
- 天气服务只在用户启用天气提醒后请求；城市级手动位置和 IP 位置都不会发送给 Qwen。Open-Meteo 免费 API 的使用需遵守其非商业许可和署名要求；商业发行前必须重新核实授权。
- 当前版本未接入 Windows 精确地理位置 API；IP 城市是近似值，VPN/代理检测也不能保证识别所有住宅代理。用户始终可以手动指定城市。

验收重点：本机时间离线回答；持续活跃/空闲状态重置与提醒冷却；IPLogs clean/VPN/proxy/relay 等结果的 fail-closed 处理；VPN 环境不采纳出口城市；手动城市覆盖；天气 API 不可用或数据过期时不误提醒；天气提醒重启后仍遵守冷却。


## 14. M4-B — 本地长期记忆与自然成长（开发中）

2026-11-28：用户决定延后 M4-A 本机验收，先推进 M4-B。M4-A 仍待验收。

M4-B1 基线 CI 已通过。本轮 M4-B1 修订 + M4-B2 首个增量：解除固定总量上限，按页读取和数据库索引检索；独立授权的本地自动记忆提取，保存明确用户偏好的分类、来源与证据等级；同主题不自动覆盖。当前仅覆盖有限白名单的明确偏好陈述，最多四条相关记忆进入 Qwen 上下文。更广泛的自然语言提取、冲突管理、语义检索、经历整理和人格成长仍待推进。详见 [M4B_MEMORY_SYSTEM.md](M4B_MEMORY_SYSTEM.md)。


M4-B2 第二增量 / M4-B3 基础冲突管理：上一增量 Windows CI 137/137 通过。扩展本地提取语法、普通偏好词库和色彩分类；较新明确陈述更新同主题自动记忆，手动确认保持优先。持久化每角色消息处理游标，防止重复回放和旧记忆复活。仍不使用额外云端提取请求，复杂自由文本理解、跨主题语义合并、记忆有效期、归档及动态 Token 预算尚待后续。M4-A 和 M4-B 本机验收继续延后。


M4-B3 智能管理增量：上一增量 Windows CI 154/154 通过。实现有限同义词归并、兼容迁移归档旧重复自动项、默认 180 天的新自动偏好有效期、明确陈述续期及手动期限保护、可恢复归档、相关性与重要度排序，以及动态记忆 JSON UTF-8 字节预算（2,400 字节，最多 12 条安全上限）。不新增外部请求，不改变原有授权。旧记录不自动批量过期。完整语义向量检索、精确 tokenizer 预算和复杂跨主题冲突仍待开发；Windows 本机验收继续延后。


M4-B4 首个增量：上一轮 M4-B3 Windows CI 162/162 通过。新增有限用户经历、交流偏好、经同角色同会话相邻消息核验的对话经历；记录来源用户和回复 ID，明确区分用户陈述与本机对话证据，不从助手内容推断现实事实。沿用独立授权、归档、删除、上下文预算；相关追问可继承同一会话上一条用户问题。有限词库/规则仍不是完整语义理解，不改写基础人格。M4-A/M4-B 本机验收仍延后。


M4-B5 首个增量：M4-B4 CI 177/177 通过。新增独立角色成长表、默认关闭的学习和应用授权、四个有界表达维度、60 天内三个不同 UTC 日期同方向证据渐进调整、消息游标、成长历史、暂停、撤销及重置。接入聊天提示和本地关怀措辞，保持基础人格及规则引擎不变。成长与记忆开关独立，未增加云端调用；固定规则不是完整自主性格演化。Windows 本机验收继续延后。


M4-B 智能化收尾第一增量：M4-B5 CI 183/183 通过。扩展本地自然语言、同义词、意图与共享交流证据；新增独立默认关闭的 Qwen JSON 辅助分句选择，双授权、本地原文校验、180输出Token及5秒超时。不扩大自动保存主题范围，不发送历史或记忆库，失败继续正常聊天。完整语义向量检索和开放域提取仍待开发；实际 Windows/Qwen 验收继续延后。


M4-B6 第二增量：上一增量 CI 200/200 通过。新增独立授权的开放词汇明确偏好、Qwen 语义查询扩展（仅发送当前问题，非向量检索）、共享每日每角色20次额外请求预算和每轮一次限制、固定样本质量评估及反向成长证据。仍不支持任意私人事实自动采集，不保证敏感信息筛选完备；实际模型效果、成本与Windows界面待验收。


## Current implementation state (2026-12-01)

| Milestone | Code status | Acceptance boundary |
|---|---|---|
| M0–M3 | Implemented | User acceptance recorded in historical sections |
| M4 | Implemented candidate | M4 P1/environment and real Windows/Qwen checks remain deferred; see M4 freeze/debt documents |
| M5 | Voice code candidate complete | CI Run 46550603431 passed 393/393; real Windows audio devices, live Beijing ASR/TTS, mainland network and provider data terms remain unverified |
| M6-0 | Repository audit and 3D technical plan complete | No 3D runtime or model asset added |
| M6-1A | Isolated WebView2 preview/runtime probe implemented | CI Run 46557833977 passed 396/396; real Windows GUI acceptance pending |
| M6-1B | Original local GLB + WebGL2 subset viewer implemented | CI Run 46578507340 passed 401/401; user confirmed local Windows acceptance; preview menu visible by default in Debug, Release requires `BICHON_M6_3D_PREVIEW=1` |
| M6-1C-A | Local WebGL2 performance/capability diagnostics HUD | CI validation in progress; local-only FPS/render-submit/draw-call/triangle/capability readout; no telemetry or remote requests |

### M5 candidate boundary

M5 is frozen at code-candidate level only. Cloud ASR/TTS remain disabled by default. A successful simulated HTTP/CI test is not evidence of real cloud connectivity, Windows microphone/speaker acceptance or privacy approval.

### M6 direction

The accepted product roadmap defines M6 as a single-character 3D technical validation, not a memory or proactive-care rewrite. M6 starts with an isolated offline-first preview window and a local GLB. The existing transparent 280×360 DIP PNG window remains the production fallback and is not replaced until WebView2 composition, transparency, hit-testing, integrated-GPU performance and runtime deployment are proven on Windows.

See [M6 3D technical spike plan](M6_3D_TECHNICAL_SPIKE.md). M6-0 is documentation and repository inspection. M6-1A adds a separate opaque preview window and fail-closed Runtime probe. M6-1B adds an original local GLB sample, a limited WebGL2 viewer, a C# GLB inspector and automated asset checks. The preview remains developer-only; there is no production MainWindow 3D integration. M6-1B CI Run 46578507340 passed 401/401 and the user confirmed local Windows acceptance. M6-1C-A adds local-only WebGL2 performance and capability diagnostics; complete glTF loader comparison remains pending.


## 15. M6-3 / M6-4 current implementation status（2026-12-03）

| Increment | Code / CI status | Acceptance boundary |
|---|---|---|
| M6-3A | Local GLB import, resource budgets and isolated preview implemented; latest regression CI Run 47069201861 passed 455 .NET / 14 Node tests | User explicitly deferred real Windows import/preview/offline/soak acceptance; still pending |
| M6-3B | Production transparent MainWindow GLB runtime, GLB-only role selection, PNG fallback/retry and lifecycle cleanup implemented | Real Windows role switching, restart, transparency, drag/rotation, offline and failure-recovery acceptance still pending |
| M6-3C | Complexity and compatibility tests cover geometry, skin, animation, Morph, Sparse Accessor, Schema v2 migration, material textures/samplers and node graph | Automated CI passed; does not prove real-world model visual compatibility |
| M6-4 | Local performance diagnostics and 60-second snapshots implemented; local log rotates at 5 MiB | AMD/Intel target-device measurements and 30-minute soak not yet run |

The latest Windows CI Run 47069201861 passed Debug / Release / Publish, 455 .NET tests, 14 Babylon.js Node tests, and static GLB/runtime asset checks with 0 warnings / 0 errors. See [M6_3A_GLB_IMPORT_AND_SECURITY.md](M6_3A_GLB_IMPORT_AND_SECURITY.md), [M6_3B_PRODUCTION_GLB_RUNTIME.md](M6_3B_PRODUCTION_GLB_RUNTIME.md), [M6_3D_TECHNICAL_SPIKE.md](M6_3D_TECHNICAL_SPIKE.md) and [M6_4_PERFORMANCE_ACCEPTANCE.md](M6_4_PERFORMANCE_ACCEPTANCE.md).

No M6-3A / M6-3B real-device acceptance is inferred from CI. The next technical gate is M6-4 reference-device performance and soak measurement, followed by consolidated real Windows acceptance.


## 16. M6 当前状态（2026-12-04）

- M6-2C：用户已确认实机验收通过。
- M6-3A/3B/3C：代码与自动化回归已进入 main；M6-4 现场测试确认了部分用户 GLB 生产切换场景，但 GLB 导入软提示、损坏文件拒绝/清理及故障注入等专项仍未单独全部验证。
- M6-4：用户明确确认目标 Windows 设备性能与长时间运行验收通过。设备没有独立显卡；约 64 分钟本地日志和其余现场测试已通过用户确认；用户决定不再追加上传资料。没有记录或推断未提供的 GPU 型号、驱动及专用/共享显存数值。
- M6-5A：代码侧整体集成审查完成，覆盖 MainWindow、角色管理、聊天/身份关联、托盘生命周期、WebView2/Babylon renderer 和资源释放。审查发现独立预览映射整个角色库目录的权限范围问题，已在 M6-5B 修复。
- M6-5B：进行中。已收紧独立预览为当前角色 GUID 目录，并以 session allowlist 仅允许 model.glb；补充 staging 清理与资源请求拒绝测试。Windows CI Run 47251454667 已通过（455 .NET / 18 Node；Debug/Release/Publish 成功，0 .NET warnings/errors）。合并前最新 PR Windows CI Run 47251933056 已通过（455 .NET / 18 Node，Debug/Release/Publish 成功，0 .NET warnings/errors）。已完成 M6-5C 技术选型：继续采用 WPF + WebView2 + 本地 Babylon.js，不重写为 WPF Viewport3D；M6-5B 继续验证 WebView2 进程失败、WebGL context-loss 超时、快速角色切换和 renderer 释放。
- 不把 M6-5A 的代码审查或 CI 通过等同于 WPF/WebView2 故障注入全部通过；未执行的项目继续明确标记。


## 17. M6-5 收口与 M7 当前状态（2026-12-04）

- M6-5 已按综合集成回归与技术选型审查目标关闭：M6-5A 代码审查、M6-5B 首批资源隔离/清理加固、M6-5C 渲染器选型和 M6-5D 文档同步均完成。
- M6-5B 的新增代码与测试通过 Windows CI；生产 WebView2 process failure、强制 WebGL context-loss 超时、损坏/删除模型重启恢复等人为故障注入没有执行，作为明确延期风险保留，不标记通过。
- PR #2 已合并（M6 集成回归/安全加固）；PR #3 已合并（M7-0 模型产品化盘点）。
- M7-0 已完成：确认当前 GLB 导入、预览、生产显示和授权字段已存在；主要缺口是 per-avatar scale/position/orientation Transform 未持久化，预览和生产未共享同一变换配置。
- M7-1 已合并（PR #4，cd7ab36a），AvatarProfile schema v3 → v4，增加经过校验的 ModelTransform；Windows CI Run 47255028314 通过（464 .NET / 18 Node，Debug/Release/Publish 成功，0 .NET warnings/errors）。下一项：M7-2，独立预览 Transform 控件与保存/重置/取消。


## 18. M7-2 预览 Transform 控件（2026-12-04）

- M7-1 已合并（PR #4，commit cd7ab36a），AvatarProfile schema v4 已支持经过校验的 ModelTransform；464 .NET / 18 Node 测试通过。
- M7-2 正在实现独立 GLB 预览中的实时缩放、归一化 XYZ 偏移和 Y 轴旋转。
- 预览保存调用 AvatarCatalogService.UpdateModelTransform；恢复自动适配为 identity；取消/关闭不保存；原始 GLB 文件保持不变。
- Babylon 预览使用模型 root/pivot 层应用变换，不改写 GLTF 节点动画轨道，尽量保持 animation、skin 和 Morph 语义。
- M7-2 已合并（PR #7，commit 6f7ae467），Windows CI Run 47276809315 通过：466 .NET / 27 Node，Debug/Release/Publish 成功。M7-3 随后完成并合并（PR #8）；不把自动化 CI 等同于实机视觉/动画验收。
- M6-5 额外 renderer teardown/resource-request guard 已由 PR #5 合并（commit 2c8411e9），CI 通过；人为终止 WebView2 和强制 WebGL context-loss 的实机故障注入仍明确延期。


## 19. M7-3 生产桌宠应用 Transform（2026-12-04）

- MainWindow 根据当前 AvatarProfile 读取 ModelTransform，并将规范化数值传给生产 Babylon runtime；runtime 在首帧前对 GLB 模型 root/pivot 应用 Scale、XYZ normalized offset 与 Y 轴旋转。
- 生产 root/pivot 保留原始 GLTF 节点局部变换，不重写 animation、skin、Morph track；resize 使用原始模型 bounds，避免重新 fit camera 抵消用户 Scale。
- WebView2 初始化结束后重新读取 catalog，防止启动期间保存的新 Transform 被旧快照覆盖。
- 保存当前活动角色的 Transform 后，AvatarManagerWindow 回调 MainWindow3DRenderer 即时更新；非活动角色在下次切换时生效。取消/关闭不触发保存或生产更新。
- M7-3 代码已进入独立分支，Windows CI 尚待执行；用户实机视觉与动画验收未执行，不标记通过。
- 下一项 M7-4：模型能力摘要与资源/动画信息展示。


## 20. M7-3 收口与 M7-4 当前进度（2026-12-04）

- M7-3 已合并（PR #8，commit 3420f1a8）。Windows CI 通过 466 .NET / 29 Node 测试，Debug/Release/Publish 成功；未把 CI 视为真实用户 GLB 的现场视觉/动画验收。
- M7-4 正在实现独立 GLB 预览中的模型能力摘要：静态 GLB 结构、动画/通道、骨骼/关节、Morph、图像和估算资源占用。
- Babylon runtime 在模型加载成功后上报网格、顶点、三角面、材质、纹理和动画组名称；共享 MorphTargetManager 只计数一次。
- 资源估算明确标记为静态估算而非实测显存；运行时能力数据只描述 Babylon 当前加载模型。
- 新增 .NET formatter 测试与 Node runtime diagnostics 测试。PR #9 已合并（commit 20694d26）；Windows CI Run 47292047721 通过 472 .NET / 31 Node 测试，Debug/Release/Publish 与资源检查全部通过，0 .NET warnings/errors。真实 GLB UI 与资源估算现场验收仍未执行。


## 21. M7-5 兼容性与整体回归（2026-12-04）

- M7-5 已开始：新增共享 Babylon model transform root/pivot 模块，预览和生产 runtime 共用同一 attach/apply/dispose 实现。
- Node NullEngine 测试覆盖 GLTF root authored position/rotation/scaling 不变、居中 pivot 的世界坐标抵消、统一 scale/XYZ offset/Y rotation，以及释放时 detach 原始模型节点。
- AvatarCatalogService 新增多用户 GLB 角色 Transform 隔离与重载测试，确保每个角色只持有自己的显示设置。
- 既有回归继续覆盖 schema v1/v2/v3 迁移、PNG fallback、内置双 LOD、GLB 资源预算、skin/animation/Morph 结构、session 资源 allowlist 和 renderer lifecycle。
- Windows CI Run 47293741889 通过 473 .NET / 35 Node 测试，Debug/Release/Publish 成功，0 .NET warnings/errors。真实用户 GLB 动画/skin/Morph 播放、预览与生产一致性、重启恢复和目标设备视觉/性能仍未实机验收；PR #10 待合并。

## 22. M7-5 自动化回归收口（2026-12-04）

- PR #10 已合并（merge commit 8cd07d89）；合并前 PR CI 与合并后 main CI 均通过。
- 自动化结果：473 .NET / 35 Node，Babylon bundle、JavaScript/GLB、WebView2 target framework、Debug/Release/Publish 全部通过，0 .NET warnings/errors。
- 预览和生产 runtime 现共用 Babylon Transform root/pivot attach/apply/dispose 模块；NullEngine 回归原始 GLTF root 局部变换与节点释放语义。
- 双角色 Transform 独立持久化与重载已加入 AvatarCatalogService 测试。
- 仓库内真实 Bichon GLB 动画加载 smoke test 已合并；它不包含 skin/Morph。用户 GLB skin/Morph 联合播放、预览与生产一致性、重启恢复、离线 PNG fallback、透明窗口观感与目标设备资源表现仍需现场验收，不标记为通过。

## 23. M7-5 真实 GLB 动画加载回归（2026-12-04）

- PR #12 已合并（commit b04250e3）；在 Babylon NullEngine 中加载仓库真实 Bichon GLB。
- 验证 GLB animation group、targeted nodes、原始局部变换及共享 Transform pivot 层级；动画组启动并执行 Scene render。
- CI Run 47297165938：473 .NET / 36 Node 全部通过，Debug/Release/Publish 成功，0 .NET warnings/errors。
- 该内置模型没有 skin/Morph；真实用户 GLB 的 skin/Morph、预览/生产一致性和目标设备体验继续列为现场验收。

## 24. M7-5 skin / joint animation / Morph GLB 集成测试（2026-12-04）

- PR #13 已合并（commit 96a6b92c）。
- 新增真实 GLB loader 集成测试：程序化构造 GLB 2.0，包含 JOINTS_0 / WEIGHTS_0、2-joint skin、joint rotation animation 和 1 个 Morph target。
- Babylon glTF Loader + NullEngine 实际导入后，确认 skeleton、2 bones、animation group、MorphTargetManager 在共享 root/pivot 下保留；动画启动和一次 Scene render 成功。
- Windows CI Run 47298154986 通过 473 .NET / 37 Node；Debug/Release/Publish 成功，0 .NET warnings/errors。
- 合成 fixture 不替代真实用户 GLB 在目标 Windows 设备上的复杂资源、长时动画、视觉一致性和性能验收。

## 25. M7-5 目标设备验收执行材料（2026-12-04）

- 新增 docs/M7_5_FIELD_ACCEPTANCE_CHECKLIST.md，并在 README 开发文档区建立入口。
- PR #16 已合并（commit `77f8b595`）；合并后 main Windows CI Run 47299773516 通过 473 .NET / 37 Node，Debug/Release/Publish、Babylon bundle、GLB 检查和 WebView2 target framework 全部通过，0 .NET warnings/errors。该 PR 合入的是现场执行材料，现场测试仍未执行。
- 覆盖历史 catalog/PNG、双 LOD、用户 GLB 导入、能力摘要、Transform 预览保存与取消、生产一致性、重启恢复、animation/skin/Morph 联合播放、离线和资源释放。
- 清单要求目标设备证据和本地模型 hash；无需把用户 GLB 或个人诊断日志上传到 GitHub。
- 现场验收未执行项仍标记为未执行。


## 26. M8-0 Rig Profile 与角色专属动画映射盘点（2026-12-04）

- M7-5 自动化回归与目标设备验收清单已合并；真实用户 GLB 的目标设备验收仍单独保留。
- 现有 PetBehaviorEngine 已提供 Idle、Greeting、Happy、Excited、Sleepy 五种语义状态；PetBehaviorPresentationResolver 将状态映射到当前 WPF 整图动效。
- GLB 预览可枚举并手动播放 animation groups；生产 Babylon runtime 当前仅优先播放名称为 Idle 的动画组，否则选择第一个动画组。
- AvatarProfile 已有 PersonaProfile 与 ModelTransform，尚无 per-avatar animation map；M8 首版只把语义状态映射到模型已有 animation group，不做自动骨骼重定向。
- M8-0 计划文档已建立；M8-1 数据层实现随后进入 PR #15。

## 27. M8-1 AvatarRigProfile schema v5（2026-12-04）

- AvatarProfile 新增 AvatarRigProfile，按角色存储 Idle/Greeting/Happy/Excited/Sleepy 五个 animation group 名称。
- AvatarCatalogService.CurrentSchemaVersion 提升到 v5；v4 → v5 自动迁移为空映射，保留原有 ModelTransform、Persona 和模型文件。
- AvatarRigProfileValidator 将缺失/超长/含控制字符的持久化名称安全归一化为空；显式更新拒绝超长和控制字符名称。
- UpdateRigProfile 只允许用户导入的 GLB 角色，拒绝内置比熊和图片角色；保存失败时回滚内存数据。
- 新增 catalog migration、双角色隔离、内置/图片角色保护和 validator 测试。PR #17 已合并（commit d79a6c75）；Windows CI Run 47303863158 通过 483 .NET / 37 Node，Debug/Release/Publish 成功，0 .NET warnings/errors。
- M8-1 数据层完成；M8-2 预览映射 UI 与试听已在 PR #18 合并；M8-3 生产行为状态驱动播放仍待实施。


## 28. M8-2 预览动作映射与试听（2026-12-04）

- PR #18 已合并（commit 580e7e75）。
- 独立 GLB 预览从 Babylon modelLoaded 的真实 animation group 列表填充 Idle、Greeting、Happy、Excited、Sleepy 五个状态下拉框；不自动猜测或创建动画。
- 每个状态可单独试听；试听只改变当前预览播放，不写入 catalog 或原始 GLB。
- 已保存但当前模型不存在的旧映射以红色缺失项保留；用户可以明确清除。没有动画组的静态模型不会被伪造动画。
- 新增 AvatarCatalogService.UpdateModelPresentation，Transform 与 Rig Profile 通过一次 catalog 保存提交；失败时两者一起回滚。
- 新增持久化重载、只读 catalog 回滚、无效映射和内置/图片角色保护测试。
- Windows CI Run 47306572151 通过 487 .NET / 37 Node，Debug/Release/Publish 成功，0 .NET warnings/errors。
- M8-3 生产桌宠行为状态驱动尚未实现；真实用户 GLB 试听和目标设备播放体验仍需现场验收。


## 29. M8-3 生产行为状态驱动（2026-12-07）

- MainWindow 将 PetBehaviorEngine 状态和活动角色 RigProfile 传递给 MainWindow3DRenderer，生产 Babylon runtime 按每个 GLB 角色的配置播放对应 animation group。
- 未映射/失效映射安全回退到角色 Idle 映射、名称为 Idle 的组或首个组；无动画模型保持静止。
- Idle / Sleepy 循环，Greeting / Happy / Excited 单次播放；重复瞬态交互重新开始动作。
- 模型/LOD 替换后重新应用最新状态；revision 防止快速状态变化时迟到的旧请求覆盖新状态；替换失败恢复旧模型状态，释放后停止动画并拒绝迟到更新。
- 新增 Node 行为动画控制器测试，覆盖映射/回退、瞬态与循环播放、LOD 替换、旧 revision、实时 Rig Profile 更新、替换失败恢复及 dispose。
- PR #20 已合并（commit `a3f9ec80`）；最终 PR-head CI Run 47726341228 与合并后 main CI Run 47726618760 均通过 487 .NET / 47 Node，Debug/Release/Publish 成功，0 .NET warnings/errors。生产 runtime bundle 已由 CI 生成并提交（`d389e94a`）。真实用户 GLB 的目标设备动画体验仍独立待验收。
- M8-3 自动化通过后进入 M8-4 兼容性回归；真实用户 GLB 目标设备动画体验仍独立待验收。


## 30. M8-4 行为动画兼容性回归补强（2026-12-07）

- 新增真实 GLB 与合成 skin/joint animation/Morph GLB 的 NullEngine 集成覆盖，使用生产同源的 behavior animation controller 按 RigProfile 启动动画，而非测试中直接调用 AnimationGroup.start。
- 验证角色行为动画与 M7 shared Transform root/pivot、原始 GLTF 节点局部变换、skin、joint animation 和 Morph 组合共存。
- schema 迁移、角色配置隔离、PNG-only、内置双 LOD、persona 与 Transform 的既有回归继续作为兼容基线。
- PR #21 已合并（commit `4e0add80`）；PR CI Run 47727139718 与合并后 main CI Run 47727588403 均通过 487 .NET / 47 Node，Debug/Release/Publish 成功，0 .NET warnings/errors。
- 目标 Windows 设备上的真实用户 GLB 播放、长时稳定性和视觉表现仍需现场验收。

 
## 31. M8 自动化收口与现场验收边界（2026-12-07）

- M8-3 PR #20（commit `a3f9ec80`）和 M8-4 PR #21（commit `4e0add80`）已合并；PR #22 文档收口提交 `7720ea50` 已合并。
- PR #20 final-head CI Run 47726341228、main CI Run 47726618760、PR #21 CI Run 47727139718、main CI Run 47727588403、PR #22 CI Run 47728019506、main CI Run 47729897846 全部通过 487 .NET / 47 Node，Debug/Release/Publish 成功，0 .NET warnings/errors。
- M8 自动化覆盖已包含五种行为状态映射、fallback、循环/单次播放策略、快速状态 revision、LOD/模型替换、实时 Rig Profile 更新、真实 Bichon GLB，以及含 skin/joint animation/Morph 的合成 GLB。
- 新增 `docs/M8_FIELD_ACCEPTANCE_CHECKLIST.md`，作为目标 Windows 设备现场验收依据；真实用户 GLB 的实际视觉、动画节奏、角色映射隔离、离线和长时稳定性仍待执行，不由 CI 推断通过。
- M9 开放角色生态仍为远期、未排期项目；在本地模型导入和角色运行体验完成现场验收前，不提前引入云端社区、账号或商店。
