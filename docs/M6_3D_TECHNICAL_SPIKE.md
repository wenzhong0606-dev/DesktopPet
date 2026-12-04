# M6 3D 技术验证计划与架构决策

日期：2026-12-01
当前阶段（2026-12-04）：M6-1B 与 M6-2C 用户验收通过；M6-3A/3B/3C 代码和 CI 回归通过；用户确认 M6-4 目标设备性能与长时间运行验收通过（设备无独立显卡，约 64 分钟日志及其余现场测试通过）；当前推进 M6-5 综合集成回归与技术选型审查。M6-3A 导入专项边界和 M6-3B 故障注入场景仍保留为未单独验证项。
基线：main `5fda8056`；CI Run `46550603431`（393 passed / 0 failed / 0 skipped）

## 1. 目标与边界

M6 沿用产品路线图中已定义的目标：以一个合法、可离线使用的 GLB/glTF 角色验证 Windows WPF 桌面环境中的实时 3D 可行性。首阶段只做技术样机，不替换现有图片桌宠，不加入账号、云同步、角色市场、常驻网络或 AI 动作控制。

首个样机范围：
- 加载一个本地、自包含的 GLB 模型。
- 相机轨道旋转、缩放、重置视角。
- 模型具备动画时，播放一个 idle 动画；没有动画时不伪造骨骼动作。
- 处理窗口关闭、模型切换、渲染器释放及失败回退。
- 在目标 AMD/Intel 集成显卡设备上记录帧率、CPU、工作集和 GPU 行为。

## 2. M6-0 仓库盘点

截至基线 `5fda8056`：
- 方案：.NET 10 / WPF，App 项目目标 `net10.0-windows`，Core 项目为 `net10.0`。
- 在盘点基线 `5fda8056` 上，App 仅引用 NAudio；Core 使用 Microsoft.Data.Sqlite。M6-1A 增加 WebView2 SDK；M6-1B 加入一个自包含 GLB 样机和无第三方依赖的 WebGL2 子集预览器。
- 仓库当前没有 `.glb`、`.gltf`、`.fbx`、`.obj` 或 `.vrm` 样本模型。
- 现有桌宠窗口为 280×360 DIP、透明、无边框、置顶 WPF 窗口，并承担拖动、托盘、雪花、灯饰、角色图片及动画。
- 当前 main 分支无开放 Issues、无开放 Pull Requests。
- M5 代码候选已冻结；最近 CI 为 393/393 通过。真实 Windows 音频、云服务和网络验收仍按 M5/M4 文档延期，不因 M6 启动而视为完成。

## 3. 候选技术路线

### 候选 A：WebView2 + Babylon.js（首选验证对象，不是最终选型批准）

优点：
- Babylon.js 提供 glTF/GLB 加载、PBR 材质、相机及动画能力，适合验证真实 GLB 资产。
- WebView2 可嵌入现有 WPF 应用，WPF 与渲染内容之间可通过受限消息协议通信。
- Babylon.js、模型、纹理和 HTML/JS 可作为本地静态资源随应用分发；运行时不得引用 CDN、远程脚本或外部模型 URL。
- 可把渲染器隔离在 App 层，Core 不引用 WebView2 或 JS 类型。

风险：
- WebView2 依赖独立 WebView2 Runtime；必须探测运行时是否存在，并设计离线安装/恢复路径。
- 普通 WPF WebView2 使用 HwndHost，存在 airspace 问题。独立、不透明的 `ThreeDPreviewWindow` 优先使用标准 `WebView2` 控件，避免把 CompositionControl 的 GraphicsCaptureSession 路径作为基础预览窗口的前置条件。`WebView2CompositionControl` 仍需在未来透明/分层桌宠叠加场景单独评估，不能预设它适合实时3D；M6-1C 应在真实 Windows 设备上对比两种控件的稳定性、帧率与输入表现。
- GPU 驱动、WebGL 能力、运行时版本、内存和窗口销毁行为需要在 AMD/Intel 集成显卡实测。
- Babylon.js 本身不应从境外 CDN 拉取。第三方脚本必须固定版本、校验许可并打包在本地。

