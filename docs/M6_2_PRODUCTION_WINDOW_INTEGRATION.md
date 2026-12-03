> **状态更新（2026-12-03）：M6-2B 已由用户确认完成。** 本文保留 M6-2 正式窗口集成过程中的设计记录；本文旧版 M6-2C/M6-2D 阶段划分已被 `docs/M6_2C_STABILITY_AND_PERFORMANCE.md` 取代。当前 M6-2C 的正式范围是 3D 性能、生命周期与稳定性，不再重复双渲染器接入工作。

# M6-2 正式桌宠窗口 3D 角色集成方案

状态：M6-2A 已在用户本机成功显示正式窗口 3D 小狗；M6-2B 正在进行朝向、交互、灯光和双渲染器默认策略校准。  
目标分支：main（遵循仓库现有策略，不创建分支）  
上游基线：main 当前 HEAD 4b3bc96eeb554f25f0036b265b901fdf9c8a444f  
范围：把已上传的运行时 GLB 接入现有 280×360 DIP 透明桌宠窗口，保留 PNG 故障回退

## 1. 本阶段目标与边界

M6-2 的交付目标是：现有正式桌宠窗口在不破坏托盘、置顶、拖动、点击、状态提示、雪花、装饰灯和设置功能的前提下，能够显示真实的本地 3D 比熊角色。

本阶段只完成角色渲染接入，不提前实现：
- 行为状态到具体 3D 动画的映射（M6-3）。
- 动画优先级、混合、打断和面部表情调度（M6-3）。
- 裙子、鞋子、帽子、蝴蝶结、铃铛等装备的加载/卸载（M6-4）。
- 自定义角色的 3D 导入与角色市场。
- 云端模型加载、远程资源、CDN 或遥测。

M6-2 正式窗口在本地 Runtime 页面、Bundle 和 LOD0/LOD1 GLB 均可用时默认优先显示 3D；用户可从右键菜单切换 PNG。PNG 资源始终保留，任何模型缺失、加载失败或渲染异常都回退到 PNG/矢量图。

## 2. 当前仓库事实

### 2.1 正式 WPF 窗口

- MainWindow 固定为 280×360 DIP。
- WindowStyle=None、AllowsTransparency=True、Background=Transparent、Topmost=True。
- DecorationCanvas 位于角色后方；SnowCanvas 位于角色前方。
- PetCanvas 包含角色图像、矢量 fallback、状态提示，并使用 Scale/Rotate/Translate Transform。
- MainWindow 自己处理窗口拖动和单击/双击手势。
- LoadPetImage() 通过 AvatarCatalogService 解析 PNG/JPG/BMP 图片路径。
- PetBehaviorAnimationService 当前只对 PetCanvas 做整体 WPF Transform，不是骨骼动画。

### 2.2 现有 3D 技术基础

- WebView2 SDK 已在 App 项目中引用。
- 独立 ThreeDPreviewWindow 是不透明技术窗口，使用标准 WPF WebView2。
- Babylon.js 已本地打包，预览页从本地虚拟主机加载资源。
- LOD0/LOD1 已存放在 assets/3d/runtime/。
- 现有模型兼容审查记录包含 28-joint skin、8 个 morph targets 和 8 个命名动画片段；运行时仍须逐项核实实际加载结果。
- 预览器已有 LOD 切换、按实际动画组生成的动画选择器、Morph Target 控件和 dispose 接口。
- App 项目已有递归 Content 规则，会把 assets 目录复制到输出目录。

### 2.3 兼容性边界

- AvatarCatalogService 当前是图片角色目录，没有 3D 模型路径字段。
- M6-2 只给内置比熊角色启用 3D；其他导入角色继续显示原图片。
- 不在 M6-2 修改 AvatarProfile 数据库/JSON schema。
- 不把独立预览页直接当作正式角色页面使用；预览页包含诊断和调试 UI，正式页面必须是无控件、透明背景的 render-only 页面。

