# M6-5A：整体集成回归审查

日期：2026-12-04  
审查基线：main commit 7450dabb2341a9e4e5634ff0f5717048c4b4605b  
工作分支：m6-5a-integration-review  
状态：M6-5A 代码侧集成审查完成；审查发现独立 GLB 预览窗口的本地资源映射范围过宽，已在 M6-5B 首个增量中修复。M6-5A 不等于 M6-5 整体完成。

## 1. 审查范围与方法

本轮检查了以下实现和测试：

- WPF 主窗口初始化、显示模式选择和 PNG/矢量回退。
- 内置比熊、图片角色和 GLB-only 角色的切换、删除与重启恢复路径。
- CompanionIdentity 与聊天窗口的角色绑定。
- 本地记忆、主动关怀初始化与异常隔离。
- 托盘隐藏/恢复、窗口关闭和显式退出。
- WebView2 运行时探测、本地资源映射、导航与资源请求限制。
- Babylon.js render-loop、模型加载并发、LOD 与资源释放。
- GLB staging 导入、资源预算提示、硬限制和角色库持久化。
- 已有 .NET 与 Node 自动化测试及最近一次 Windows CI。

本轮是代码和 CI 审查；没有在本会话中访问用户本地工作区，也没有重新运行 M6-4 现场性能测试。

## 2. 集成路径审查结果

### 2.1 启动与 PNG 回退

- MainWindow 在构造阶段检查本地 3D runtime 与模型资产，并读取 BICHON_M6_3D_MAIN_WINDOW 开关。
- Window_Loaded 先加载设置、角色目录、伙伴身份和本地记忆，再加载当前角色图片并异步初始化 3D。
- 如果当前角色没有模型、3D 资产缺失、WebView2 不可用或 3D 初始化失败，界面保留图片/矢量显示路径。
- GLB-only 角色没有专属图片时使用内置比熊 PNG 作为视觉备用；角色 ID 与 CompanionIdentity 不因此改变。

审查判断：主路径与降级路径在代码中保持分离，没有发现 3D 初始化失败会直接阻断原有图片桌宠启动的确定性问题。

### 2.2 角色切换与删除

- SetActiveAvatar 在角色确实发生变化时先 ResetMainWindow3D，关闭聊天窗口，更新 ActiveAvatarId 和 CompanionIdentity，再加载图片、更新显示模式并初始化新 renderer。
- DeleteAvatar 在删除当前角色前关闭聊天并释放 3D renderer；删除成功后归档伙伴身份并切回内置比熊。
- MainWindow3DRenderer 的失败、LOD 变化回调捕获其所属 renderer 实例；旧 renderer 的延迟回调不会覆盖新角色状态。
- ImportedRuntimeModel 将用户模型路径限制在当前 GUID 角色目录中的 model.glb。

审查判断：角色身份、模型资源目录和 renderer 实例具有明确关联。快速切换与异常回调仍需在 M6-5B 做故障注入，不以静态代码审查替代运行时验证。

### 2.3 聊天、人格、记忆与主动关怀

- 当前角色切换时同步更新 CompanionIdentity，并关闭旧 ChatWindow，避免旧角色会话继续显示。
- ChatHistoryStore、CompanionMemoryStore 与 PersonalityGrowthStore 使用本地数据库；初始化失败分别记录日志并隔离可选功能。
- 主动关怀逻辑仍由原有策略与用户设置控制；3D renderer 不参与记忆、人格或提醒策略。
- GLB-only 角色的备用图片仅影响视觉呈现，不复用内置比熊的身份记录。

审查判断：3D 表现层与 Core 伙伴身份/记忆边界保持分离；未发现 3D 接入要求上传本地模型、聊天或记忆数据的路径。

### 2.4 托盘、隐藏/恢复与退出