### 候选 B：WPF Viewport3D / 原生 WPF 3D

优点：不增加浏览器运行时，和现有 WPF 窗口及输入模型集成直接。
风险：GLB 导入、PBR 材质、动画及 GPU 性能需要额外实现/依赖；不应假设 WPF 内置 3D 直接满足完整 glTF 角色需求。

### 决策

先做隔离样机，同时保留 Babylon.js 和原生方案作为后续比较项。M6-1B 先使用无第三方 JavaScript 依赖的 WebGL2 子集预览器，验证本地 GLB、节点 TRS、基础材质和线性节点动画。它不是完整 glTF 实现：当前不支持纹理、蒙皮、Morph Target、扩展和外部 URI，也不作为用户导入格式承诺。后续仍需比较 Babylon.js 完整加载器与原生渲染方案。当前不批准将任何 3D 控件接入生产 MainWindow；必须先通过透明窗口、离线部署和目标硬件验收。

## 4. 本地与国内网络约束

- 3D 渲染完全本地执行；模型、纹理、JS、CSS、着色器均来自本地应用目录或用户本地导入目录。
- 不调用模型市场、在线转换站、CDN、远程字体或在线统计。
- 缺少 WebView2 Runtime 时显示本地说明并保留现有 PNG 桌宠；不自动访问境外站点下载运行时。
- 安装器应评估随包提供 WebView2 Evergreen Standalone Installer（离线安装）或固定版本 Runtime。若采用固定版本，必须有明确的安全更新机制；不允许长期冻结过时 Chromium 版本。
- 用户导入模型只在本机存储。首版优先接受单文件 GLB，拒绝外部 URI/远程纹理；导入前验证文件大小、结构、网格/材质数量及授权声明。
- 任何未来云端转换或分享均需单独设计和授权，不属于 M6。

## 5. 安全和资源约束

- GLB 是不可信输入；限制文件大小、节点/网格/材质/动画数量、纹理尺寸和解码内存。所有上限先以样机测量确定，再形成正式规格。
- 仅允许本地模型路径；禁止模型 URI 指向 HTTP/HTTPS、UNC 网络路径、任意本地文件协议或脚本加载。
- WebView2 与 WPF 的消息桥只开放版本化、白名单命令（Ready、LoadProgress、AnimationChanged、Error、FrameStats）；不开放任意文件读写、Shell 命令或任意 C# 方法调用。
- 模型和纹理资源由单一 owner 管理；切换模型、关闭窗口时停止动画循环、释放 GPU 资源、解绑事件并清理临时缓存。
- 3D 故障必须回退至现有 PNG 显示；不得导致托盘、设置、聊天、记忆、关怀等现有能力无法启动。

## 6. 分阶段任务与退出标准

