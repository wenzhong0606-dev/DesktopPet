# M6-2C：3D 性能与稳定性

状态：进行中。M6-2B 已由用户于 2026-12-03 确认完成。  
基线：main 分支；M6-2B 完成后的提交。  
目标：在不改变 M6-2B 视觉与交互行为的前提下，提升 3D Runtime 的恢复能力、资源生命周期管理和可观测性。

## 1. 范围与原则

本阶段覆盖：

- 3D 首次加载时间与阶段耗时诊断。
- WebView2 / Babylon Runtime 生命周期与可见性管理。
- WebGL context lost / restored 处理，以及超时后 PNG 回退。
- LOD0 / LOD1 自适应策略。
- FPS、几何复杂度、内存可用指标和渲染资源优化。
- DPI、多显示器、窗口隐藏/恢复、系统休眠/唤醒。
- Debug、Release 与最终发布包一致性。

原则：

- M6-2B 的模型优先、PNG 手动切换、朝向、旋转、灯光和菜单行为保持不变。
- WebGL context lost 不立即销毁 WebView2；先给浏览器恢复上下文的机会。
- WebView2 渲染进程崩溃、导航失败、Runtime 初始化失败等不可恢复故障继续立即回退 PNG。
- 隐藏窗口或页面不可见时停止 Babylon render loop；恢复可见时只恢复一个 render loop。
- 不把 JavaScript heap 当作 GPU 显存，不在不支持的环境中伪造内存数据。
- 不引入云端模型、CDN 或遥测。

## 2. 当前实现进展

### 2.1 已纳入本轮代码

- [x] 记录本地 GLB 资源校验耗时与 LOD0/LOD1 文件大小。
- [x] 记录 WebView2 Core 初始化耗时。
- [x] 记录导航后到首帧的耗时，以及总初始化耗时。
- [x] 记录模型加载耗时、LOD 和网格数量。
- [x] WebGL context lost 时调用 preventDefault，允许浏览器尝试恢复。
- [x] WebGL context restored 后重新 resize/render，并向宿主发送恢复消息。
- [x] C# 宿主增加 8 秒恢复宽限期；超时仍未恢复才触发现有 PNG 回退。
- [x] 将宿主显隐状态与文档可见状态分开管理，修复页面从 hidden 恢复后 render loop 不再启动的问题。
- [x] 防止重复启动 Babylon render loop。
- [x] 扩充 Runtime diagnostics：FPS、硬件缩放级别、模型加载耗时、运行时长、宿主/页面活跃状态、WebGL 状态、网格数、顶点数、三角面数，以及浏览器支持时的 JS heap 使用量。
- [x] 3D 前台运行时每 60 秒记录一次宿主/Runtime 性能快照；包含工作集、私有内存、累计 CPU 时间和基于采样间隔估算的进程 CPU 占机器总逻辑核心容量百分比。
- [x] 为 WebGL 恢复超时策略增加单元测试。

### 2.2 尚待实现

- [x] 2C-04：基于持续 FPS 采样、阈值滞回和冷却时间的 LOD 自适应切换；用户手动选择 LOD 后，本次 Runtime 会话关闭自动切换。
- [x] 2C-05（基础快照）：增加宿主进程工作集、私有内存、累计 CPU 时间，以及浏览器支持时的 JS Heap 快照；这些数据不等同于 GPU 显存或瞬时 CPU 百分比。
- [x] 2C-05（持续采样）：3D 前台运行时每 60 秒采集 FPS、工作集、私有内存、累计 CPU 时间和进程 CPU 百分比。
- [ ] 2C-05（GPU）：评估是否需要引入 Windows 原生 GPU 性能计数器；当前不报告未经验证的 GPU 利用率或显存数据。
- [ ] 2C-06：完成多 DPI、多显示器、显示器热插拔、休眠/唤醒和长时间运行测试。
- [x] 2C-07（CI）：分别构建 Debug / Release，并验证两种输出目录和 framework-dependent publish 目录均包含完整 3D Runtime、Bundle、LOD0/LOD1 与主模型资源。
- [ ] 2C-07（实机）：在干净 Windows 环境验证 WebView2 Runtime、首次启动和实际安装包。

## 3. 故障处理策略

| 故障 | 处理 |
|---|---|
| WebGL context lost | 暂停渲染，等待最多 8 秒 |
| WebGL context restored | 恢复渲染循环，继续使用 3D |
| WebGL 恢复超时 | 触发宿主 RendererFailed，回退 PNG |
| WebView2 ProcessFailed | 立即回退 PNG |
| 本地页面导航失败 | 立即回退 PNG |
| Babylon 初始化/模型加载失败 | 首帧超时或 rendererError 后回退 PNG |
| 用户隐藏桌宠 | 宿主 inactive，停止渲染 |
| 页面 visibility hidden | 页面 inactive，停止渲染 |
| 页面重新可见 | 仅当宿主也 active 时恢复一个渲染循环 |

## 4. 验收矩阵

### 自动化

- [x] WebGL 恢复宽限期边界测试。
- [x] Runtime 可见性状态转换测试。
- [x] LOD 自适应策略阈值、滞回、冷却时间和手动覆盖测试。
- [ ] 初始化失败与回退状态测试。
- [x] Debug / Release 构建及运行资源完整性检查。
- [x] Framework-dependent publish 资源完整性检查。
- [ ] Runtime bundle 与源码构建一致性检查。

### Windows 实机

- [ ] 正常冷启动，记录资源校验、WebView2 初始化、模型加载、首帧耗时。
- [ ] 隐藏到托盘后等待，再恢复桌宠；确认恢复显示且无重复渲染。
- [ ] 模拟/观察 WebGL context lost 和 restored；确认 8 秒内恢复时不切 PNG。
- [ ] 持续丢失超过 8 秒时确认回退 PNG。
- [ ] 连续运行至少 30 分钟，记录 FPS、CPU、工作集和稳定性。
- [ ] 100%、125%、150%、200% DPI 检查角色比例与透明边缘。
- [ ] 双显示器、不同缩放比例、主显示器切换和热插拔。
- [ ] Windows 睡眠/唤醒后确认渲染恢复。
- [ ] Debug、Release 和安装包各自启动、切换 PNG/3D、隐藏/恢复、退出。

## 5. 本轮边界

本轮代码和自动化测试不能代替用户电脑上的 GPU 驱动、DPI、睡眠恢复及安装包实测。没有实际设备证据前，不标记 M6-2C 完成。