## 3. 渲染宿主技术决策

### 3.1 首选验证路线

在现有 MainWindow 的透明 WPF 视觉树中使用 WebView2CompositionControl 承载 Babylon.js 角色渲染页面。

选择原因：
- 标准 WPF WebView2 继承 HwndHost，存在 Airspace 问题，不适合直接复制到现有透明窗口并与 WPF 装饰层混合。
- WebView2CompositionControl 使用视觉托管，可避免标准 HwndHost 的 Airspace 层级问题。
- Babylon.js、GLB、纹理和页面均可继续从本地资源目录加载，不改变既定离线策略。
- 保留 WPF 对窗口、托盘、拖动、菜单、状态文字和装饰层的控制。

### 3.2 明确的性能风险

WebView2CompositionControl 通过 GraphicsCaptureSession 捕获底层浏览器内容，再显示为 WPF 图像。微软文档明确提示其帧率可能低于标准 WebView2。

因此：
- 不得仅凭独立预览窗口运行正常，就推断透明主窗口性能合格。
- 不得在没有实测的情况下宣称达到 60 FPS 或某个 GPU 预算。
- M6-2A 必须先在真实 MainWindow 尺寸和透明窗口属性下做小范围技术探针。
- 若透明合成失败、出现黑底/白底/明显闪烁，或捕获开销导致性能不合格，停止主窗口替换，不允许退回标准 WebView2 HWND 控件硬塞进透明窗口。
- 后备技术评估顺序：WebView2 Composition Controller / DirectComposition 自定义宿主；再评估原生 GPU 渲染宿主。是否切换技术路线必须以实测结果决定。

### 3.3 透明合成要求

WPF：
- 保留 AllowsTransparency=True 和 Background=Transparent。
- 角色渲染控件背景保持透明。
- WPF 状态提示、装饰灯、雪花继续由原有 Canvas 绘制。

WebView2：
- 初始化前把 DefaultBackgroundColor 设为完全透明（alpha=0），不要使用半透明 alpha 值。
- 只允许完全透明或完全不透明的默认背景色；半透明默认背景不作为实现方案。
- 禁用默认上下文菜单、DevTools、状态栏和缩放 UI。
- 禁止导航到非 desktop-pet.local 的页面。

HTML/CSS：
- html、body、canvas 的背景全部透明。
- 页面不使用全屏不透明背景、不显示调试面板或加载控件。
- 页面 CSP 只允许本地脚本、模型、纹理和本地必要资源。

Babylon.js：
- WebGL context 启用 alpha。
- Scene clearColor 的 alpha 必须为 0。
- 角色材质正常使用 PBR；透明背景不能通过黑色/白色背景贴图伪造。
- 不允许在生产场景启用预览器轨道相机、滚轮缩放或模型旋转交互。

透明验收必须在真实桌面背景上进行，检查模型轮廓、毛发边缘、抗锯齿、阴影、WPF 装饰层和背景透出效果。

## 4. 目标窗口视觉树

建议保持现有窗口结构，只替换角色图像所在的视觉位置：

MainWindow（280×360 DIP，透明、无边框、置顶）
- DecorationCanvas：保留现有装饰灯
- PetCanvas：保留现有整体布局与 Transform
  - FallbackPetCanvas：保留现有矢量 fallback
  - PetImage：保留 PNG 回退图
  - Character3DSurface：新增 3D 宿主，默认隐藏
  - PetInputSurface：必要时新增透明 WPF 输入层，负责点击/双击
  - StatusText：继续由 WPF 绘制
- SnowCanvas：保留在最上层

角色视口先沿用当前图片区域（约 Canvas.Left=10、Top=0、Width=260、Height=333），再根据真实 GLB 的包围盒校准位置和比例。

生产相机采用固定正面正交相机：
- 朝向以已批准的正面四视图为准。
- 不开放轨道旋转和缩放。
- 不因窗口大小或 DPI 改变而改变角色的视觉比例。
- 不改变头身比例、耳朵、尾巴和四肢轮廓来迁就视口。