| 阶段 | 任务 | 退出标准 |
|---|---|---|
| M6-1A | 新建隔离 3D Preview Window；检测 WebView2 Runtime；不改生产窗口渲染 | CI Run 46557833977：396 passed / 0 failed / 0 skipped；真实GUI另测 |
| M6-1B | 独立预览窗口加载原创自包含 GLB；WebGL2 渲染、相机旋转/缩放、Idle/尾巴动画 | CI Run 46566411466：399 passed / 0 failed；Node GLB 验证及 Release Build 通过；真实 WebGL2 另测 |
| M6-1C-A | 为本地 WebGL2 预览加入 FPS、单帧渲染提交耗时、draw calls、三角形数和设备能力诊断；保持所有数据仅在本机显示 | CI 静态检查通过；用户可在实际设备上读取指标；无遥测、无远程请求 |
| M6-1C-B | 对比当前轻量子集渲染器与本地打包的 Babylon.js glTF Loader；评估纹理、PBR、skins、morph targets、动画、扩展、部署体积和集成显卡性能 | 形成可复核的能力/体积/性能矩阵；固定版本和完整性校验；运行时零 CDN/零外网请求；再决定是否引入 |
| M6-1D | 模型错误、GPU/Runtime 不可用、关闭/切换/取消与资源释放 | 失败不崩溃，重复开关无持续资源增长 |
| M6-2 | 透明、置顶、拖动、鼠标命中测试 | 与现有 280×360 DIP 桌宠行为兼容 |
| M6-3A | 用户 GLB 导入、隔离预览与本地资源预算 | 代码/CI 通过；M6-4 已覆盖部分用户 GLB 切换，软提示确认、损坏文件清理和删除清理仍未单独确认 |
| M6-3B | 用户 GLB 接入生产透明桌宠 | 代码/CI 通过；用户确认常规 GLB/图片/PNG 切换、隐藏恢复、拖动和离线测试通过；故障注入仍待 M6-5B |
| M6-3C | GLB 兼容性、复杂度边界与稳定性测试 | 三角面/几何/骨骼/动画/Morph、Schema v2 迁移、材质纹理与节点图边界自动化通过 |
| M6-4 | 性能与长时间运行验收 | 用户于 2026-12-04 确认目标设备验收通过；约 64 分钟日志；设备无独立显卡，不要求追加资料 |
| M6-5A | 整体集成回归 | 代码侧审查完成；发现独立预览映射整个角色库的权限范围问题，已由 M6-5B 修复 |
| M6-5B | 异常与稳定性回归 | 已收紧独立预览为当前角色目录与 session-scoped model.glb allowlist，并补充 staging/allowlist 测试；当前 CI 待验证，后续继续故障注入 |
| M6-5C | 技术选型审查 | 已决定保留 WPF + WebView2 + 本地 Babylon.js 与 PNG 回退；没有证据支持原生 WPF 3D 重写 |
| M6-5D | 文档与阶段收口 | 同步验收状态、遗留风险和 M7 入口 |

### 必须通过的验收
1. 断开网络后，样机仍能加载本地 GLB、材质和动画。
2. 不影响原有 MainWindow；关闭 3D 预览后无持续渲染或资源占用。
3. 透明窗口和鼠标拖动通过真实 Windows 手工验收。
4. AMD/Intel 集成显卡至少完成 30 分钟稳定运行；帧率和资源预算由参考设备实测后确定，不先虚构性能结论。
5. 没有真实模型、运行时或设备时，明确记录“未测”，不得把 CI 编译成功写成 3D 验收通过。

## 7. 下一轮实施切片

M6-1B 已完成自动化切片，且用户已确认真实 Windows 本机验收通过。M6-1C-A 先在预览页增加纯本地 WebGL2 能力与帧率诊断，便于在目标机器记录 FPS、单帧渲染耗时、draw calls、三角形数和关键 GPU 上限。随后 M6-1C-B 在隔离页面对比当前子集渲染器与固定版本、完整性校验的 Babylon.js glTF Loader；依赖必须打包到本地资源，不能从 CDN/境外站点运行时加载，国内构建环境的依赖获取路径也必须可复现。生产 MainWindow 继续保持 PNG。

## 8. M6-1A 实施记录（2026-12-01）

- App 增加 `Microsoft.Web.WebView2` 1.0.4370.26 稳定版 SDK 引用（NuGet 当前稳定版本；不引入运行时自动下载逻辑）。
- 新增独立、非透明的 `ThreeDPreviewWindow`；初始技术探针使用 `WebView2CompositionControl`，后续 M6-1B/1C 将其切换为标准 WPF `WebView2`，因为该窗口不需要透明叠加合成。预览只映射本地资源目录，不含 CDN 或远程模型资源。
- 新增 `WebView2RuntimeProbe`，通过 `CoreWebView2Environment.GetAvailableBrowserVersionString()` 检测运行时，失败时返回安全状态，不泄露异常细节。
- 预览菜单在 Debug 构建中默认显示，便于本地开发验收；Release 构建默认隐藏，只有设置环境变量 `BICHON_M6_3D_PREVIEW=1` 才显示。生产 MainWindow 的 PNG 展示/透明窗口没有改为 WebView2。
- 关闭预览时停止导航并 Dispose 控件；退出应用时关闭预览窗口。
- 新增 3 项 Runtime Probe 单元测试：检测成功、运行时不可用失败关闭、空版本失败关闭。代码提交 `1720e282` 的 CI Run `46557833977`：Restore、Build、Test 全部成功，396 passed / 0 failed / 0 skipped。
- 本切片尚未加载 Babylon.js/GLB；没有验证本机 WebView2 Runtime、实际透明桌宠窗口、鼠标拖动、WebGL 或集成显卡性能。CI 构建通过也不能替代这些现场验收。

