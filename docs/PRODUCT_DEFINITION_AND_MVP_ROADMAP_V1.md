# AI Desktop Companion 产品定义与渐进式 MVP 路线图 V1.0

- 文档状态：已确认的产品方向与开发基线
- 基线日期：2026-11-27
- 当前仓库：`wenzhong0606-dev/DesktopPet`
- 当前工程名：`BichonDesktopPet`（暂不改名，待产品成熟后评估）
- 当前运行平台：Windows 10/11 x64
- 当前技术基线：.NET 10 / WPF

## 1. 一页产品定义

### 1.1 产品定位

AI Desktop Companion 是一个运行在 Windows 桌面上的可定制 AI 桌面伙伴平台。用户可以选择平台角色，也可以逐步导入自己拥有合法使用权的角色模型；伙伴通过外观、动作、表情、声音和 AI 对话与用户互动。

比熊是第一个示范角色，不是平台唯一角色，也不限制未来角色类型。

### 1.2 产品愿景

让用户拥有一个能够长期存在、保持身份连续性、记住共同经历并通过自然互动逐渐形成独特个性的数字伙伴。角色外观可以更换，但个体身份、记忆和关系应保持连续。AI 是认知引擎，不是伙伴本身；用户陪伴它，记忆与成长由长期互动自然形成。

### 1.3 核心产品原则

1. **每阶段可运行**：每个里程碑必须交付可编译、可启动、可体验、可验收的独立版本。
2. **小步交付**：只实现当前阶段验证用户价值所必需的能力，不提前建设大型平台。
3. **保护已验收成果**：新增功能不得破坏现有图片桌宠展示和既有交互。
4. **角色开放**：产品不限定比熊；角色类型、外观和来源可以逐步扩展。
5. **能力诚实**：模型没有骨骼或动画时，只承诺静态展示；不声称任意模型可自动获得完整动作。
6. **角色能力驱动行为**：AI 只能选择角色已声明并经程序允许的动作，不直接执行任意代码。
7. **隐私优先**：基础桌宠离线可用；云端 AI、麦克风和语音功能均由用户主动启用。
8. **渐进式架构**：提前约定稳定的数据边界和标识，不提前实现尚未需要的通用引擎。
9. **独立个体**：每个伙伴拥有稳定且持久的身份 ID；外观模型与个体身份分离。
10. **自然成长**：记忆和成长来自长期互动，不提供好感度、成长等级等数值化养成控制。
11. **连续性优先**：程序重启、外观更换或 AI Provider 更换，不应轻易中断个体记忆。
12. **非操纵性陪伴**：不得用假装受伤、孤独或责怪用户的方式强迫互动；用户始终拥有隐私和互动边界控制权。

## 2. 目标用户与主要需求

- 希望在 Windows 桌面上拥有轻量陪伴角色的用户。
- 喜欢不同动物、虚拟人物或原创角色的用户。
- 希望上传自己制作、购买或获授权模型的创作者。
- 希望与桌面伙伴进行文字、语音和动作互动的用户。

主要任务（Jobs to be Done）：

1. 在桌面上显示并管理自己喜欢的角色。
2. 轻松移动、隐藏、恢复和配置桌宠。
3. 让角色对点击、拖动、语音或文字作出恰当反应。
4. 在角色支持的范围内调用专属动作。
5. 导入个人模型并逐步配置角色名称、人格、声音和动作能力。

## 3. 角色体系与数据边界

### 3.1 角色类型

平台未来可以支持但不限于：

- 四足犬类：比熊、边牧、金毛、柴犬等。
- 猫科及其他常见动物：猫、兔子、狐狸等。
- 爬行动物：蜥蜴、变色龙、乌龟等。
- 人形角色：成年女性、成年男性、动漫风格人物等。
- 其他原创生物或用户自定义角色。

以上是产品方向，不代表首版全部实现。

### 3.2 角色的四个独立维度

1. **外观（Appearance）**：图片或 3D 模型、材质、服装和配饰。
2. **骨骼与动作能力（Rig & Capabilities）**：骨骼类型、可用动作、表情和动作资源。
3. **人格与声音（Persona & Voice）**：名称、性格、语气、声音配置。
4. **AI 交互（AI Interaction）**：意图理解、对话、记忆和行为决策。

