# M7-0：用户 3D 模型产品化盘点与实施计划

日期：2026-12-04  
基线：main 1c7d0b0d8b48f4ef690d3aaabd95b64d1d3a03d4  
状态：M7-0 盘点完成；M7-1 至 M7-5 的代码与自动化回归均已合并并通过 Windows CI。M7-5 的真实用户 GLB 现场验收仍待目标 Windows 设备执行，未标记通过。M6-5 未执行的实机故障注入仍作为延期风险，不标记通过。

## 1. 当前已有能力

### 导入与本地管理

- 当前只接受自包含 GLB 2.0；外部 buffer/image URI、网络共享路径和不支持的压缩扩展被拒绝。
- 20 MiB 是资源软提示，100 MiB 是硬上限；纹理、几何、顶点、三角面、骨骼、动画和 Morph 有独立预算。
- 导入先复制到本地 staging，再检查 staging 副本，随后保存到每个角色的 GUID 目录。
- 角色目录持久化名称、物种、人格资料、模型相对路径和来源/授权说明。
- 用户需确认拥有模型使用权或已获授权。
- 图片角色和 GLB-only 角色共存；GLB 失败时保留 PNG/矢量回退。

### 预览与生产显示

- AvatarManager 可打开独立 Babylon.js 预览窗口。
- 预览支持相机旋转/缩放、动画片段选择、Morph 控件和模型复杂度信息。
- 生产透明桌宠由 WebView2 + Babylon.js 加载当前角色 GLB。
- 生产渲染器自动根据模型 bounding box 调整相机目标和视距，并播放 Idle 或第一个动画组。
- 生产桌宠支持内置比熊 LOD、图片/3D 切换、隐藏/恢复和失败 PNG 回退。

## 2. 现有数据模型与功能缺口

当前 AvatarProfile schema v3 的 3D 字段只有：

- ModelPath
- ModelLicense

没有持久化以下内容：

- 用户调整后的模型缩放、位置偏移和朝向。
- 模型能力摘要（动画组、skin/joints、Morph、纹理、顶点/三角面等）。
- 预览中的调整结果与生产桌宠之间的统一变换配置。

当前预览的相机缩放/旋转只改变相机，不会保存模型自身的 Transform。生产运行时也只执行自动 fitCamera；用户不能把预览中调整的模型比例、位置和朝向保存为角色设置。

## 3. M7 目标

让用户导入的 GLB 角色不只是“可以加载”，还可以在不修改原始模型文件的前提下，完成可持久化的展示适配：

1. 调整模型整体比例。
2. 调整模型在桌宠窗口中的位置。
3. 调整模型水平朝向。
4. 预览、保存、重置和取消调整。
5. 生产透明桌宠与独立预览使用同一套角色 Transform。
6. 清楚展示模型是否包含动画、骨骼、Morph 和纹理等能力。

不在 M7 实现自动 Rig、动作重定向、云端模型转换、模型市场或远程模型加载。

## 4. 分阶段实施

### M7-1：角色 Transform 数据模型

- AvatarProfile schema v3 升级到 v4。
- 新增 ModelTransform，默认值为 scale=1、offset=(0,0,0)、rotationY=0。
- v3 迁移必须保留角色 ID、图片/模型路径、授权说明、人设、昵称、创建时间和 settings.json 当前角色选择。
- 对 NaN、Infinity、负缩放和超范围值进行规范化或拒绝。
- 初期只支持均匀缩放和绕 Y 轴旋转；不支持非均匀缩放。

### M7-2：独立预览调整 UI

- 在 GLB 预览中增加模型缩放、位置和朝向控制。
- 预览变化即时生效。
- 提供恢复自动适配、保存和取消。
- 保存写回本地角色目录 catalog，不修改原始 GLB。
- 预览窗口关闭后释放 Babylon 容器与 WebView2 资源。

### M7-3：生产桌宠应用 Transform

- MainWindow 根据当前 AvatarProfile 读取 Transform。
- MainWindow3DRenderer 通过版本化本地消息或 JSON 序列化参数将 Transform 传入 runtime。
- Babylon runtime 在模型 root/container 层应用统一 Transform，避免逐 mesh 修改造成骨骼和 Morph 不一致。
- 动画、skin、Morph、LOD 和自动相机适配必须保持正常。
- PNG-only 角色不受影响。

### M7-4：模型能力摘要