PetCanvas 的现有 WPF Transform 在 M6-2 暂时保留，以维持当前行为反馈兼容；M6-3 再将真正的身体动作迁移到 3D 动画控制器，避免双重动画。

## 5. 渲染器分层

新增 App 层的角色渲染宿主/适配器，不让 Core 引用 WebView2、Babylon.js 或 JavaScript 类型。

建议职责：

### CharacterRendererHost（WPF / App）
- 创建和拥有 WebView2CompositionControl。
- 初始化 WebView2 Runtime 和本地虚拟主机。
- 导航至正式无 UI 渲染页面。
- 接收 Ready、ModelLoaded、Error、ContextLost、FrameStats 等事件。
- 提供启停、可见性、诊断和释放操作。
- 将异常限制在渲染模块内，绝不把 WebView2 异常传播为桌宠进程级异常。

### CharacterRuntime（JavaScript / Babylon.js）
- 创建一个 Engine 和一个 Scene。
- 加载唯一角色实例和当前 LOD。
- 管理 render loop、画布尺寸、DPI、相机和材质。
- 处理暂停、恢复、LOD 切换、诊断和 dispose。
- 不处理业务行为状态，不读写任意本地文件。

### Core 保持现状
- PetBehaviorEngine 继续负责行为状态。
- PetBehaviorPresentationResolver 继续负责消息和表现意图。
- M6-2 不修改 Core 状态机。
- M6-3 再建立 PetBehaviorState / PetVisualEffect 到动画组的映射。

## 6. WPF 与 JavaScript 消息协议

启用 WebMessage 仅用于版本化白名单协议，不开放 HostObject，不开放任意 C# 方法调用。

建议消息：
- JS → WPF：RendererReady、ModelLoaded、FirstFrameRendered、LoadProgress、Error、ContextLost、FrameStats、Disposed。
- WPF → JS：SetActive、SetLod、RequestDiagnostics、Dispose。

消息至少包含：
- protocolVersion
- type
- requestId（需要请求/响应关联时）
- payload

安全约束：
- C# 只接受已知 type 和已知字段。
- 模型路径不由网页任意提交；由 C# 选择固定 manifest 中的 LOD0/LOD1 资源。
- 不允许 file://、UNC、HTTP/HTTPS 外部模型 URI。
- JS 不得访问任意本地文件、Shell、进程或设置文件。
- 所有传入参数必须做类型、范围和长度检查。

## 7. 模型与页面资源

### 7.1 正式渲染页面

新增独立 render-only 页面，例如 assets/3d/desktop-pet.html。
不要直接加载 babylon-preview.html，因为它包含调试 UI 和人工控制项。

Babylon.js 核心运行时代码应从预览页面中抽离为可复用模块：
- 预览页面继续使用诊断 UI。
- 正式页面只创建固定相机和角色。
- 两个页面复用同一份本地 Babylon.js runtime bundle，避免复制两份完整引擎包。
- 运行时不下载 npm 包，不访问 CDN。

### 7.2 角色资源描述

新增版本化角色 manifest，至少描述：
- characterId / assetVersion
- defaultLod（验收后决定）
- LOD0 / LOD1 的相对资源路径
- 模型坐标系、朝向和视口 framing 参数
- 后续骨架版本和装备兼容信息的预留字段

动画名称和 Morph Target 名称必须从实际 GLB 加载结果读取；不硬编码数组下标，不在未核实名称前建立业务映射。

### 7.3 LOD 与画质

- M6-2 先分别实测 LOD0、LOD1，不提前锁定生产默认值。
- 当前文件大小约为 LOD0 17.19 MB、LOD1 11.83 MB；模型文档记录的目标三角面数分别约 120k–150k 和 40k–60k。
- 固定窗口下优先比较视觉轮廓、毛发细节、加载时间、稳定 FPS、CPU、工作集和 GPU 行为。
- 不在本阶段实现距离自动 LOD；桌宠窗口尺寸固定，默认 LOD 应由视觉质量与实际设备性能共同决定。
- DPI/渲染分辨率策略必须在 100%、125%、150% 缩放下检查，不得只在单一屏幕比例验收。