## 9. 官方技术参考

- WebView2 WPF 入门：https://learn.microsoft.com/en-us/microsoft-edge/webview2/get-started/wpf
- WPF WebView2 airspace 与 WebView2CompositionControl：https://learn.microsoft.com/en-us/microsoft-edge/webview2/platforms/wpf
- WebView2 Evergreen 与 Fixed Version Runtime：https://learn.microsoft.com/en-us/microsoft-edge/webview2/concepts/evergreen-vs-fixed-version
- WebView2 Runtime 离线分发：https://learn.microsoft.com/en-us/microsoft-edge/webview2/concepts/distribution
- Babylon.js glTF/GLB 加载：https://doc.babylonjs.com/lite/typedoc/functions/loadGltf

## 10. M6-1B 实施记录（2026-12-01）

- 新增 `assets/3d/bichon-companion.glb`：原创程序化 Bichon 风格样机，285 个球面网格顶点、6 个材质 mesh 实例、16 个节点、一个 Idle/尾巴线性动画；14,436 bytes，无纹理、外部 buffer 或外部 URI。模型单独采用 CC0 1.0。
- 新增 `assets/3d/index.html` 与 `viewer.js`：WebGL2 实时渲染，支持鼠标拖动轨道旋转、滚轮缩放、重置视角、暂停/继续动画；页面只从同一虚拟主机读取本地 GLB。
- 新增 `GlbAssetInspector`：本地路径、20 MiB 文件上限、GLB 2.0 头/长度/JSON/BIN chunk 检查，拒绝 UNC、外部 buffer URI、图像资源和必需扩展；限制 JSON 深度及节点/mesh/accessor 等数量。
- WebView2 通过 `SetVirtualHostNameToFolderMapping` 映射仅含预览资源的 `Assets/3d` 目录，使用 `DenyCors`；没有开放 WebMessage/HostObject，不引入远程脚本或 CDN。
- 新增 Node 22 资产结构检查和 JS 语法检查；新增 .NET 测试覆盖内置 GLB、无效头和外部 URI 拒绝。
- 这是受限 glTF 2.0 子集验证，不是通用 glTF viewer；当前不支持纹理、skins、morph targets、非 LINEAR 动画或扩展。完整 loader 技术选型留待 M6-1C。
- CI Run 46566411466：GLB 结构检查通过（14,436 bytes / 16 nodes / 6 meshes / 1 animation），JS 语法检查通过，Release Build 通过，.NET 测试 399 passed / 0 failed / 0 skipped。CI 仍不能证明 WebView2 Runtime、WebGL2 实际画面、模型外观、拖拽和集成显卡性能；这些必须在真实 Windows 设备手工验收。

## 11. 状态声明

M6-0 盘点完成；M6-1A Runtime 探测通过 CI 396/396；M6-1B 本地 GLB/WebGL2 子集样机 CI Run 46578507340 已通过（401 passed / 0 failed / 0 skipped），用户已确认本机窗口、模型显示、交互和稳定性验收通过。预览菜单 Debug 默认显示，Release 需设置 `BICHON_M6_3D_PREVIEW=1`。生产 MainWindow 继续使用 PNG；透明叠加、完整 glTF 导入、集成显卡长时间性能仍未作为生产功能验收。M6-1C 进入本地诊断与 loader 技术比较阶段。M5 代码候选基线保持不变。


## 12. M6 preview startup fault isolation（2026-12-01）