- HideToTray 在隐藏窗口前将 renderer 设为 inactive，并关闭设置、角色管理、聊天和预览子窗口。
- ShowFromTray 恢复窗口并重新激活 3D render-loop。
- 普通窗口 Closing 被拦截并转为隐藏到托盘；只有显式 ExitApplication 才执行真正退出。
- ExitApplication 停止行为/诊断/点击定时器，取消天气请求，释放 3D renderer、动画、雪花、音频与 HTTP 资源，再关闭应用。

审查判断：托盘生命周期与显式退出路径清晰；常规隐藏不销毁当前角色数据，退出会执行 renderer teardown。

### 2.5 WebView2 与 Babylon.js renderer

- renderer 初始化前检查 WebView2 Runtime、本地 HTML/JS bundle 和 GLB 资产。
- 生产桌宠 renderer 通过本地虚拟主机和资源 allowlist 限制当前模型请求。审查还发现独立 GLB 预览窗口曾将整个 avatars 根目录映射给 WebView2，权限范围超过当前预览所需；已改为只映射选中角色的 GUID 目录，并通过 session 参数只允许读取精确的 model.glb 请求。预览窗口同时限制导航目标、屏蔽新窗口并过滤所有资源请求。
- WebGL context lost 后暂停渲染并等待恢复；超过 8 秒恢复期限才触发 PNG 回退。
- Dispose 会取消初始化与待处理 LOD 请求、停止 context recovery timer、解绑 WebView2 事件、请求 JS runtime dispose、停止并释放 WebView2 控件。
- Babylon.js render-loop 只有在 host active、document visible、context 未丢失且 runtime 未 dispose 时运行。
- 模型加载使用 request ID 识别过期请求；过期模型容器会被释放。runtime dispose 会停止 render-loop、停止动画并释放模型容器、scene 和 engine。

审查判断：生命周期控制具备明确的 stop/dispose 逻辑。JS dispose 请求是 best-effort 异步调用，最终还依赖 WebView2 控件释放；M6-5B 应覆盖快速切换、关闭和进程失败时的资源回收行为。

### 2.6 GLB 导入与资源边界

- GlbAvatarImportService 先将源文件复制到本地 staging，再检查 staging 副本，避免检查源文件后导入另一份内容。
- 20 MiB 为资源软提示，100 MiB 为硬上限；用户确认软提示后会再次检查 staging 副本，不绕过硬限制。
- GLB inspector 覆盖外部 URI、Sparse Accessor、材质纹理/sampler、节点图、骨骼、动画、Morph、顶点/三角面和估算资源预算。
- AvatarCatalogService 仅保存 GUID 角色目录下的 model.glb，并限制路径穿越和重解析点风险。

审查判断：导入链路具备 staging、检查、用户确认和本地存储边界。真实导入 UI 的软提示确认、损坏文件清理和删除后文件清理仍需单独现场确认。

## 3. 自动化测试与 CI 证据

现有测试覆盖包括：

- .NET：AvatarCatalogService schema 迁移与图片/模型角色管理、GlbAvatarImportService staging/软提示/删除路径、GlbAssetInspector 结构与资源预算、ImportedRuntimeModel URL/path allowlist、MainWindow3DFeatureGate、MainWindow3DRecoveryPolicy、MainWindow3DRotationMath。
- Node：render-loop policy、runtime diagnostics、adaptive LOD policy。
- 基线 Windows CI Run 47070466352：455/455 .NET 测试、14/14 Babylon.js Node 测试通过；Debug、Release、Publish 成功。M6-5B 预览隔离与新增 URL/staging 回归代码在 Windows CI Run 47251454667 验证通过：455/455 .NET、18/18 Node 测试通过，Debug/Release/Publish 成功，.NET 编译 0 warnings / 0 errors。

CI 证明代码构建、自动化测试和打包资源检查通过，不证明所有 WPF/WebView2/GPU 故障场景均已端到端验证。

## 4. 用户实机反馈的适用范围