## 8. 生命周期与故障回退

### 启动
1. MainWindow 按当前流程加载 PNG，先保证桌宠可见。
2. 当本地 Runtime 页面、Bundle 和 LOD0/LOD1 GLB 均存在且未设置 BICHON_M6_3D_MAIN_WINDOW=0 时，默认启动 3D 宿主；用户偏好可强制使用 PNG。
3. 确认 WebView2 Runtime 可用。
4. 检查本地页面、bundle、manifest 和 GLB 文件。
5. 异步初始化 WebView2CompositionControl，映射本地资源目录。
6. 页面创建 Babylon Engine，加载模型并发送 ModelLoaded。
7. 第一帧成功渲染后发送 FirstFrameRendered。
8. 收到完整 Ready 状态后再切换可见性：显示 3D，隐藏 PNG。

禁止在 WebView2 初始化期间阻塞 WPF 首次显示；禁止先隐藏 PNG 再等待 3D 加载。

### 运行
- MainWindow 隐藏到托盘或最小化时，通知 JS 暂停 render loop，并隐藏/停用渲染控件。
- MainWindow 恢复显示时恢复 render loop。
- 不因状态消息、鼠标点击或动画事件重新创建 Engine/Scene。
- 生产页不提供预览相机交互。

### 失败
以下任一情况都触发 PNG 回退：
- WebView2 Runtime 不存在或初始化失败。
- 本地资源、manifest 或 GLB 校验失败。
- 页面导航失败或初始化超时。
- 模型加载失败或第一帧未能渲染。
- WebView2 渲染进程失败。
- WebGL context lost。
- 收到无法恢复的渲染错误。

回退顺序：
1. 立即显示已加载的 PNG。
2. 隐藏 3D 宿主。
3. 停止 render loop，尝试调用 JS dispose。
4. 停止并释放 WebView2。
5. 记录错误类型和阶段，不记录用户隐私数据。
6. 不自动循环重试；本次进程保持 PNG 模式。

若 PNG 也不可用，才显示现有 FallbackPetCanvas。

### 退出
- 释放入口必须幂等。
- 取消未完成的初始化任务。
- 尽可能等待 JS dispose 确认。
- 停止渲染循环、释放 Babylon Scene/Engine/asset container。
- 解除 WebView2 事件订阅并 Dispose 控件。
- 3D 清理失败不能阻止应用退出。

## 9. 输入与现有功能兼容

- 保留 Window_PreviewMouseLeftButtonDown / Move / Up 的窗口拖动逻辑。
- 保留现有单击、双击和礼物触发语义。
- 如果 CompositionControl 拦截了子控件 MouseUp，使用位于渲染层上方的透明 WPF PetInputSurface 接管点击，不让 JS 直接触发业务方法。
- 不把预览器的鼠标旋转/滚轮缩放带入正式桌宠。
- 右键 ContextMenu、托盘显示/隐藏、Topmost、设置、聊天、音频、雪花、装饰灯和状态提示必须继续工作。
- M6-2 不修改行为状态机；现有整体 WPF Transform 先保留。

## 10. 分阶段实施切片

### M6-2A：透明主窗口宿主探针
- 新增 WebView2CompositionControl 实验宿主，放入现有 MainWindow 的角色区域。
- 只在 BICHON_M6_3D_MAIN_WINDOW=1 时启用。
- 先显示测试透明画面，再加载实际 GLB。
- 验证透明背景、WPF 装饰层、鼠标输入、DPI 和初步 FPS。
- PNG 默认仍显示；该切片不改变 Release 默认行为。

退出标准：透明背景无黑/白矩形；WPF 装饰层正常；拖动和点击可用；WebView2 故障不影响桌宠进程。