- 复用 GLB inspector 和 Babylon runtime 已有信息。
- 展示动画组数量/名称、skin/joints、Morph targets、纹理、mesh、顶点和三角面。
- 区分“静态模型”“带动画模型”“带骨骼模型”“带 Morph 模型”。
- 能力摘要是描述，不承诺自动补齐模型缺失的 Rig 或动作。

### M7-5：兼容与验收

- 图片角色与历史 catalog 迁移回归。
- 内置比熊双 LOD 回归。
- 用户 GLB 预览、保存 Transform、重启恢复和生产显示一致性。
- 断网运行与 PNG 回退。
- 动画、skin、Morph 兼容。
- 资源释放与性能回归。

## 5. Transform 设计原则

- Transform 只作用于模型实例，不重写或修改用户原始 GLB。
- 默认值保持当前自动适配行为。
- 建议以模型 bounding box 尺寸为归一化参考，避免不同 GLB 的原始世界单位导致滑块不可用。
- 首版只提供均匀缩放、XYZ 位置偏移和 Y 轴旋转；复杂轴向重定向与逐骨骼编辑留待后续。
- Transform 应在模型根节点/容器层应用，避免逐个 mesh 写入变换。
- 所有 Transform 值必须本地保存，离线可用；不得通过云端转换或遥测上传。

M7-1 已确定并校验首版范围：Scale 0.1–10.0，XYZ Offset -2.0–2.0（模型最大包围盒尺寸倍数），Y Rotation -180–180 度。UI 步长采用可连续拖动的小步长，不把模型尺寸或性能估算伪装成实测值。

## 6. M7-1 退出标准

1. schema v3 → v4 迁移通过自动化测试，旧角色和当前选择不丢失。
2. 未调整过的 GLB 默认显示与当前版本一致。
3. Transform 只影响选中角色，不影响其他角色或内置比熊。
4. 保存后重启仍恢复相同 Transform。
5. 预览和生产透明桌宠应用相同 Transform。
6. 动画、skin、Morph 和材质不因 root transform 失效。
7. PNG-only 角色和既有聊天/人格/记忆功能无回归。
8. Release 构建和 Windows CI 通过。

## 7. M6 收口边界

M6-4 已由用户明确验收通过。M6-5A 集成审查、M6-5C 技术选型和 M6-5D 文档同步已完成；M6-5B 的 GLB 预览资源隔离、staging 清理和 session URL 测试已合并并通过 Windows CI。

仍未实际触发的 WebView2 进程失败、WebGL context-loss 超时和生产 renderer 故障注入保留为明确遗留风险，不虚报为通过。M7-0 仅完成盘点与计划；M7 实施开始前应先在项目状态中明确 M6-5 的风险关闭/延期决定。


## 8. M7-1 数据模型首个实现增量（2026-12-04）

已实现的代码切片：

- 新增 AvatarModelTransform：均匀 Scale、归一化 OffsetX/Y/Z 和 RotationYDegrees。
- 新增 AvatarModelTransformValidator：加载旧/异常数据时将非有限值回退到默认值并将有限越界值夹到安全范围；服务层更新时严格拒绝非有限和越界输入。
- 首轮范围：Scale 0.1–10.0；每个轴 Offset -2.0–2.0（单位为模型最大 bounding-box 尺寸的倍数）；Y 轴旋转 -180–180 度。
- AvatarProfile 新增 ModelTransform，默认值为单位缩放、零偏移、零旋转。
- AvatarCatalogService schema v4；schema v3 旧角色迁移时默认 Transform 为 identity，并保留模型路径、授权说明、角色 ID、人设和 settings.json 当前选择。
- 新增 UpdateModelTransform，仅允许用户导入的 GLB 角色更新 Transform；内置比熊和图片-only 角色不能误写模型变换。
- 增加 schema v3 → v4、Transform 保存/重载、非法值夹紧、更新输入拒绝、内置角色保护和 clone 隔离测试。PR #4 已合并（cd7ab36a）。Windows CI Run 47255028314：464/464 .NET 测试、18/18 Node 测试通过；Debug/Release/Publish 成功，0 .NET 编译警告/错误。

本切片只完成 Core 数据模型与持久化；预览 UI、Babylon root transform 和生产桌宠应用 Transform 属于后续 M7-2/M7-3，当前不宣称用户已经能在界面调整模型。


## 9. M7-1 验证与下一步（2026-12-04）

M7-1 schema v4 与 ModelTransform 数据层已合并到 main（PR #4，commit cd7ab36a3ba99e8013db0d418d8e9cc527269ecf）。Windows CI Run 47255028314 通过：464 .NET / 18 Node 测试，Debug/Release/Publish 成功，0 .NET warnings/errors。