- 用户在真实 Windows 启动时观察到：打开预览后短暂空白，随后预览窗口关闭且桌宠进程停止。该现象尚未取得用户本机日志，根因仍待现场验证。
- 将独立不透明预览窗口从 `WebView2CompositionControl` 切换为标准 WPF `WebView2`；CompositionControl 不再作为基础预览窗口的必要依赖，保留为未来透明叠加方案的单独验证项。
- 扩大预览窗口初始化异常边界，记录完整异常；增加导航失败、WebView2 子进程失败诊断；关闭时分别保护 Stop/Dispose。
- 对可识别的 WebView2 Dispatcher 异常进行局部隔离，并在菜单入口增加构造/显示异常保护，避免预览故障直接结束桌宠。
- 以上为代码级故障隔离修复；真实 Windows WebView2 Runtime、页面加载、WebGL2 和长期稳定性仍需用户设备复测。


## 13. M6-1B 本机验收与 M6-1C 诊断切片（2026-12-01）

- 用户明确确认 M6-1B 本机验收通过；记录为已验收，不再将独立预览窗口、当前 GLB 模型和基础交互标为待验收。
- 最新代码修复 CI Run 46578507340：GLB 结构与无外部资源检查通过，JS 语法检查通过，Release Build 通过，401 passed / 0 failed / 0 skipped。
- M6-1C-A 在本地预览页加入 WebGL2 诊断浮层：WebGL 版本/渲染后端、FPS、单帧渲染提交耗时、draw calls、三角形数、最大纹理尺寸、最大 renderbuffer 尺寸、vertex attrib 数和 texture units。
- 指标只在本机页面显示，不上传、不写网络、不收集到服务端；不启用 WEBGL_debug_renderer_info，避免额外暴露更细的设备标识。
- 增加 WebGL context lost 提示和 CI 静态标记检查。指标用于现场对比，不代表 GPU 执行时间；WebGL API 提交耗时不等于真实 GPU 时间。
- Babylon.js 完整 loader 暂不加入生产依赖；M6-1C-B 先完成固定版本、本地打包、依赖来源/完整性与模型能力矩阵，再决定是否替换轻量渲染器。


## 14. M6-3A 用户 GLB 导入与本地资源预算（2026-12-03）

- 用户确认：20 MiB 不应作为 GLB 导入硬上限；桌宠模型以本机加载和运行作为主要路径。
- 文件策略调整为 20 MiB 软提示、100 MiB 硬上限。文件体积只是一项输入约束，不作为性能判定的替代指标。
- 导入器对 staging 副本进行结构和资源检查：节点/网格/图元、顶点/三角面、骨架/关节、动画通道/关键帧、Morph Target、纹理数量/尺寸，以及估算的纹理解码与几何 GPU 缓冲区内存。
- 首轮资源预算：纹理和几何估算内存分别以 128 MiB 提示、256 MiB 拒绝；单张纹理最大 4096×4096；顶点 500k 提示 / 1M 拒绝；三角面 250k 提示 / 500k 拒绝。其余上限详见 docs/M6_3A_GLB_IMPORT_AND_SECURITY.md。
- 纹理估算按 RGBA8 与完整 mip 链估算；几何估算按各顶点属性与 Morph accessor 的实际元素尺寸、索引 component size 计算，并增加 25% 预留系数。这些是导入前的近似预算，不等于显卡实际分配值或运行时 FPS 保证。
- 资源提示模型仍可由用户确认导入；结构错误、外部资源引用和超过硬预算的模型仍拒绝。
- GLB 角色保存到 LocalAppData 的角色库并通过隔离的 Babylon.js 本地预览加载；M6-3A 不接入生产透明 MainWindow，不改变 M6-2C 已验收桌宠路径。
- 代码提交后的 Windows CI 和用户本机实机验收结果必须分别记录；CI 通过不替代集成显卡、WebView2 和实际模型外观验收。


## 15. M6-3A CI 验证记录（2026-12-03）

