# M6-4：3D 性能与长时间运行验收

状态：本地诊断采集代码已实现并通过 Windows CI；尚未在用户目标 Windows 设备完成测量。不得把自动化测试或 CI 当作 GPU 性能验收。

## 1. 本地诊断数据

生产桌宠在 3D 模式可见且处于活动状态时，每 60 秒采集一次快照：

- WebGL：版本、硬件缩放级别、最大纹理/立方体纹理/render texture 尺寸、vertex attrib、varying vectors、texture units、MSAA samples 上限。
- 运行时：FPS、模型加载耗时、运行时 uptime、WebGL context 状态、render-loop 状态。
- 模型负载：mesh/active mesh/material/texture 数量、顶点数、三角面数、动画组名称。
- JavaScript：浏览器支持时的 JS heap used。
- Windows 宿主：进程 CPU 使用率（按整机逻辑处理器容量归一化）、Working Set、Private Bytes。

日志路径：

`%LOCALAPPDATA%\BichonDesktopPet\logs\3d-performance.log`

超过 5 MiB 时轮转为一个备份文件。该日志仅保存在本机，不上传、不发起网络请求。采集不读取未屏蔽的 GPU renderer 字符串。

**限制：** WebGL 不提供可靠、跨驱动的实际 GPU 显存占用查询。日志记录的是模型复杂度和 WebGL 能力上限，不是显卡真实分配量。GPU 专用/共享内存需通过 Windows 任务管理器或性能监视器现场观察。

## 2. 目标设备记录

每次测试需人工记录：

- Windows 版本/build。
- CPU 型号、逻辑处理器数量、物理内存。
- GPU 型号、驱动版本；若为混合显卡，记录实际承担 WebView2/WebGL 的适配器。
- WebView2 Runtime 版本。
- 屏幕分辨率、缩放比例、电源模式。
- GLB 文件名、文件大小、顶点/三角面/纹理/动画复杂度。

不要求上传完整系统信息；只记录本轮诊断所需字段。

## 3. 测试步骤

1. 在目标 Windows 设备以 Release 启动应用，确认当前角色 3D 模式正常。
2. 冷启动至少 3 次，记录首帧耗时和 modelLoadMs。
3. 静置 5 分钟，记录 FPS、CPU、Working Set、Private Bytes 和 JS heap。
4. 连续旋转/拖动角色 2 分钟，观察 FPS 与 CPU 变化。
5. 最小化/隐藏窗口，再恢复；确认 render loop 停止并正确恢复。
6. 在内置比熊、图片角色和用户 GLB 之间切换；确认资源回收及 PNG 回退。
7. 断网启动/切换模型，确认本地资源仍能加载。
8. 至少连续运行 30 分钟；观察每分钟快照、内存趋势、context lost、异常退出及 GPU 专用/共享内存变化。
9. 与 PNG 模式进行相同场景对比，区分 WebView2/Babylon 基础开销与模型负载。

## 4. 判定原则

- 不预先虚构统一 FPS 或内存阈值；先在目标 AMD/Intel 参考设备采集基线，再根据实际使用体验确定预算。
- 运行期间不得发生未恢复的 WebGL context lost、桌宠进程退出或持续增长且无法回落的内存趋势。
- 隐藏/最小化时不得持续高频渲染；恢复后应能继续显示。
- 离线加载不得访问 CDN、模型站点或远程纹理。
- 如出现性能退化，先比较模型复杂度、硬件缩放级别、FPS、CPU、Working Set、JS heap 与 Windows GPU 内存，再决定是否降低模型预算或调整渲染策略。

## 5. 当前状态

- [x] 生产运行时本地采集 WebGL 能力与模型负载。
- [x] 宿主采集 CPU、Working Set 和 Private Bytes。
- [x] 60 秒周期快照和本地日志轮转。
- [x] CI 验证：Run 47069201861，455 .NET / 14 Node 测试通过。
- [ ] AMD/Intel 目标设备性能基线。
- [ ] 30 分钟稳定性与内存趋势测试。
- [ ] GPU 专用/共享内存现场观察。