M7-2 的独立预览 Transform 控件已合并（PR #7，commit 6f7ae467），Windows CI 通过 466 .NET / 27 Node 测试，Debug/Release/Publish 成功。当前进入 M7-3，将同一套已保存 Transform 应用于生产透明桌宠，并在保存后同步更新当前活动角色。


## 10. M7-2 独立预览 Transform 控件（2026-12-04）

### 已实现的代码切片

- AvatarManager 打开用户 GLB 的独立预览时，将当前 AvatarCatalogService 与 avatar ID 传入 ThreeDPreviewWindow；预览以模态方式打开，避免预览期间删除或替换当前模型。
- ThreeDPreviewWindow 新增整体缩放、XYZ 归一化位置偏移和 Y 轴旋转滑块。范围与 M7-1 数据校验一致：Scale 0.1–10.0、Offset -2.0–2.0、RotationY -180–180 度。
- WebView2 仅在本地预览页发送 modelLoaded 消息后启用滑块；页面来源和路径经过校验。WPF 使用递增 revision 调用本地 viewer API，旧 revision 不覆盖较新的拖动结果。
- Babylon preview viewer 在模型容器外建立 model transform root 与居中 pivot parent；GLTF 原始节点的 authored local transforms 不被修改，以保持 animation、skin 和 Morph track 的语义。Transform 只作用于模型实例。
- 位置偏移以原始模型最大 bounding-box extent 为单位；旋转与缩放围绕 bounding-box 中心执行。
- 「恢复自动适配」将 Transform 还原为 identity 并重新 fit camera；「保存模型设置」调用 AvatarCatalogService.UpdateModelTransform 写回本地 catalog；「取消（不保存）」及关闭窗口均丢弃本轮未保存修改。
- 原始 model.glb 文件不被修改；M7-3 将把已保存 Transform 应用于生产 MainWindow。

### 自动化覆盖与验收边界

- Node 新增 model-transform tests：identity、归一化 XYZ offset、scale/rotation 参数校验、非法 bounds 拒绝。
- M7-1 已有 .NET 测试覆盖 Transform 持久化、重载、边界校验和 built-in 角色保护。
- Windows CI Run 47276809315 已通过 WPF/XAML 编译、Babylon bundle、466 .NET / 27 Node 测试及 Debug/Release/Publish。
- 尚未执行用户实机对真实 GLB 的视觉调整、保存后重启、动画/skin/Morph 同时播放的现场检查；这些不标记通过。



## 11. M7-3 生产桌宠应用 Transform（2026-12-04）

### 已实现的代码切片

- MainWindow 根据当前 AvatarProfile 读取并规范化 ModelTransform；MainWindow3DRenderer 将 transform JSON 作为本地 runtime page query 参数传入，Babylon 在首帧前于模型 root/pivot 层应用变换。
- 生产 runtime 使用与预览一致的 centered root/pivot 层级；GLTF authored local transforms 不被改写，animation、skin 与 Morph 仍在原始节点层级中运行。
- 生产相机 fit 使用未变换的基础模型 bounds；窗口 resize 时继续使用基础 bounds 重新计算相机，避免缩放后的模型尺寸反向抵消用户保存的 Scale。
- MainWindow 在异步 WebView2 初始化完成后重新读取 AvatarProfile，再应用最新 Transform，避免启动期间用户保存新设置造成旧快照覆盖。
- AvatarManagerWindow 在模态预览返回「保存」后调用 MainWindow callback；如果保存的是当前活动角色，MainWindow3DRenderer 通过 revision 有序的 setModelTransform API 即时更新当前生产模型。非活动角色在下次切换时读取其持久化 Transform。
- ThreeDPreviewWindow 使用 DialogResult 区分保存与取消；取消或关闭不触发生产更新，保存只修改 catalog，不改写 GLB 文件。
- model-transform.js 新增 parseModelTransformJson；生产 runtime 对缺失/损坏的 query JSON 安全回退 identity。Node 测试覆盖合法 Transform、非法输入回退和 centered pivot。

### 自动化覆盖与验收边界

- M7-2 已通过 Windows CI：466/466 .NET、27/27 Node；Debug/Release/Publish 成功，0 .NET warnings/errors。
- M7-3 已合并（PR #8，commit 3420f1a8）；Windows CI 通过 466 .NET / 29 Node 测试，Debug/Release/Publish 成功，0 warnings/errors。
- 尚未执行目标 Windows 设备的真实用户 GLB 视觉对比、保存后重启、活动角色即时更新、动画/skin/Morph 同时播放检查；不标记实机验收通过。
- M7-4：模型能力摘要与资源/动画信息展示，当前进行中。