- M6-3A 代码提交：5ec6a23b8f0183adb0429e766e1f737f8087cc36。
- CI 构建期间发现原 GLB 静态扫描器将本机虚拟主机 desktop-pet-avatars.local 误判为远程 URL；已在 validator 中改为明确的本地虚拟主机 allowlist，并同步将通用 GLB 文件上限/JSON chunk 上限改为 100 MiB / 8 MiB。
- 最终 Windows CI Run 47051100563 成功：Babylon.js 构建与 12 项 Node 测试通过；GLB 静态检查通过；Debug / Release / Publish 通过；.NET 425 passed / 0 failed / 0 skipped。
- CI 只证明构建、自动化测试和打包资源完整性；用户导入的真实模型材质、骨骼、Morph、动画、断网加载、显卡内存和长时间运行仍待本机实机验收。
- M6-3A 的用户实机验收由用户明确暂缓，未标记为通过；随后用户要求直接推进 M6-3B。M6-3B 生产 GLB 接入代码已进入 main，Windows CI Run 47056353219 成功（433 passed / 0 failed / 0 skipped），真实设备验收仍未完成。


## 16. M6-3A 资源预算测试扩展（2026-12-03）

- 新增外部 image URI 与未配置解码器的 Draco 压缩扩展拒绝测试。
- 新增 4K 纹理软提示与超过 256 MiB 估算纹理内存硬预算拒绝测试。
- 继续保留 20 MiB 文件软提示、100 MiB 硬上限、顶点预算和纹理尺寸边界测试。
- 三角面、几何内存、骨骼、动画和 Morph 的复杂度边界仍需增加专项自动化用例；不把未覆盖的边界标记为已验证。


## 17. M6-3B 生产 GLB 接入（2026-12-03）

- 用户明确选择跳过当前 M6-3A 实机验收轮次，继续推进 M6-3B；验收项继续保留为待完成，不将其改记为通过。
- 用户导入的 GLB-only 角色可以设为当前角色，生产透明 MainWindow 通过本地 Babylon.js runtime 加载；只暴露当前角色 GUID 目录下的 model.glb，并使用随机会话 query 防止旧模型缓存串用。
- 切换角色先释放旧 CompositionControl 并取消旧初始化；无专属 PNG 时回退比熊图片，渲染失败可通过菜单重试；内置比熊保留双 LOD，第三方 GLB 暂不开放 LOD 菜单。
- 资源检查器支持标准 Sparse Accessor；用户导入仍限 512 动画通道。应用打包的比熊 LOD 单独使用 768 通道上限，因为实测两个 LOD 均为 680 通道 / 3,814 输入关键帧。
- Windows CI Run 47056353219：Debug / Release / Publish 通过；.NET 433 passed / 0 failed / 0 skipped；Babylon.js 12 项 Node 测试和 GLB 静态检查通过。
- M6-3B 的实机验收尚未进行：需在 Windows 设备检查 GLB 导入并设为当前角色、图片/3D 模式切换、角色切换与重启、断网、拖动/旋转、失败回退和长时间运行。下一轮 M6-3C 优先补齐复杂度边界和模型兼容性自动化。


## 18. M6-3B renderer lifecycle regression fix（2026-12-03）

- Renderer failure and LOD callbacks are now scoped to their originating renderer instance; stale asynchronous callbacks after avatar switching are ignored.
- Application shutdown uses the same renderer teardown path as role switching, preventing stale event-handler signatures and keeping disposal behavior consistent.
- Follow-up Windows CI Run 47058164041 passed: Debug / Release / publish asset validation; .NET 433 passed / 0 failed / 0 skipped.


## 19. M6-3C complexity and resource boundary tests（2026-12-03）

