# M5 语音交互架构（设计稿）

M4-D5-4，2026-11-29。仅设计，不引入采集代码或 SDK。D5-3 CI 已通过。

## 网络选型硬约束（用户明确要求）

默认外部服务必须采用国内服务商及中国大陆服务节点，目标为无需 VPN 的大陆网络。不得默认使用境外网站或隐式回退到境外节点。实际可达性、账号资质、价格、模型、地域和数据处理条款须在选型时核实，不能由服务商名称推断。离线桌宠、文字输入、记忆管理及本机时间不依赖外部网络。失败降级，不自动扩大授权。

现有 Qwen 默认端点 dashscope.aliyuncs.com 为国内服务候选，保留现有文字 Provider。现有 iplogs.com 和 Open-Meteo 是境外依赖，不符合新默认选型要求；登记迁移阻断项，候选冻结前处理默认调用路径。候选国内地理/天气服务包括高德、和风天气，IP 风险服务待验证；普通 IP 地理定位不等同于 VPN 风险检测。不能验证出口可信时停用自动定位，保留手动城市。不得把 VPN 出口当真实位置。国内 API 密钥缺失时天气可关闭，不影响本地关怀。

## M5 范围

按键开始/结束录音，明确录音指示，可取消；识别结果进入现有 Chat 输入框供用户确认发送；复用文字请求、角色上下文、记忆和成长管线，回复可选朗读。默认麦克风和自动朗读关闭，不做常开监听、唤醒词、声纹、克隆、实时全双工。语音不改变核心人格。录音默认仅内存，取消/完成释放，不写日志或历史音频；识别文本仅在发送后按原聊天策略持久化。ASR/TTS 分别明确云传输授权，TTS 仅发送需要朗读的回复文本。

## 模块与拟议契约

Core 保持无 WPF、无厂商 SDK：
- IAudioCapture: StartAsync(deviceId, ct), StopAsync(ct) -> AudioClip, CancelAsync(); App 层 Windows 实现。
- ISpeechRecognitionProvider: IsConfigured, RecognizeAsync(AudioClip, ct) -> SpeechRecognitionResult。
- ISpeechSynthesisProvider: IsConfigured, SynthesizeAsync(SpeechSynthesisRequest, ct) -> SpeechAudio。
- IVoicePlayback: PlayAsync(SpeechAudio, ct), StopAsync()。
- VoiceSessionCoordinator: Idle / Recording / Recognizing / ReadyToSend / WaitingForReply / Synthesizing / Playing / Cancelling；单会话、角色及会话 ID 绑定、代际标记防止迟到结果；取消传播，释放资源。
- 现有 IAiChatProvider.CompleteAsync 不变。语音不得另建记忆管线。

候选 PCM 16kHz 单声道 16bit、单次最多30秒（约960KB原始 PCM），具体设备格式转换和上限在原型验证后确定。ASR/TTS 采用独立超时及取消，不自动重试音频上传；播放与背景音乐协调，停止或切换角色取消在途操作。文字输入始终可用。

## Provider 候选

首选评估阿里云百炼/智能语音交互国内节点 ASR/TTS，以复用现有服务生态为目标，不假设现有 API Key 必然通用。备选评估腾讯云、讯飞开放平台国内节点；本地 Windows TTS 或离线识别可作为可选适配器，需验证中文质量、设备兼容和许可。当前未核实最新模型、接口、费用或大陆实际连通性，不锁定型号，不添加 SDK。

## 实施计划

M5-1 本地录音与设备生命周期（无上传）；M5-2 国内 ASR 适配及文本确认；M5-3 复用聊天及角色隔离；M5-4 国内 TTS、播放与打断；M5-5 回归、隐私及大陆无 VPN 实测。每轮 CI；真实设备、网络和费用验收单独记录。M4 P1 门槛及新增网络迁移项未关闭前，仅允许设计与不涉及实际业务的验证准备。

## M5-1A 实施记录（2026-11-30）

用户已批准 M4 候选冻结及环境验证延期，M5-1 获准实施。Core/Voice 新增 IAudioCapture、AudioClip、PcmCaptureBuffer，16kHz 单声道16bit PCM，30秒/960000字节上限，完整样本检查，独立所有权及释放时清零。缓冲达到上限仅返回 false，实际设备停止由后续 Windows 适配器负责。新增四项测试，CI 待确认。尚无实际麦克风访问、设备枚举、格式转换、录音状态 UI 或云传输；下一轮实现 Windows 采集适配器与设备生命周期，需真实硬件验收。清零仅覆盖自身数组，不保证 OS/驱动副本清除。

## M5-1B 实施记录

App 层新增 WindowsAudioCapture，采用 NAudio 2.2.1 WaveInEvent；仅显式 StartAsync 打开设备，枚举采用当前 WinMM 索引（非持久设备 ID），未指定时选索引0，不自动回退。直接请求16kHz/mono/16bit，暂不重采样。容量或30秒定时器请求停止；StopAsync/CancelAsync/DisposeAsync 完成资源释放，停止等待上限5秒（不保证底层驱动 Dispose 的耗时）。停止后的结果暂由实例持有，后续协调器负责自动状态通知及及时消费/清理。四项无硬件生命周期测试。真实设备、权限拒绝、拔插、格式支持、定时停止、回调竞态及依赖许可/漏洞审查仍待验证；无 UI 接入或云传输。CI 待确认。

## M5-1C 实施记录

M5-1B CI 编译失败：WinForms Timer 与 Threading.Timer 歧义，c7664a8c 修复，待 CI。Core 新增 RecordingSessionCoordinator，串行化操作、角色绑定、30秒截止自动交接、一次性取出、取消清零及失败恢复；状态通过轮询读取。五项模拟设备测试。尚未接入 Chat/角色切换/退出事件；设备提前停止的即时通知、会话 ID 绑定、在途取消响应及真实硬件竞态仍待后续验证。协调器取消等待当前串行操作完成，不保证立即中断驱动调用。无云服务。

## M5-1D 实施记录

Chat 增加显式开始/停止、取消按钮及250ms状态轮询、单调时钟时长显示。录音绑定角色与会话组合标识；录音期间禁止发送、切换/新建/删除/清空会话。完成仅显示时长并释放 PCM，不识别、不上传。MainWindow 现有角色切换、删除当前角色、隐藏、退出均调用 Chat.Close；Chat OnClosing/OnClosed 尝试同步等待后台清理，设备创建移出 WPF 同步上下文。此方案可能阻塞 UI，驱动 Dispose 耗时未受保证，需真实设备及退出竞态验证。当前未提供设备选择 UI，使用索引0；无真实 GUI 验收。XAML 与处理器分两次提交，中间提交可能编译失败，最终 CI 待确认。M5-1E 需补充应用级回归、取消竞态、设备提前停止及依赖审查。