### M6-2B：正式角色 Runtime 页面
- 抽离可复用 Babylon.js runtime。
- 新增无调试 UI 的 desktop-pet.html。
- 接入固定正交相机、透明背景和本地 GLB。
- 建立版本化 WPF/JS 消息协议。
- 验证 LOD0/LOD1、模型首帧、页面隐藏/恢复和 dispose。

退出标准：断网仍能加载；无 CDN/外部资源；模型可见且页面没有预览控件；关闭后无持续渲染。

### M6-2C：正式窗口双渲染器切换
- 3D 只对内置比熊启用。
- 自定义图片角色仍走原 PNG 路线。
- PNG 在 3D 首帧前持续可见。
- 模型成功后原子切换到 3D。
- 任意初始化/运行时错误自动回退 PNG。
- 不改 Core 行为逻辑。

退出标准：现有桌宠功能回归通过；强制模拟 Runtime 缺失、GLB 损坏、WebGL context lost 时均能回退。

### M6-2D：用户本机视觉与性能验收
- 对照已批准四视图检查正面轮廓、头身比例、耳朵、尾巴、四肢、毛发和服装。
- 对比 LOD0/LOD1 在 280×360 DIP 实际显示效果。
- 记录设备、GPU 驱动、DPI、冷启动、FPS、CPU、工作集和运行稳定性。
- 检查至少 30 分钟运行和反复隐藏/显示、关闭/重新启动。
- 只有用户确认外观和交互后，才考虑把 3D 从实验开关升级为默认显示。

## 11. 自动化与手工验收矩阵

自动化：
- Renderer feature gate 默认关闭。
- 消息协议未知版本/未知 type/非法 payload 被拒绝。
- 初始化失败时状态机选择 PNG。
- 3D 首帧前 PNG 不会隐藏。
- 重复 Dispose 不抛出异常。
- Hide/Show 只暂停/恢复，不创建重复 render loop。
- GLB validator 对本地资源和外部 URI 继续执行严格校验。
- Release Build、全量 .NET tests、Node bundle/GLB 检查通过。

Windows 手工验收：
- 透明窗口背景能透出桌面，没有黑底/白底。
- 毛发边缘无明显黑边、白边和锯齿光晕。
- 100%、125%、150% DPI 缩放下角色比例正确。
- 置顶、拖动、单击、双击、右键菜单正常。
- 雪花、装饰灯、状态提示层级正确。
- 隐藏到托盘后渲染暂停，恢复后正常继续。
- WebView2 Runtime 缺失、模型加载失败、WebGL context lost 时 PNG 回退。
- 断网后模型、纹理和动画仍可加载。
- 反复开关和长时间运行没有持续增长的 CPU/GPU/工作集趋势。

CI 通过不能代替透明窗口、WebView2 CompositionControl、WebGL 和真实显卡的 Windows 本机验收。

## 12. 进入生产默认 3D 的闸门

以下全部满足前，不允许移除 PNG 故障回退，也不允许进入 M6-3：
1. 当前 main HEAD 的 CI 成功。
2. MainWindow 透明合成在真实 Windows 设备通过。
3. 真实 GLB 的 LOD0/LOD1 均可加载。
4. 四视图造型和实际显示尺寸的视觉检查通过。
5. 原有拖动、点击、双击、右键菜单、托盘和装饰层回归通过。
6. 运行时错误可自动回退 PNG，且不会终止桌宠进程。
7. 离线运行通过。
8. 目标机器性能和至少 30 分钟稳定性测试通过。
9. 用户明确确认正式窗口的 3D 视觉效果。

## 13. 当前仓库基线注意事项

截至 2026-12-03，M6-2A 实施提交为 07d31e1ad5856ce3f6b6e09cc32e5de80361bede。GitHub Actions Run #539 已对该提交完成 JavaScript/GLB 检查、.NET 10 Release 编译及全量测试，结果成功。该 CI 不验证用户机器上的透明合成、WebView2 CompositionControl 帧率或真实显卡性能；这些仍需本机验收。