这四个维度应保持解耦。模型决定外观；Rig 和动作能力决定可执行的运动；人格决定表达风格；AI 负责理解用户并提出受约束的行为建议。

### 3.3 角色能力约束

- 四足动物、人形、爬行动物使用不同的 Rig Profile。
- 不同角色可以声明不同动作集合。
- AI 只能调用角色清单中存在、运行时已加载且通过校验的动作。
- 不支持的动作应转为自然语言回应或替代动作。
- 不允许把简单节点旋转冒充复杂的打滚、握手、走路等真实动作。

### 3.4 角色包的渐进式约定

未来角色包可逐步包含：

- 稳定的角色 ID、显示名称、版本。
- 角色类型和物种/形态标识。
- 资源入口及授权/来源声明。
- 展示类型（当前图片；未来 3D）。
- 可选 Rig Profile。
- 可选动作和表情能力清单。
- 可选人格、声音和用户偏好配置。

MVP 阶段不实现完整角色包市场或复杂插件系统。先采用简单、可版本化的本地 JSON 清单。

## 4. 当前真实基线（M0）

用户已确认：图片形式的桌宠展示已经完成。

截至 2026-11-27 对 `main` 分支的代码检查，仓库已有：

- .NET 10 WPF 应用与 Core 类库。
- 280 × 360 DIP 透明、无边框桌宠窗口。
- PNG 图片加载和图片缺失时的矢量备用显示。
- 鼠标拖动和窗口位置本地保存。
- 单击反馈、双击礼物反馈。
- 雪花和装饰灯效果。
- 系统托盘显示入口及雪花、装饰灯、音乐、退出操作。
- 本地 JSON 设置读写。
- 可选音乐播放接入（素材不存在时不可播放）。
- Core 默认设置测试。

仓库的图片资源路径 `assets/characters/bichon/base/bichon-idle.png` 已存在于 Git 树中。资源文件实际大小与早期准备文档中的预期大小不一致，因此文件完整性与 Windows 实际视觉显示仍须在本地验收。不得继续使用“等待上传”的旧状态描述。

注意：上述是代码和仓库结构检查，不等同于本轮已在 Windows 上重新编译、启动和完成视觉测试。M0 的用户验收状态以用户实际运行结果为准。

## 5. 渐进式 MVP 路线图

### M0 — 图片桌宠展示（当前基线）

**目标**：保留已经完成的图片桌宠展示。

**状态**：用户确认图片桌宠展示已完成；仓库已有图片加载实现和 PNG 文件。

不因平台方向升级而重做 M0。

### M1 — 可日常使用的图片桌宠 V1.0

**状态：完成；用户已确认本机验收通过。**

**目标**：补齐当前图片桌宠作为日常 Windows 应用所需的最小体验。

优先核对并补齐：

- 明确的托盘显示/隐藏入口。
- 简洁的设置窗口：置顶、雪花、装饰灯、音乐等已有选项。
- 设置变更即时生效并持久化。
- 明确的退出与资源释放。
- 基础异常记录和可诊断的设置读写失败。
- 修正 README、资产清单和运行说明中的过期状态。
- 增加关键设置和状态行为测试。

不在 M1 加入多角色、AI、语音或 3D。

**交付物**：可独立运行、离线可用的图片桌宠 V1.0。

### M2 — 多图片角色管理

**状态：已完成；用户已明确确认 M2 验收通过。**

交付范围：

- 本地角色列表与版本化角色清单。
- 导入 PNG/JPG/JPEG/BMP 图片，角色名称和类型元数据。
- 切换、删除自定义角色、恢复比熊默认角色。
- 选择状态持久化；内置比熊不可删除。
- Windows CI 通过，用户本机完成导入、切换、删除和重启恢复验收。

**交付物**：可运行的多图片角色桌宠。M2 已关闭，后续功能必须保持其回归兼容。

### M3 — 轻量行为与宠物人格系统

