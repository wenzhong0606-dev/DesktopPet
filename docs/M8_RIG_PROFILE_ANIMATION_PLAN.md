# M8 · Rig Profile 与角色专属动画映射计划

日期：2026-12-04  
基线：M7-5 兼容性回归代码已合并；M7 实机验收保留独立待办。

## 1. 目标与术语边界

M8 让每个导入的 GLB 角色可以把模型自身携带的动画组映射到桌宠的语义行为状态，使同一个 PetBehaviorEngine 状态机可以驱动不同角色各自的动画。

本计划中的 Rig Profile 首版**只管理语义行为状态到 GLB animation group 名称的映射**，不修改骨骼层级，不做动作重定向，也不生成新动画。它不是自动 Rig 工具。

现有行为状态：

- Idle
- Greeting
- Happy
- Excited
- Sleepy

现有 GLB 预览已经能枚举并手动播放 animation groups；生产桌宠目前只自动选择名称为 Idle 的动画组，否则退回第一个动画组。M8 把这种单一默认选择扩展为每角色可配置映射。

## 2. 数据模型与兼容策略（M8-1）

- AvatarProfile 新增 AvatarRigProfile，包含 IdleAnimationGroup、GreetingAnimationGroup、HappyAnimationGroup、ExcitedAnimationGroup、SleepyAnimationGroup。
- 空字符串表示未映射；v4 → v5 迁移创建空映射，不猜测用户模型中的动画命名。
- M8-1 已实现数据类、长度/控制字符校验、持久化更新方法和 v4 → v5 默认迁移；迁移、双角色隔离、无效输入及内置角色保护测试均已通过 Windows CI。PR #17 已合并。
- 所有映射都按 GLB 中实际 animation group 名称精确匹配；运行时遇到缺失/过期名称时安全回退，不导致模型加载失败。
- 只允许用户导入的 GLB 角色编辑 Rig Profile；图片-only 和内置比熊不写入用户 Rig Profile。
- UpdateRigProfile 校验输入长度、空值和角色类型，并保证角色之间配置隔离。
- 保存映射只写入本地 catalog，不改写原始 GLB。

## 3. 预览动作映射 UI（M8-2）

- 从 Babylon modelLoaded 消息读取真实 animation group 名称。
- 在 GLB 预览中为五种语义状态提供下拉映射；每项包含「未映射」和模型实际存在的动画组。
- 当前映射不存在于模型时显示缺失提示，不静默替换成其他动作。
- 用户可以在预览中试听已选动作，再保存或取消。
- 保存/取消遵循现有模态预览生命周期；取消不得写入 catalog。

## 4. 生产行为驱动（M8-3）

- MainWindow 将 PetBehaviorEngine 的 PetBehaviorState 转发给 MainWindow3DRenderer。
- 生产 runtime 根据当前角色 Rig Profile 查找 animation group。
- Idle、Sleepy 默认循环；Greeting、Happy、Excited 默认单次播放，状态机进入下一个状态后切换。
- 某状态没有映射时回退到该角色已映射的 IdleClip；仍不可用时回退到名称为 Idle 的组，再回退到第一个组；无动画模型保持静止。
- LOD/模型重新加载后重新应用当前行为状态，避免切换模型后动作丢失。
- 快速连续状态变化必须停止旧组并应用最新状态；renderer disposed 后忽略迟到请求。

## 5. 自动化测试与验收（M8-4）

- v4 → v5 catalog 迁移、空映射默认值、Rig Profile 保存/重载、越界/空值校验、双角色隔离。
- 运行时映射：精确命中、未映射回退、未知名称回退、无动画模型静止、transient/loop 播放策略。
- LOD 重载后重新应用当前行为状态；旧请求和 renderer disposal 不允许覆盖最新状态。
- PNG-only 角色、内置比熊双 LOD、M7 Transform 与现有 persona 行为不回归。
- Windows CI 通过后仍需目标设备验证真实 GLB 动画是否按预期循环、单次播放、切换及停止。

## 6. 非目标

- 自动骨骼识别、骨骼重命名或骨骼重定向。
- 将 Mixamo/其他外部动作重定向到不兼容骨架。
- 自动生成、下载或云端转换动画。
- 逐骨骼编辑、动作混合树、运动捕捉与复杂 cross-fade。
- 把没有动画的静态 GLB 自动变成带动画角色。

## 7. 实施顺序

1. M8-0：完成现状盘点与范围冻结（本文件）。
2. M8-1：AvatarRigProfile 与 schema v5。
3. M8-2：预览映射 UI、试听、保存/取消。
4. M8-3：生产行为状态驱动与安全回退。
5. M8-4：兼容性回归、Windows CI 与实机验收边界收口。


## M8 当前实施状态（2026-12-04）

- M8-0 现状盘点与范围冻结完成。
- M8-1 AvatarRigProfile schema v5 数据层已合并（PR #17，commit d79a6c75）；v4 → v5 空映射迁移和角色/validator 测试通过。
- M8-2 预览动作映射 UI、试听、缺失映射保留与 Transform/Rig Profile 原子保存已合并（PR #18，commit 580e7e75）。
- Windows CI：M8-1 Run 47303863158 通过 483 .NET / 37 Node；M8-2 Run 47306572151 通过 487 .NET / 37 Node，Debug/Release/Publish 全部通过，0 warnings/errors。
- M8-3 生产桌宠行为状态驱动尚未接入；目标 Windows 设备上的真实用户 GLB 试听、重启恢复和生产动画播放仍需现场验收。
- 下一步：M8-3 将 PetBehaviorEngine 当前状态发送到生产 Babylon runtime，按每角色 Rig Profile 播放对应动画，并实现安全回退、循环/单次策略、LOD 重载与快速状态变化保护。