## 12. M7-4 模型能力摘要与资源/动画信息（2026-12-04）

### 已实现的代码切片

- 独立 GLB 预览的右侧「模型能力摘要」面板复用现有 GlbAssetInspector 结构检查结果，不重复解析 GLB。
- 展示 GLB 文件大小、节点/网格/图元数量、顶点/三角面、动画组与通道数、骨骼组与关节数、Morph targets、图像数量。
- 展示纹理、几何缓冲区与合计资源估算，并明确标注「非实测显存」；这些值来自导入前的静态 GLB 估算，不冒充 GPU 实际占用。
- Babylon modelLoaded 消息携带运行时能力摘要：加载网格、顶点、三角面、材质、纹理、实际动画组名称、skeleton/joint 与 morph-target 计数。
- 能力分类包含静态模型、带动画模型、带骨骼模型和带 Morph 模型；静态检查与运行时数据合并，避免运行时检测到的能力被静态零值覆盖。
- 动画名称最多展示前 8 组，超过时显示总组数，避免大型模型的动画列表撑满预览面板。
- 新增 ModelCapabilitySummaryFormatter 纯格式化服务和 .NET 测试；Node 测试覆盖共享 MorphTargetManager 去重和异常能力计数归一化。
- 面板仅在可编辑的用户 GLB 预览中展示；原始 GLB、角色持久化 schema 和生产桌宠渲染行为不变。

### 自动化覆盖与验收边界

- 新增 6 个 .NET formatter 测试和 2 个 Node runtime-diagnostics 测试。
- Windows CI Run 47291467953 已通过：472/472 .NET、31/31 Node；Babylon bundle、JavaScript/GLB 检查、WebView2 目标框架、Debug/Release/Publish 全部通过，0 .NET 编译警告/错误。
- CI 的 Node 环境仍输出依赖链的 punycode deprecation 提示，不影响测试结果。
- 尚未进行真实 GLB 的 UI 可读性、资源估算对照和动画组名称现场验收；不标记实机验收通过。
- PR #9 已合并；下一阶段 M7-5 进行兼容性与回归验收。


## 13. M7-5 兼容性与整体回归（2026-12-04）

### 自动化回归覆盖

- AvatarCatalogService：schema v1/v2/v3 迁移、GLB 元数据保留、Transform 保存/重载、范围校验、内置角色保护；本轮新增两个用户模型角色之间 Transform 独立保存/重载测试。
- MainWindow 3D feature gate：默认 3D 选择、PNG 显式回退、运行时页面/bundle/双 LOD 资产检查、初始 LOD 选择。
- ImportedRuntimeModel：当前 session 仅允许当前用户 GLB 与本地打包资源，拒绝其他文件、错误 token、异常路径和非本地 URL。
- GlbAssetInspector：GLB 2.0 结构、纹理/几何预算、skin/joints、animation、Morph、索引、稀疏 accessor、节点图与 PBR sampler 兼容性。
- Babylon Transform root/pivot：预览与生产 runtime 统一复用 model-transform-node.js；新增 NullEngine 测试验证 authored node-local transforms 不被改写、root 统一缩放/偏移/旋转、释放时 detach 节点而不 dispose 原始模型节点。
- Renderer lifecycle：已有 context-loss recovery、disposed/stale timer、single failure signal、latest model request、render-loop stop 与 dispose 测试。

### 验收边界

- M7-5 PR #10（共享 Transform/兼容回归）、PR #12（仓库真实 GLB 动画加载）、PR #13（skin/joint animation/Morph 组合回归）和 PR #16（目标设备现场验收清单）均已合并；对应提交分别为 `8cd07d89`、`b04250e3`、`96a6b92c`、`77f8b595`。PR #10 合并前/后 CI Run 47293741889、47294706817 通过 473 .NET / 35 Node；PR #12 Run 47297165938 通过 473 .NET / 36 Node；PR #13 Run 47298154986 和 PR #16 合并后 main Run 47299773516 均通过 473 .NET / 37 Node。Debug/Release/Publish、Babylon bundle、GLB 检查和 WebView2 target framework 均通过，0 .NET 编译警告/错误。
- 自动化测试不等于真实 GLB 播放验收；真实用户模型的动画、skin、Morph 同时播放、预览保存后生产画面一致、重启恢复、离线切换、透明窗口观感和目标设备资源表现仍需实机确认。
- 不要求用户上传日志或模型文件；未执行的现场项目继续标记为待验收，不虚报通过。