- 三角面预算：500,000 精确边界允许，500,001 拒绝。
- 几何预算：用 999,999 顶点与 17 个实际 accessor 属性构造小于文件硬上限、但估算 GPU 几何内存超过 256 MiB 的模型，验证按真实 accessor 布局拒绝。
- 骨骼预算：单 skin 256、总 joints 512 允许；单 skin 257 或总 joints 768 拒绝。
- 动画预算：用户导入 512 channels、500,000 输入关键帧允许；513 channels、500,001 关键帧拒绝。
- Morph 预算：单 primitive 32、总计 256 允许；33 或总计 257 拒绝。
- Windows CI Run 47058965081：Debug / Release / Publish 成功；.NET 441 passed / 0 failed / 0 skipped；Babylon.js 构建、GLB 静态检查和 12 项 Node 测试通过。
- 当前 M6-3C 自动化复杂度边界首轮通过；兼容真实用户模型的材质/骨骼/Morph/动画行为，以及 Windows 实机切换、断网、长时间运行仍待验收。


## 20. M6-3C compatibility regression closure（2026-12-03）

- Added a dedicated schema v2 → v3 catalog migration test covering avatar IDs, image files/paths, breed, persona fields, creation time and unchanged settings selection.
- Added GLB PBR/material textureInfo reference validation, sampler index validation, legal min/mag filter and wrap-mode validation.
- Added node graph validation for self-child, duplicate child, multiple parents, cycles, scene roots and default-scene index.
- Windows CI Run 47069201861: 455 .NET tests passed; 14 Babylon.js Node tests passed; Debug / Release / Publish and static asset checks passed with 0 warnings / 0 errors.
- No real Windows acceptance is implied by CI.


## 21. M6-4 local performance diagnostics（2026-12-03）

- Production runtime snapshots now include WebGL version/capability limits, FPS, model-load time, runtime uptime, active/render state, mesh/active-mesh/material/texture counts, vertices, triangles, optional JS heap usage and animation names.
- Host snapshots include process CPU percentage normalized to machine capacity, working set and private memory.
- Snapshots are written locally to `%LOCALAPPDATA%\BichonDesktopPet\logs\3d-performance.log` every 60 seconds while the 3D desktop pet is visible and active; the file rotates at 5 MiB with one backup.
- No telemetry, remote request, unmasked GPU renderer string or GPU-memory estimate is collected. Exact GPU memory behavior must be observed locally through Windows tooling.
- CI Run 47069201861 passed: 455 .NET tests and 14 Node tests; real target-device measurements and 30-minute soak remain pending.


## 22. M6-4 用户实机验收确认与 M6-5 开始（2026-12-04）

- 用户明确确认 M6-4 验收通过，并决定不再追加上传资料。
- 用户设备没有独立显卡；本轮不虚构 GPU 型号、驱动或显存数据，也不要求为验收更换硬件。
- 用户上传日志曾覆盖约 64 分钟、64 条周期快照；对话中分析的 FPS 中位数约 59.98、CPU 中位数约 2.4%、JS Heap 中位数约 83.28 MiB，采样期间未见 WebGL context lost。
- 用户确认冷启动、静置、旋转/拖动、隐藏/恢复、内置/图片/用户 GLB/PNG 切换、断网启动与模型切换、PNG/3D 对比测试通过。
- M6-4 正式按用户决定关闭。独立 GPU 显存对比不适用；未单独归档集成显卡专用/共享内存截图。
- M6-5A 代码审查覆盖 MainWindow 初始化与回退、角色切换/删除、CompanionIdentity 绑定、托盘隐藏/恢复、显式退出、WebView2 资源限制与 renderer teardown、Babylon render-loop 和模型加载生命周期。
- M6-5A 审查发现独立 GLB 预览曾映射整个 avatars 根目录；M6-5B 已将其收紧为当前角色 GUID 目录和 session-scoped model.glb allowlist，并增加查询参数拒绝测试。该修复等待当前 PR Windows CI 验证。WPF/WebView2 端到端自动化、渲染进程失败和 context-loss 故障注入仍是后续重点。


## 23. M6-5B 独立 GLB 预览资源隔离（2026-12-04）