用户于 2026-12-04 明确确认 M6-4 验收通过，并决定不再追加上传资料。用户设备没有独立显卡。用户确认冷启动、静置、旋转/拖动、隐藏/恢复、内置比熊/图片/用户 GLB/PNG 模式切换、断网启动与模型切换、PNG/3D 对比测试通过。

之前上传的性能日志约覆盖 64 分钟和 64 条周期快照。对话中分析的 FPS 中位数约 59.98、CPU 中位数约 2.4%、JS Heap 中位数约 83.28 MiB；采样期间未见 WebGL context lost。没有将日志、GPU 截图或未提供的 GPU 型号/驱动/显存数值复制或推断进仓库。

这些用户反馈为 M6-5A 的常规交互集成提供了实机证据；不代表 M6-3A 的所有导入器专项用例或 M6-3B 的故障注入场景均已执行。

## 5. 审查结论与遗留风险

### 结论

- MainWindow、角色切换、身份/聊天绑定、托盘生命周期、WebView2/Babylon renderer 与 GLB 导入路径均已完成代码审查。
- 发现并修复一项确定的本地文件访问范围问题：独立预览不再映射整个用户角色库，只映射当前角色目录，并只允许带当前窗口 session 的 model.glb 请求。
- 本轮 M6-5B 首个代码增量修改了独立预览的资源隔离逻辑、Babylon 预览 URL 协议，并补充 allowlist 查询参数回归测试；没有改动正式桌宠主窗口渲染路径。
- M6-5A 代码侧审查通过，但不代表 M6-5 整体完成。

### 保留的验证缺口

1. WPF MainWindow 与 WebView2CompositionControl 缺少完整的自动化端到端 UI 测试。
2. WebView2 renderer process failure、WebGL context loss 超时和初始化中断需要故障注入。独立预览资源隔离修复已提交，仍需 CI 验证并在目标 Windows 上冒烟确认。
3. 快速切换角色、旧异步回调、关闭窗口与退出时的 JS/WebView2 资源释放需要专项回归。
4. M6-3A 的软提示确认、外链 GLB 拒绝和角色删除已有服务层自动化测试；导入窗口的真实交互、staging 清理异常和用户模型材质/动画显示仍缺少完整 UI/实机端到端覆盖。
5. M6-3B 的强制 renderer failure、WebGL 恢复超时、损坏/删除当前 GLB 后重启回退仍需验证。

## 6. 下一步：M6-5B

继续进行代码侧异常与稳定性回归，优先检查并补强：

- 初始化取消、超时和窗口提前关闭。
- renderer failure 回调与快速角色切换竞态。
- WebView2 process failure 与 WebGL context restore timeout。
- 模型加载并发、旧容器释放和 LOD 请求取消。
- 应用退出时事件解绑、定时器停止与资源释放。
- GLB 导入失败时 staging 清理与角色目录一致性。

只有确实需要用户本机执行的故障场景才提出操作要求；不得把未执行的故障注入标记为通过。


## 7. M6-5B 首个自动化加固增量（2026-12-04）

在 GlbAvatarImportServiceTests 中补充 staging 清理断言：

- GLB 因外部 buffer URI 被拒绝后，staging 临时文件及空目录必须清理。
- 大模型触发资源软提示且用户取消时，staging 临时文件必须清理。
- 用户确认软提示并成功导入后，staging 临时文件同样必须清理。

这组断言验证服务层的拒绝、取消和成功三条退出路径，不替代 AvatarManagerWindow 的真实 WPF 对话框测试。对应 Windows CI 将在本 PR 最新提交上执行。


## 8. M6-5B：独立预览资源隔离修复

审查发现原 ThreeDPreviewWindow 将整个 LocalAppData 角色库目录映射到 desktop-pet-avatars.local，预览页面理论上可读取当前模型以外的本地角色文件。该范围大于单模型预览的最小权限需求。

已实施的修复：