## M8-2 当前实施结果（2026-12-04）

- PR #18 已合并（commit 580e7e75）。
- 预览 UI 读取 Babylon modelLoaded.capabilities.animations 的真实 animation group 名称，为 Idle/Greeting/Happy/Excited/Sleepy 提供映射选择和独立试听。
- 缺失的历史动画组名称保留为显式缺失选项，不会静默清空；静态模型可以清除旧映射但不会产生动画。
- Transform 与 Rig Profile 使用 AvatarCatalogService.UpdateModelPresentation 单次持久化，避免两个设置部分保存；取消不写入。
- Windows CI Run 47306572151：487/487 .NET、37/37 Node；Babylon bundle、GLB 检查、WebView2 target framework、Debug/Release/Publish 全部通过，0 warnings/errors。
- M8-2 自动化代码回归完成；目标 Windows 设备上的真实 GLB 映射试听、保存后重启和生产窗口显示仍需现场验收。
- 下一步 M8-3：把 PetBehaviorEngine 的当前状态发送给生产 Babylon runtime，按每角色 Rig Profile 播放对应动画，并实现映射缺失回退、transient/loop 策略、LOD 重载和快速状态变化保护。


## M8-3 生产行为状态驱动实现（2026-12-07）

- MainWindow 将 PetBehaviorEngine 的当前状态和当前角色 RigProfile 发送给 MainWindow3DRenderer；初始化完成后补发当前最新状态，避免 WebView2 初始化期间错过状态变化。
- MainWindow3DRenderer 使用单调递增 revision 发送状态与角色动画映射，Babylon runtime 丢弃迟到的旧 revision，避免快速连续交互时旧状态覆盖新状态。
- 生产 Babylon runtime 按 GLB animation group 名称精确匹配语义状态；未映射或映射失效时依次回退到该角色已映射的 Idle、名称为 Idle 的动画组、首个动画组；无动画模型保持静止。
- Idle / Sleepy 循环播放；Greeting / Happy / Excited 单次播放。重复触发同一瞬态状态会重新启动动作。
- 模型/LOD 替换期间暂停旧模型动画；新模型加载后重新应用最新行为状态。替换失败时恢复旧模型当前状态；renderer dispose 后忽略迟到更新并停止当前动画组。
- 新增 Node 行为动画控制器测试，覆盖精确映射、缺失/过期映射回退、静态模型、循环/单次策略、LOD 替换重应用、revision 防旧请求覆盖、替换失败恢复和释放后忽略更新。
- AvatarManagerWindow 预览保存 Rig Profile 后，会将当前活动角色的新映射即时同步到生产 renderer；非活动角色在下次切换/加载时应用。
- PR #20 已合并（commit `a3f9ec80`）；最终 PR-head Windows CI Run 47726341228 与合并后 main CI Run 47726618760 均通过 487 .NET / 47 Node，Debug/Release/Publish 全部成功，0 .NET warnings/errors。CI 自动生成的生产 runtime bundle 已提交（`d389e94a`）。真实用户 GLB 的循环/单次播放、动画切换和长时稳定性仍须目标 Windows 设备现场验收。


## M8-4 兼容性回归补强（2026-12-07）

- 将 M8 behavior animation controller 接入 NullEngine GLB 集成回归：直接加载仓库内真实 Bichon GLB，并通过角色 RigProfile 的 Idle 映射启动其真实 animation group。
- 将同一 controller 接入合成 GLB 2.0 fixture；在共享 Transform root/pivot 已应用变换的情况下，通过 RigProfile 启动 joint animation，同时验证 skin、骨骼与 MorphTargetManager 仍存在。
- 与现有回归共同覆盖 schema v1-v4 → v5 迁移、Rig Profile 角色隔离与原子保存、PNG-only/内置双 LOD feature gate、persona 行为状态、M7 Transform、旧请求/LOD 替换及 renderer dispose。
- PR #21 已合并（commit `4e0add80`）；PR Windows CI Run 47727139718 与合并后 main CI Run 47727588403 均通过 487 .NET / 47 Node，Debug/Release/Publish 全部成功，0 .NET warnings/errors。
- 该阶段只证明自动化兼容性；真实用户 GLB 的循环/单次动画视觉表现、长时运行和目标设备资源占用仍须在 Windows 设备现场验收。

 
## M8 自动化收口与目标设备验收（2026-12-07）

- M8-3 已合并 PR #20（commit `a3f9ec80`）；最终 PR-head CI Run 47726341228 与合并后 main CI Run 47726618760 均通过 487 .NET / 47 Node，Debug/Release/Publish 成功，0 .NET warnings/errors。
- M8-4 已合并 PR #21（commit `4e0add80`）；PR CI Run 47727139718 与合并后 main CI Run 47727588403 均通过 487 .NET / 47 Node，Debug/Release/Publish 成功，0 .NET warnings/errors。
- PR #22 文档同步已合并（commit `7720ea50`）；合并后 main CI Run 47729897846 通过 487 .NET / 47 Node，Debug/Release/Publish 成功，0 .NET warnings/errors。
- 自动化验证覆盖生产行为控制器、仓库真实 Bichon GLB、合成 skin/joint animation/Morph GLB、M7 Transform、角色隔离、状态回退、LOD 替换、快速状态 revision 与 renderer dispose。
- 新增 `docs/M8_FIELD_ACCEPTANCE_CHECKLIST.md`，覆盖五种行为状态、映射保存/角色隔离、单次/循环播放、快速交互、fallback、LOD、Skin/Morph、离线和长时运行。
- 自动化完成不代表 M8 现场验收完成。真实用户 GLB 的视觉表现、动画片段适配、切换观感和长时稳定性仍须在目标 Windows 设备执行；未执行项不得标记通过。