## 14. M6-2A 实施记录（2026-12-03）

已提交到 main：
- MainWindow3DFeatureGate：只接受环境变量 BICHON_M6_3D_MAIN_WINDOW=1，Debug/Release 均不会默认启用。
- MainWindow3DRenderer：使用 WebView2CompositionControl、透明 DefaultBackgroundColor、本地虚拟主机映射、版本化 WebMessage、首帧等待、导航白名单、GLB 预检和故障事件。
- Character3DSurfaceHost：普通 WPF Grid 承载 CompositionControl；初始化期间由 Grid 的 Opacity 隐藏，不尝试写入 CompositionControl 的只读 Opacity。
- desktop-pet-runtime.html 与 desktop-pet-runtime.js：生产 render-only 页面，透明 HTML/WebGL 背景，固定正交相机，本地 GLB 和 Idle 动画。
- 构建流程同时生成预览器 Bundle 与正式桌宠 Runtime Bundle；CI 检查并提交正式 Bundle。
- 主窗口仅在内置 bichon 角色上启用 3D；自定义图片角色仍使用原 PNG。
- PNG 始终先显示；收到首帧成功消息后才切换。WebView2、GLB、导航、渲染进程或 WebGL 失败均回退 PNG/矢量图。
- 隐藏到托盘或最小化时暂停 render loop；恢复时重新启用。退出时释放渲染器。
- 本阶段不改 Core 行为状态机，不做服装系统，也不默认开启 3D。

本机试运行（PowerShell，在仓库根目录）：