- ThreeDPreviewWindow 通过 ImportedRuntimeModel.ResolveDirectory 校验路径后，只映射当前角色 GUID 目录。
- 预览页不再接收 avatarId/model.glb 相对路径，而使用每个预览窗口随机生成的 session。
- Babylon.js 只请求 desktop-pet-avatars.local/model.glb?session=<session>。
- WebResourceRequested 使用 ImportedRuntimeModel.IsAllowedResource 过滤请求；其他角色目录、catalog.json、其他文件、外部主机、错误 session、额外 query 和 fragment 均拒绝。
- NavigationStarting 仅允许本地 babylon-preview.html；NewWindowRequested 一律拦截。
- 关闭预览窗口时解绑资源/导航/新窗口/导航完成/进程失败事件，再停止并释放 WebView2；导航失败、渲染进程失败或初始化异常时也会立即隐藏并释放预览 renderer。
- ImportedRuntimeModelTests 增加额外 query 和 fragment 拒绝断言；新增 imported-model-routing.js 将 preview URL 解析为固定模型文件和 session，并用 Node 测试覆盖空查询、有效 session、缺失/错误 session、重复参数和未知参数。

该修复不改变生产透明桌宠的 GLB 加载路径，也不影响 PNG 回退。Windows CI Run 47251454667 与 47251933056 均已通过；PR #2 已 squash merge 到 main，merge commit 为 fbf6f33f7aa45cf6e5bafb684a3c85db4df1d380。接下来继续其余 M6-5B 故障回归。


## 9. M6-5B 预览失败释放与 URL 解析回归

继续加固独立预览的失败路径：

- ThreeDPreviewWindow 在初始化异常、主页面导航失败、WebView2 渲染进程失败和窗口关闭时统一调用 DisposeRenderer。
- DisposeRenderer 幂等执行：先标记 disposed，再解绑资源/导航/弹窗/完成/进程事件，停止 CoreWebView2 并释放 WebView2 控件。
- Babylon preview 的 imported-model-routing.js 只接受无 query 的内置模型模式，或精确的 model=imported + 单个 32 位 session 参数；拒绝重复参数、未知参数和格式错误 session。
- 新增 Node 测试覆盖内置模型 URL、合法 imported URL、缺失/错误 session 和额外 query。
- Windows CI Run 47251454667 与合并前最新 PR Windows CI Run 47251933056 均通过：18/18 Node 测试、455/455 .NET 测试通过，Debug/Release/Publish 成功，.NET 编译 0 warnings / 0 errors。该 CI 不等同于用户 Windows UI 故障注入验收。


## 10. M6-5C 技术选型决策（2026-12-04）

### 决策

**继续采用 WPF + WebView2 + 本地打包 Babylon.js；不迁移到 WPF Viewport3D，也不启动 3D 渲染器重写。** PNG/矢量显示继续作为无模型、运行时不可用和渲染失败时的降级路径。

### 决策依据

- 目标 Windows 设备上的 M6-4 性能与长时间运行验收已由用户明确确认通过；已分析日志约 64 分钟、64 条周期快照，FPS 中位数约 59.98，CPU 中位数约 2.4%，采样期间未见 WebGL context lost。
- 用户确认内置比熊、图片角色、用户 GLB、PNG/3D 切换、隐藏/恢复、拖动/旋转、离线启动与模型切换等常规场景通过。
- 当前 Babylon.js 路径已覆盖本项目需要的 GLB、PBR 材质、骨骼、Morph Target、动画、LOD 与模型资源预算；没有观察到必须迁移渲染器才能解决的实际性能或功能问题。
- WebView2 作为 WPF 隔离渲染层，已有运行时探测、本地资源打包、导航/资源 allowlist、WebGL context 恢复期限和 PNG 回退。
- 转向原生 WPF 3D 会新增 GLB/glTF loader、PBR、骨骼、Morph、动画和模型资源生命周期实现成本；当前没有足够证据证明这笔重写成本能换来目标设备上的实际收益。

