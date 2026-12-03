# M6-3B 用户 GLB 生产桌宠接入

状态：M6-3B 代码与自动化回归通过（最新 Windows CI Run 47069201861，.NET 455/455、Node 14/14）；M6-3A 与 M6-3B 真实 Windows 验收仍按用户决定暂缓，未标记为实机通过。

- 角色管理允许 GLB-only 角色设为当前角色，保存 ActiveAvatarId；新选中的 GLB 默认启用 3D，重启保留显示偏好。
- 生产透明 WebView2 + Babylon 使用本地 GLB；用户模型启动前重新检查文件和资源预算。
- 用户模型只有一个 GLB，不使用内置比熊 LOD，也不启用自适应 LOD；内置比熊保留原来的双 LOD。
- 切换角色先释放旧 CompositionControl，再创建新实例；过时的初始化不得覆盖新角色。
- GLB-only 角色无专属 PNG 时使用内置比熊 PNG 作为备用显示，若图片也不可读则使用既有矢量回退；不改变用户角色 ID、聊天身份。此版本不生成专属缩略图。
- 渲染初始化失败、进程失败或 WebGL 恢复超时回退图片，右键可重试；关闭 3D 后仍可切换回 3D。
- 仅映射当前角色 GUID 目录，限制模型资源 URI 为 /model.glb 加随机会话标识，防止切换时复用浏览器缓存；禁止外部资源请求与新窗口。
- 保留原拖动、Shift 旋转、托盘、右键、行为与聊天逻辑。尚不为任意第三方骨架做动作语义映射。

## 合并验收闸门

- 真实 Windows：导入并设为当前角色，首次渲染正确；切换内置角色、图片角色、另一个 GLB，反复操作及重启。
- PNG/3D 模式切换、隐藏/恢复、拖动、旋转、右键与聊天身份；检查 GLB-only 备用图片身份不变。
- 损坏或删除模型后启动、渲染进程异常、WebGL 恢复超时；不崩溃、可回退和重试。
- 断网、内存与显卡负载、长时间运行；M6-3A 未完成边界测试及模型兼容性在 M6-3C 补齐。


## CI 与资源策略记录

- 生产内置比熊 LOD 使用 `InspectBundledRuntimeAsset`，动画通道上限 768；用户导入始终使用 `InspectFile`，动画通道上限 512。内置 LOD 实际各有 680 条动画通道和 3,814 个输入关键帧。
- Sparse Accessor 结构已受支持并进行索引范围、顺序、对齐、缓冲视图和长度校验。
- 最新 CI Run 47069201861：Windows Debug / Release / Publish 成功；.NET 455 passed / 0 failed / 0 skipped；Babylon.js 14 项 Node 测试和 GLB 静态检查成功。
- M6-3A 和 M6-3B 的真实 Windows 运行验收仍待后续完成。


## Renderer lifecycle follow-up

- Renderer failure and LOD callbacks now capture their originating renderer instance. Delayed callbacks from a disposed avatar cannot fail or overwrite the status of a newly selected avatar.
- Application shutdown reuses the same renderer teardown path as avatar switching, ensuring event handlers are detached before WebView2 disposal.
- Follow-up Windows CI Run 47058164041 passed: Debug, Release and publish asset validation succeeded; .NET 433 passed / 0 failed / 0 skipped.


## M6-3C complexity budget regression

- Added exact-limit and over-limit tests for triangle count, accessor-derived geometry memory, per-skin and aggregate joints, animation channels and keyframes, and per-primitive and aggregate Morph Targets.
- Windows CI Run 47058965081 passed: 441 .NET tests, 0 failures; Debug / Release / Publish and 12 Babylon.js Node tests passed.
- Real-device GLB visual, WebGL, interaction, offline, and soak validation remain outstanding.


## M6-3C compatibility follow-up

- Schema v2 → v3 avatar catalog migration is now covered, including identity/persona/image/settings preservation.
- GLB inspector validates PBR and material texture references, sampler indices and legal filter/wrap values; it also rejects invalid node parentage, cycles, scene roots and default-scene indices.
- Windows CI Run 47069201861 passed: 455 .NET tests and 14 Babylon.js Node tests; Debug / Release / Publish and static asset checks passed.
- These results do not replace real Windows rendering, transparency, offline, interaction or soak acceptance.