### M7-5 自动化收口记录（2026-12-04）

- 共享 Transform root/pivot 模块现由预览和生产 runtime 共用 attach/apply/dispose 三个入口，降低两条渲染路径的实现漂移。
- NullEngine 覆盖原始 GLTF root 的局部 position/rotation/scaling 保持不变、pivot 居中抵消、root 上的 scale/normalized XYZ offset/Y rotation，以及释放时 detach 原始节点。
- AvatarCatalogService 覆盖两个用户 GLB 角色的 Transform 独立保存和重载。
- PR #10 已合并；merge commit 8cd07d899da9b67fc2ecb683fc6f2cdcd0fd07cc。
- 合并前 Windows CI Run 47293741889、合并后 main Run 47294706817 均通过 473 .NET / 35 Node；Debug/Release/Publish、Babylon bundle、GLB 检查、WebView2 target framework 均通过，0 .NET warnings/errors。
- 未完成的现场验收：真实用户 GLB 的 animation + skin + Morph 联合播放；预览保存与生产显示一致性；应用重启后 Transform 恢复；断网与 PNG fallback；透明窗口观感及目标设备资源/帧率。以上均保留为待现场验收，不从 CI 推断通过。

### M7-5 真实 GLB 动画加载补充验证（2026-12-04）

- PR #12 已合并（merge commit b04250e3）。
- 新增 Node/Babylon NullEngine 测试，从仓库 assets/3d/bichon-companion.glb 读取真实 GLB，并通过 Babylon glTF Loader 导入 AssetContainer。
- 测试验证真实动画组 “Gentle idle and tail wag” 与两个 targeted animation targets 保留在共享 Transform pivot 子树内；模型实例 Transform 应用后动画组可以启动并推进一次 Scene render。
- GLTF Loader 会创建包装 root；测试按真实 parent ancestry 检查动画目标归属，而不假设 animation target 就是 container.rootNodes[0]。
- PR #12 Windows CI Run 47297165938 通过 473 .NET / 36 Node，Debug/Release/Publish、bundle、GLB 检查全部通过，0 .NET warnings/errors。
- 仓库内 Bichon GLB 只有 animation，不包含 skin 或 Morph targets；因此本测试不能替代用户 GLB 的 skin/Morph 联合播放现场验收。

### M7-5 skin / joint animation / Morph GLB 集成回归（2026-12-04）

- PR #13 已合并（merge commit 96a6b92c）。
- 新增程序化构造的最小 GLB 2.0 fixture，包含 POSITION、JOINTS_0、WEIGHTS_0、2-joint skin、joint rotation animation 与 1 个 Morph target。
- 测试使用 Babylon glTF Loader + NullEngine 实际导入 GLB，验证 skeleton/bones、animation group、MorphTargetManager 在共享 Transform root/pivot 挂接和应用变换后仍存在；动画 target 仍位于 pivot 子树下，动画可启动并执行一次 Scene render。
- PR #13 Windows CI Run 47298154986 通过 473 .NET / 37 Node；Debug/Release/Publish、Babylon bundle、GLB 检查全部通过，0 .NET warnings/errors。
- 这是受控合成 fixture 的自动化集成测试，不能代替用户真实模型在目标设备上的长时动画、复杂材质、多个 skin/morph 组合和帧率验收。

### M7-5 现场验收执行材料（2026-12-04）

- 新增 docs/M7_5_FIELD_ACCEPTANCE_CHECKLIST.md，覆盖历史 PNG 角色/catalog、内置双 LOD、PNG 回退、GLB 导入与能力摘要、Transform 保存/取消/重启恢复、animation/skin/Morph 联合播放、资源释放、离线运行和透明窗口。
- PR #16 已合并（commit `77f8b595`）；合并后 main Windows CI Run 47299773516 通过 473 .NET / 37 Node，Debug/Release/Publish、Babylon bundle、GLB 检查和 WebView2 target framework 全部通过，0 .NET warnings/errors。PR #16 只合入现场验收清单，不代表现场项目已经执行。
- 清单要求记录目标设备 OS/WebView2/GPU/commit 和模型 hash；无需上传用户 GLB 或个人诊断数据。
- 现场项保持“未执行”，直到目标 Windows 设备真实操作完成。