### 必须保持的架构约束

1. Babylon.js 与 glTF loader 固定版本并随应用本地打包；运行时不得依赖 CDN、远程脚本或远程模型。
2. WebView2 Runtime 不可用或初始化失败时，原有 WPF PNG 桌宠必须继续可用。
3. 用户 GLB 只从当前角色本地目录加载；预览和生产 renderer 均执行精确资源 allowlist。
4. GLB 导入继续执行结构与资源预算校验；软提示不能绕过硬限制。
5. 不将 WebGL capability 上限或模型估算内存误报为实际 GPU 显存。

### 重新评估触发条件

只有在后续真实模型和设备测试中出现以下证据，才重新评估引擎：

- WebView2 Runtime 无法以可维护方式离线部署或更新。
- 多个目标设备出现可复现的 WebView2/WebGL 稳定性或兼容性缺陷。
- 在模型预算和 LOD 优化后仍无法达到用户体验要求。
- 出现无法通过资源隔离、权限收紧或 Babylon.js 升级缓解的安全问题。

M6-5C 决策完成。M6-5B 的故障与资源隔离回归仍须通过 CI 和适用的 Windows 冒烟检查；技术选型决定不替代这些验收。


## 11. M6-5D 文档收口记录（2026-12-04）

- M6-4 用户验收状态已同步到 M6-4 验收文档、M6 技术计划、PROJECT、产品路线图和 README。
- M6-3A/B 文档明确区分 M6-4 用户确认的常规模型切换/离线/交互场景，与未单独执行的导入 UI、损坏文件清理和故障注入用例。
- M6-5A 集成审查、M6-5B 预览资源隔离修复、导入 staging 清理断言、URL/session 路由测试及 M6-5C 技术选型决策已合并。
- PR #2：https://github.com/wenzhong0606-dev/DesktopPet/pull/2
- Merge commit：fbf6f33f7aa45cf6e5bafb684a3c85db4df1d380
- 合并前最新 PR Windows CI Run 47251933056 成功：455 .NET / 18 Node 测试通过；Debug/Release/Publish 成功，.NET 编译 0 warnings / 0 errors。合并后 main Windows CI Run 47252508194 也成功，并由工作流生成/提交更新后的 Babylon viewer 与 desktop-pet runtime bundles（viewer bundle commit 09561c7，runtime bundle commit 2f45bb6）。

M6-5D 文档同步完成；M6-5 已按代码与架构审查目标关闭。生产 renderer 的 WebView2 进程失败、WebGL context-loss 超时、快速切换与退出释放等现场故障注入作为延期风险保留，没有执行的项目不标记为通过。M7-2 已合并，当前继续推进 M7-3 生产 Transform 应用。


## 12. M6-5 阶段结论（2026-12-04）

**M6-5 按原定目标关闭，带有明确记录的非阻断遗留风险。**

- M6-5A：整体集成代码审查完成；发现的预览本地文件映射范围问题已修复。
- M6-5B：GLB 预览资源隔离、staging 清理、session URL 校验和预览失败释放已实现；Windows CI 通过。
- M6-5C：决定保留 WPF + WebView2 + 本地 Babylon.js，不进行没有实测依据的原生渲染器重写。
- M6-5D：验收状态、技术决策和遗留风险已同步到项目文档。
- PR #2 和 PR #3 均已合并；M7-0 产品化盘点已进入 main。

### 明确延期、不宣称通过的项目

- 人为终止 WebView2 renderer process 后的实机恢复。
- 人为触发 WebGL context-loss 且超过恢复期限的实机回退。
- 当前 GLB 被外部删除/损坏后重启的现场验证。
- M6-3A 导入窗口软提示确认、异常 staging 清理等完整 WPF 端到端操作。

这些场景不属于已通过的测试；保留为 M7 期间的稳定性回归风险，不阻断 M6-5 的代码/架构审查收口。