\`\`\`powershell
$env:BICHON_M6_3D_MAIN_WINDOW = "1"
dotnet run --project .\src\BichonDesktopPet.App\BichonDesktopPet.App.csproj -c Release
\`\`\`

关闭实验模式可在当前 PowerShell 会话执行：

\`\`\`powershell
Remove-Item Env:BICHON_M6_3D_MAIN_WINDOW -ErrorAction SilentlyContinue
\`\`\`

本机验收必须检查：透明区域能透出桌面、无黑/白矩形、毛发边缘无明显色块、WPF 装饰层与雪花正常、点击/双击/拖动正常、托盘隐藏/恢复正常、3D 首帧前 PNG 持续显示、故障时 PNG 回退、断网可加载。请记录实际设备/GPU/DPI、稳定帧率和 30 分钟运行情况。

当前结论：M6-2A 代码与 CI 通过；WebView2 CompositionControl 在真实透明桌宠窗口中的透明度和性能尚未被用户本机确认。未完成本机验收前，不允许把 3D 设为默认，也不进入 M6-2B 的正式替换冻结。


## 15. M6-2B 工程预备（2026-12-03）

已加入正式透明 MainWindow 的受控 LOD 比较能力：
- 默认仍加载 LOD0；只有显式设置 `BICHON_M6_3D_MAIN_WINDOW_LOD=lod1` 才在启动时加载 LOD1。
- 启用 `BICHON_M6_3D_MAIN_WINDOW=1` 时，桌宠右键菜单额外显示“正式窗口 3D：LOD0 / LOD1”，可在同一透明窗口中实时切换。
- LOD0/LOD1 使用相同的 260×333 DIP CompositionControl、相机算法、灯光和渲染配置，便于进行同条件视觉比较。
- Runtime 使用请求序号保护模型替换；连续切换时丢弃过期加载结果，失败时保留当前可用模型。
- Runtime 诊断信息增加 meshCount 和 triangleCount；每次 LOD 切换完成后，MainWindow 读取并写入本地日志（含 FPS、meshCount、triangleCount 和动画组）。
- Renderer Dispose 会取消未完成的初始化/首帧等待；MainWindow 在退出或 renderer 已被替换后不会再执行初始化失败 UI 回调。
- LOD 选择只用于 M6-2 实验比较，不开启自动 LOD，也不改变默认关闭 3D 的 Release 行为。

本机启动实验模式（PowerShell，在仓库根目录）：

```powershell
$env:BICHON_M6_3D_MAIN_WINDOW = "1"
dotnet run --project .\src\BichonDesktopPet.App\BichonDesktopPet.App.csproj -c Release
```

启动时默认 LOD0。桌宠窗口右键菜单中可选择 LOD1，再选择 LOD0 做同屏对照。也可以在启动前指定初始 LOD：

```powershell
$env:BICHON_M6_3D_MAIN_WINDOW_LOD = "lod1"
```

恢复默认实验配置：

```powershell
Remove-Item Env:BICHON_M6_3D_MAIN_WINDOW_LOD -ErrorAction SilentlyContinue
Remove-Item Env:BICHON_M6_3D_MAIN_WINDOW -ErrorAction SilentlyContinue
```

注意：这次提交只提供 LOD 对比入口和生命周期代码防护；不代表 LOD1 的本机画面、帧率或毛发质量已验收。M6-2A 透明窗口验收仍需先在真实 Windows 桌面完成，之后再根据两种 LOD 的截图和运行数据做视觉校准及默认 LOD 决策。


## 16. M6-2B 正面朝向与鼠标转向（2026-12-03）

本次正式 MainWindow 调整：
- Babylon 正交相机默认方位从 -90° 改为 +90°，针对用户本机确认的背面视角修正默认正面朝向。
- 正式透明桌宠窗口支持在角色视口内按住 Shift + 鼠标左键水平拖动，连续调整相机方位；松开后保持当前角度。
- 普通左键拖动仍用于移动桌宠窗口；右键上下文菜单不变。
- 相机方位由 Runtime 持久保存在当前页面状态，窗口尺寸变化和 LOD0/LOD1 切换不会重置用户调整的朝向。
- 旋转数学独立为 MainWindow3DRotationMath，并加入边界/角度归一化单元测试。
- 不启用滚轮缩放，不接入 M6-3 骨骼动画或表情系统。

本机操作：在正式 3D 小狗区域按住 Shift，再按住鼠标左键左右拖动；普通左键拖动窗口、右键打开菜单。


## 16. M6-2B 第二轮正式窗口体验修复

用户已在 Windows 本机确认正式透明桌宠窗口能够显示 3D 比熊。本轮按真实使用反馈完成：
- Debug 与 Release 采用同一套上下文菜单规则；技术预览菜单仅在显式设置 BICHON_M6_3D_PREVIEW=1 时显示，不再因 DEBUG 编译常量自动出现。
- 正式窗口在本地 Runtime HTML、Bundle、LOD0 和 LOD1 资源均存在时默认优先启动 3D；设置 Use3DModel=null 表示自动优先模型，false 表示用户强制 PNG，true 表示用户优先 3D。该偏好写入 settings.json。
- 右键菜单新增“切换为 PNG 图片 / 切换为 3D 模型”；没有模型、当前角色没有对应模型、显式关闭或运行时加载失败时保持 PNG，LOD 操作仅在当前角色模型已就绪时启用。
- Shift + 左键水平拖动的相机方位增量改为与鼠标水平位移同号，修正用户反馈的反向旋转。
- 正式 Runtime 的主光从模型背面改为相机侧前方，并增加柔和补光、轮廓光与适度曝光提升；保留透明背景与 PBR 材质，不使用纯色覆盖材质。
- PNG 继续作为无模型/加载失败的可靠回退；自定义图片角色仍显示 PNG。
- 本轮不接入骨骼动画、尾巴、耳朵、眨眼、眼球注视或嘴部表情，不进入 M6-3。

本机回归重点：Debug/Release 右键菜单项一致；右键切换 PNG/3D 后偏好重启仍保留；Shift 拖动方向符合手势；小狗面部和胸前亮度改善且眼鼻仍有层次；自定义角色无 3D 模型时只显示 PNG。