**状态：M3 全部验收通过（用户确认，2026-11-27）。** [M3-B run #179](https://github.com/wenzhong0606-dev/DesktopPet/actions/runs/45950812579)

**目标**：让每个角色不仅能响应用户操作，而且拥有独立身份、性格和表达方式。

M3-A：行为状态与整图轻量反馈

- 平台无关的 Idle、Greeting、Happy、Excited、Sleepy 状态机。
- 启动/唤醒欢迎、点击开心、礼物/快速连续点击兴奋。
- 60 秒无交互进入困倦；临时状态结束后回到待机。
- WPF 对整张静态角色图片执行轻微呼吸、弹跳、摇摆效果。

M3-B：每只宠物独立的人格资料

- 独立的 \`PersonaProfile\`，与角色图片和行为状态机解耦。
- 名字、昵称、自称、用户称呼、物种、品种/子类型。
- 最多 3 个性格特征、语言风格、回应长度、表情符号频率、最多 5 条口头禅。
- 角色管理器提供人格编辑窗口；内置角色和导入角色均可编辑。
- 角色清单从 schema v1 安全迁移到 v2，保留 ID、图片和现有选择设置。
- 本地规则模板根据角色人格与行为状态轮换文案，减少重复回应。

**能力边界**：M3-A/M3-B 的文案仍由本地规则和模板生成。M3-C 只建立独立个体身份、互动事件本地存储和 Qwen Provider 基础，不发送 AI 请求，不提供聊天 UI，也不实现记忆提取或人格成长。真正的自然语言理解留在 M4-A；长期记忆和成长留在 M4-B。

**交付物**：每只图片桌宠都拥有独立身份、性格和基础交流风格，同时保留离线可运行能力。

### M4-A — AI 认知与文字交流

**目标**：用户可以与一个具有稳定身份和初始人格的伙伴自然交流。

范围：

- 简洁的文字输入和回答 UI。
- 默认使用 Qwen `qwen-plus`，通过 `IAiChatProvider` 保持服务商可替换。
- 上下文构建器按需组合核心人格摘要、当前状态、最近对话和相关经历；不在每次请求中发送完整档案。
- 对话请求明确显示云端数据边界；没有 API Key 或网络不可用时，现有桌宠仍可离线运行。
- AI 只能输出受约束的行为意图，动作必须经过角色能力清单和本地白名单校验。
- 网络失败、额度不足和超时均有降级提示。

**交付物**：能够理解用户文字并保持个体身份表达的第一版 AI 伙伴。

### M4-B — 自然记忆与人格成长

**目标**：让伙伴从长期互动中形成连续记忆和逐步变化的成长人格。

范围：

- 事实、经历、关系、短期上下文等不同记忆类型。
- AI 对互动进行重要性判断；低价值内容不长期保存。
- 本地记忆检索，只把与当前话题相关的记忆放入上下文。
- 周期性整理记忆，生成可审查的摘要；不携带全部聊天历史。
- 成长人格以缓慢、可追溯的方式更新，保持核心人格稳定，避免一次对话造成突变。
- 用户不直接设置好感度或成长等级；用户仍可暂停记忆、查看和删除个人数据。

**交付物**：能够记住共同经历、保持关系连续性并逐渐形成个体差异的 AI 伙伴。

### M5 — AI 语音交互

**目标**：让用户通过语音与角色交流。

范围：

- 用户主动触发的按住说话（Push-to-talk）。
- ASR 语音识别。
- TTS 语音合成。
- 文字、语音、角色动作协调。
- 麦克风权限、音量、错误和费用提示。

默认不启用常驻监听或自动唤醒。

**交付物**：支持主动语音输入和语音回答的桌宠。

### M6 — 单角色 3D 技术验证

**目标**：以一个正式角色验证 Windows WPF 桌面环境中的实时 3D 可行性。

范围：

- 加载一个真实 GLB/glTF 模型。
- 实时旋转、缩放和渲染。
- 一个待机动作和一至两个互动动作（模型资源具备时）。
- 透明窗口、鼠标交互和资源释放验证。
- 在目标 AMD/Intel 集成显卡设备上测量性能。

候选方案可包括 WebView2 + Babylon.js，但必须通过小型技术验证后再决定，不提前承诺最终 3D 引擎。

**交付物**：可运行的单角色 3D 桌宠技术样机。

### M7 — 用户 3D 模型导入

**目标**：让用户把自己合法拥有或获准使用的模型放到桌面。

首版优先支持 GLB/glTF 静态模型：

- 文件导入和本地存储。
- 文件大小、格式、网格、材质和纹理检查。
- 模型预览、缩放和位置调整。
- 角色名称及来源/授权声明。
- 清楚区分静态展示、内嵌动画和可绑定 Rig 的模型。

VRM、FBX、OBJ 等格式按需求逐步增加；必要时通过 Blender 转换。没有 Rig 的模型不承诺自动获得完整动画。

**交付物**：用户可导入并展示自己的静态 3D 角色。

### M8 — 角色 Rig 与动作能力扩展

**目标**：逐步支持不同身体结构的动作。

按实际角色需求建立独立 Rig Profile，例如：

- Quadruped Dog
- Quadruped Cat
- Reptile
- Humanoid

先为一个目标 Rig 完成可验证的动作集，再评估动画重定向和自动绑定。不同物种不得强行共用同一套动作。

**交付物**：至少一个经过验证的 Rig Profile 和角色动作集；后续类型逐步增加。

### M9 — 开放角色生态（远期，暂不排期）

可能范围：

- 用户创作与分享角色。
- 角色动作包。
- 官方/社区角色库。
- AI 辅助角色配置。
- 服装、配饰和人格模板。

只有在本地导入和角色运行体验成熟后，才评估云端社区或商店。

## 6. 渐进式技术架构

当前阶段保留 .NET 10 WPF，不进行技术栈重写。

逐步演进的模块边界：

1. **Desktop Shell**：WPF 窗口、托盘、桌面交互、设置和生命周期。
2. **Avatar Presentation**：当前图片展示；未来通过独立适配层增加 3D。
3. **Avatar Manifest**：角色稳定 ID、资源、版本和能力声明。
4. **Behavior / Action Registry**：可用行为及其运行时校验。
5. **Companion Identity & Memory**：独立身份、初始人格、成长人格、互动经历和本地记忆。
6. **AI Provider Adapter**：可替换 AI 服务，当前默认 Qwen `qwen-plus`。
7. **Voice Adapter**：后续接入 ASR/TTS。
8. **Local Storage**：本地设置、角色元数据、个体身份和记忆。

### 现在需要保持稳定的约定

- 稳定的角色 ID。
- 角色清单的版本字段。
- 展示资源与行为能力分离。
- AI 指令必须经过白名单和角色能力校验。
- 本地数据路径和隐私边界明确。

### 现在不建设的系统

- 通用跨物种骨骼/动作重定向引擎。
- 自动 Rig 服务。
- 角色市场和交易系统。
- 云端账号及同步系统。
- 常驻麦克风监听。
- 多智能体系统。
- 跨平台客户端。
- 复杂插件或微服务平台。

## 7. 隐私、安全与授权

- 基础图片桌宠必须在断网时可运行。
- 不默认上传本地模型或用户文件。
- AI 云端调用应告知用户会发送哪些文本或数据。
- 麦克风仅在用户主动授权和启动语音功能后使用。
- 用户应能查看、关闭和删除本地保存的偏好/记忆。
- 用户导入模型时应确认拥有合法使用权。
- 分享或分发模型时必须检查原作者授权、二次修改和再分发限制。
- AI 只能发出应用定义的动作意图，不能执行任意系统命令、脚本或文件操作。

## 8. 性能与兼容性原则

- 当前目标是 Windows 10/11 x64。
- 当前用户设备为 AMD/Intel 图形环境、32GB 系统内存；不能假设存在 NVIDIA CUDA。
- 图片版本应保持轻量、低资源占用。
- 3D 技术验证必须在目标设备上实测帧率、内存和窗口透明效果。
- 3D 引擎选择以实测结果为准，不以理论功能清单为准。

## 9. 版本和验收规则

版本建议：

- M0：当前图片展示基线。
- M1：图片桌宠日常可用版。
- M2：多图片角色版。
- M3：规则行为版。
- M4：AI 文字版。
- M5：AI 语音版。
- M6：3D 技术样机。
- M7：用户 3D 导入版。
- M8：Rig/动作扩展版。

每个里程碑完成必须满足：

1. 代码可编译。
2. 程序可启动。
3. 核心场景通过冒烟测试。
4. 之前已验收的功能没有回归。
5. 文档、版本记录和已知问题同步更新。
6. 对无法在开发环境验证的 Windows 行为，明确交由用户本机验收，不得虚报通过。

任何阶段未达到退出标准，都先修复当前阶段，不进入下一阶段。

## 10. 历史基线与原计划（M3-C 时点）

M0、M1 和 M2 已由用户确认完成。M3-A/M3-B 已实现并通过 Windows CI；M3-C 已通过 Windows Release CI（61/61 测试，0 警告/错误）及用户本机验收。M4-A 才会真正启用 AI 对话，M4-B 再实现自然记忆和成长。 [M3-C run #224](https://github.com/wenzhong0606-dev/DesktopPet/actions/runs/45960178698)

M3-C 已完成代码实现、Windows CI 验证和用户本机验收；M3 正式关闭。验收内容如下：

1. 建立与 AvatarProfile 分离的稳定 CompanionIdentity。
2. 建立 SQLite 本地身份存储和最小互动事件日志。
3. 建立 Qwen `qwen-plus` 的 Provider 接口、配置读取和请求/响应适配。
4. Windows Release CI 已通过：0 警告、0 错误、61/61 自动化测试。
5. 用户本机验证 SQLite 文件生成、角色身份稳定、Qwen 本地配置加载和现有 M1/M2/M3 功能无回归。

M3-C 不发送 AI 请求、不提供聊天 UI、不提取长期记忆、不改变成长人格。M4-A 才启用 AI 文字交流，M4-B 再实现长期记忆与自然成长。

## 11. 尚待后续确认的决策

- 最终产品品牌名和仓库是否改名。
- 3D 运行时的最终技术选择。
- 首个 3D 角色和动作的具体范围。
- AI 服务商已初步确定为 Qwen `qwen-plus`；仍需确认用户侧费用预算和最终设置 UI。
- 角色人格与记忆的默认策略。
- 用户模型导入的格式范围和文件大小上限。
- 是否以及何时开放角色分享。

这些决策在对应里程碑开始前确认，不阻塞当前 M1。


## 12. M4-A 首个交付增量（2026-11-27，历史记录，非当前实现）

M3 已由用户正式确认验收通过。M4-A 开始交付显式文字对话能力。

首个垂直切片包括：
- 桌宠右键菜单和系统托盘均可打开独立聊天窗口。
- 复用现有 Qwen `IAiChatProvider`，仅在用户主动发送消息时联网。
- 上下文包含当前角色人格、伙伴显示身份和当前行为状态。
- 仅保留当前窗口会话中的最近 12 条消息，每条最多 2,000 字符。
- 对话不写入 SQLite；关闭窗口后丢弃本次会话，不实现长期记忆。
- 未配置 API Key 时显示配置指引并禁用发送，桌宠其他能力保持离线可用。
- 网络错误、Provider 错误、取消和超时有明确反馈。

首个增量通过 Windows CI 后，还需用户在 Windows 本机验证聊天窗口、Qwen 实际请求、API Key 缺失时的离线行为和原有功能回归。通过后再继续 M4-A 的持久化策略决策（仍不等于 M4-B 长期记忆）。


## 13. 当前实施状态（2026-11-29，优先于历史记录）

| 阶段 | 实施状态 | 验收边界 |
|---|---|---|
| M0–M3 | 已完成 | 用户已验收 |
| M4-A | 文字对话、SQLite 历史分页、本机时间、活动及可选天气定位已实现 | CI 通过，本机及真实 Qwen 待验收 |
| M4-B | 独立角色记忆、检索、短期状态、有限自然成长及可选云辅助已实现 | CI 通过，不是通用语义记忆 |
| M4-C | 统一主动关怀、持久化额度、免打扰及反馈联动已实现 | CI 通过，本机通知待验收 |
| M4-D1–D4 | 综合回归及稳定性增量已实施 | D4 八次 CI 全部通过，专项及本机测试仍有缺口 |
| M4-D5 | 文档、验收矩阵、技术债务、M5 设计及冻结准备 | 进行中 |
| M5 | 按键语音输入、ASR/TTS 规划 | 尚未实施 |
| M6–M9 | 3D 验证、模型导入、动作能力及远期生态 | 保持规划 |

M4-B 自动记忆、检索及成长分别授权，默认关闭；不设置固定总记忆条数上限，检索受相关性及上下文预算约束。成长不改写核心人格。M4-C 不推断固定作息，不采集输入内容；自动 IP 定位每次天气刷新重新验证，失败不采用历史城市。详细边界见 [记忆系统](M4B_MEMORY_SYSTEM.md)、[环境与关怀](LOCAL_ENVIRONMENT_AND_CARE.md)、[稳定性验收](M4D_STABILITY_ACCEPTANCE.md)。

M4-D5 仅准备功能冻结及 M5 设计，不把 CI 成功等同于本机验收。用户此前延后本机验收，原退出标准仍需明确确认；未完成项目保留，不自动视为通过。M5 不提前引入 3D、常开麦克风或生态平台。

## 2026-11-29 国内网络迁移及 M4 候选审查

本节覆盖此前关于当前运行服务的描述：默认天气及城市搜索改为和风天气（专属 Host、环境变量凭据），未配置时停用，不回退 Open-Meteo。IPLogs 不再实例化，自动 IP 定位暂停，保留手动城市及本地关怀。旧适配器仅保留源码及测试。国内无 VPN 实测、真实账号及授权仍待验收。M5 语音仅完成设计，国内节点优先且不得隐式境外回退。M4-D5 候选审查不等于冻结批准；P1 逐项检查或明确延期仍是实施门槛。参见 M4_TECHNICAL_DEBT_AND_FREEZE.md、QWEATHER_CONFIGURATION.md。


## 14. Current status override (2026-12-01)

This section supersedes earlier historical status tables where they conflict.

| Stage | Current status | Boundary |
|---|---|---|
| M0–M3 | Complete | User acceptance recorded |
| M4 | Candidate implementation complete | Real Windows/Qwen and listed P1/environment checks remain deferred; not all local acceptance is complete |
| M5 | Voice code candidate complete | Latest CI Run 46550603431: 393 passed, 0 failed, 0 skipped. Real Windows audio, live domestic cloud providers, mainland no-VPN connectivity and data-processing terms remain unverified. Cloud voice remains disabled by default |
| M6-0 | Repository and architecture audit complete | No model or production 3D integration |
| M6-1A | Isolated WebView2 preview and Runtime probe implemented | CI Run 46557833977 passed 396/396; real Windows GUI acceptance pending; no Babylon.js/GLB yet |
| M6-1A | Isolated renderer/runtime probe | Next implementation slice |
| M7–M9 | Planned | No implementation implied |

M6 remains the single-character 3D technical validation defined in section 5. It does not mean general memory/care enhancements. The current WPF PNG desktop-pet window remains the production path until the isolated 3D preview proves local GLB loading, offline operation, WebView2/WPF composition, transparency, input, lifecycle and AMD/Intel integrated-GPU performance. See [M6_3D_TECHNICAL_SPIKE.md](M6_3D_TECHNICAL_SPIKE.md).

No third-party model or runtime may be fetched from a remote CDN at application runtime. Any WebView2/Babylon dependency must be pinned, license-reviewed, locally packaged, and have a tested offline runtime recovery path. The M6 spike must not enable network access or replace the existing window before its exit criteria pass.


## 15. Current implementation status override（2026-12-03）

M6-3A local GLB import/resource checks, M6-3B production GLB integration and M6-3C complexity/compatibility automation are implemented. Windows CI Run 47069201861 passed Debug / Release / Publish, 455 .NET tests and 14 Babylon.js Node tests with 0 warnings / 0 errors. This is code/CI status only: the user explicitly deferred M6-3A / M6-3B real Windows acceptance, so transparency, actual user-model rendering, role switching, offline operation, recovery and soak remain unverified.

M6-4 local performance snapshots are implemented. The runtime records FPS, WebGL capability limits and model workload; the host records CPU, working set and private memory to a local-only log. AMD/Intel reference-device performance, GPU memory observation and 30-minute stability testing remain outstanding. See [M6_4_PERFORMANCE_ACCEPTANCE.md](M6_4_PERFORMANCE_ACCEPTANCE.md).


## 16. Current status override（2026-12-04）

M6-4 target-device performance and long-running acceptance is user-accepted. The user reports that the device has no discrete GPU and confirms the remaining manual test scenarios passed; no additional evidence upload is required. The previously reviewed local performance log covered approximately 64 minutes and 64 periodic snapshots. No GPU vendor, driver, or dedicated/shared memory figures are inferred where they were not separately recorded.

The project is now progressing through M6-5 consolidated integration regression and technical review:
- M6-5A code-side integration review is complete across the WPF shell, PNG and GLB avatar selection, companion identity/chat, tray lifecycle, WebView2/Babylon renderer lifecycle, and local resource boundaries.
- M6-5B is in progress: a broad local-avatar-directory mapping in the isolated GLB preview was narrowed to the selected avatar directory and a per-window session-scoped model.glb request; staging cleanup and allowlist tests were strengthened. Windows CI Run 47251454667 passed: 455 .NET tests and 18 Babylon.js Node tests, Debug/Release/Publish succeeded with 0 .NET compiler warnings/errors. The latest PR head passed Windows CI Run 47251933056 (455 .NET tests, 18 Node tests, Debug/Release/Publish successful, 0 .NET compiler warnings/errors); PR #2 is merged to main at fbf6f33f7aa45cf6e5bafb684a3c85db4df1d380. Main-branch Windows CI Run 47252508194 also passed and generated the updated Babylon viewer and desktop-pet runtime bundles (commits 09561c7 and 2f45bb6). Remaining work covers WebView2 process failure, WebGL context loss timeout, rapid avatar switching, and disposal.
- M6-5C decision: retain WPF + WebView2 + locally bundled Babylon.js and the PNG fallback. The user-accepted target-device performance and normal offline/interaction tests provide no evidence that a native WPF 3D rewrite would improve the product. Reassess only if later target-device evidence shows a reproducible runtime, compatibility, performance, or security limitation.
- M6-5D will consolidate documentation and exit criteria.

M6-3A-specific import-warning, malformed-file cleanup, and deletion scenarios, plus M6-3B forced-failure recovery, remain distinct from the M6-4 tests and are not silently marked as user-accepted.


M6-5D documentation synchronization was merged to main in PR #2 on 2026-12-04. M6-5 as a whole remains open until the remaining M6-5B renderer failure/recovery and disposal scenarios are covered; no unexecuted Windows fault-injection case is treated as passed.


## 17. M6-5 关闭与 M7-1 下一步（2026-12-04）

M6-5 已按原定综合回归与技术选型目标关闭。保留的未执行项目包括人为 WebView2 进程终止、强制 WebGL context-loss 超时和损坏/删除 GLB 重启恢复；这些明确作为后续稳定性风险，不被记为通过。

M7-0 模型产品化盘点已通过 PR #3 合并到 main（81c3d4069d25142778bb454efabc0cfcc50010bf）。现有 GLB 导入、资源检查、本地预览、生产显示和授权说明已实现；下一项 M7-1 将增加每角色持久化 ModelTransform（均匀缩放、位置偏移、Y 轴朝向），通过 schema v3 → v4 迁移保持历史角色数据。


## 18. M7-1 数据层交付（2026-12-04）

M7-1 已通过 PR #4 合并到 main（cd7ab36a3ba99e8013db0d418d8e9cc527269ecf）。AvatarProfile schema v3 → v4，新增 per-avatar ModelTransform，支持严格输入校验和旧数据安全归一化。Windows CI Run 47255028314：464 .NET / 18 Node 测试通过，Debug/Release/Publish 成功，0 .NET warnings/errors。

下一项 M7-2 为独立预览中的实时模型变换控制；M7-3 再将同一变换应用到生产透明桌宠。

 
## 19. Current status override（2026-12-07）

本节优先于早期路线图中的 M7–M9“规划中”状态表：

- **M7**：用户 GLB 本地导入、角色 Transform、预览/生产一致性、能力摘要和自动化兼容回归已合并；真实用户模型的现场视觉与联合播放验收仍须目标 Windows 设备执行，见 `docs/M7_5_FIELD_ACCEPTANCE_CHECKLIST.md`。
- **M8**：Rig Profile schema、预览映射与试听、生产行为状态驱动、真实/合成 GLB 集成回归已合并。PR #20、#21 及 PR #22 文档收口的合并后 Windows CI 均通过 487 .NET / 47 Node，Debug/Release/Publish 成功，0 .NET warnings/errors。真实用户 GLB 的行为动画、角色映射、离线和长时运行验收仍待现场执行，见 `docs/M8_FIELD_ACCEPTANCE_CHECKLIST.md`。
- **M9**：开放角色生态仍是远期、暂不排期的候选范围；在本地导入和角色运行体验成熟并完成现场验收前，不启动云端社区、账号或商店实现。