- 代码审查发现独立预览窗口把整个 avatars 根目录映射给 WebView2，存在超出单模型预览所需范围的本地文件访问权限。
- 已修改 ThreeDPreviewWindow：仅映射所选 GUID 角色目录；增加 WebResourceRequested allowlist；每窗口使用随机 session，只允许精确的 /model.glb?session=... 请求；限制页面导航并拦截新窗口。
- Babylon preview viewer 改用 model=imported + session 参数，不再在 URL 中暴露整个角色库的相对路径。
- ImportedRuntimeModelTests 增加额外 query 和 fragment 拒绝断言。
- 该修复不改变生产 MainWindow 的 GLB renderer 或 PNG 回退路径。Windows CI Run 47251454667 与合并前最新 PR Run 47251933056 与合并后 main Run 47252508194 均已通过：455 .NET / 18 Node 测试通过，Debug/Release/Publish 成功，.NET 编译 0 warnings / 0 errors。main 工作流已生成并提交 Babylon viewer bundle（09561c7）和 desktop-pet runtime bundle（2f45bb6）。PR #2 squash merge commit 为 fbf6f33f7aa45cf6e5bafb684a3c85db4df1d380。


## 24. M6-5C 渲染器技术选型结论（2026-12-04）

决策：继续采用 WPF + WebView2 + 本地打包 Babylon.js；不迁移到 WPF Viewport3D，不启动渲染器重写。PNG/矢量路径保留为长期降级能力。

依据：用户已确认目标设备 M6-4 性能与长时间运行验收通过；约 64 分钟日志的 FPS 中位数约 59.98、CPU 中位数约 2.4%，采样期间未见 WebGL context lost；用户也确认常规 GLB/图片/PNG 切换、离线使用、隐藏恢复和拖动/旋转测试通过。当前 Babylon.js 路径已经提供本项目需要的 GLB、PBR、骨骼、Morph、动画和 LOD 能力。没有实际证据证明原生 WPF 3D 重写能改善用户体验。

保持约束：
- 固定 Babylon.js/glTF loader 版本并本地打包，运行时零 CDN/零远程模型。
- WebView2 不可用、GLB 不可用或渲染失败时继续使用 PNG/矢量回退。
- 用户模型仅从当前角色 GUID 目录加载，并受 session-scoped 资源 allowlist 约束。
- 继续执行 GLB 结构/资源预算检查，不把估算内存或 WebGL 上限误报为真实 GPU 显存。

只有在后续目标设备出现可复现的 WebView2 兼容性/稳定性问题、离线 Runtime 无法维护、资源预算内仍无法达到体验要求，或存在无法通过局部修复缓解的安全问题时，才重新评估原生方案。


## 25. M6-5D 文档同步与合并记录（2026-12-04）

M6-4 用户验收、M6-5A 集成审查、M6-5B 首批安全/清理回归、M6-5C 技术选型结论已通过 PR #2 合并至 main（fbf6f33f7aa45cf6e5bafb684a3c85db4df1d380）。Windows CI Run 47251933056 通过：455 .NET / 18 Node 测试，Debug/Release/Publish 成功，.NET 编译 0 warnings / 0 errors。

M6-5B 尚有 WebView2 进程失败、WebGL context-loss 超时、生产 renderer 快速角色切换和退出释放等故障专项未完成，因此 M6-5 整体仍保持进行中。


## 26. M6-5 收口与 M7 启动条件（2026-12-04）

M6-5 已按原定“综合回归与技术选型审查”目标关闭：
- M6-5A 集成代码审查完成。
- M6-5B 预览资源隔离、staging 清理、session URL 和失败释放加固已通过 Windows CI。
- M6-5C 保留 WPF + WebView2 + 本地 Babylon.js。
- M6-5D 文档和验收状态同步完成。

人为终止 WebView2 renderer、强制 WebGL context-loss 超时、损坏/删除当前模型后的重启恢复及完整 WPF 导入 UI 故障注入没有执行，明确延期，不标记通过。它们作为后续稳定性风险保留。

M7-0 已合并（PR #3，commit 81c3d4069d25142778bb454efabc0cfcc50010bf）。M7-1 已完成并合并（PR #4，cd7ab36a），Windows CI Run 47255028314 通过（464 .NET / 18 Node，Debug/Release/Publish 成功）。下一项为 M7-2：预览 Transform 控件。
