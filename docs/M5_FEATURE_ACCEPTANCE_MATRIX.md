# M5 语音功能联合验收矩阵

更新：2026-12-01。M5-5D/E自动化基线 `653c2333` 的CI成功，Run `46550057017`，393 passed / 0 failed / 0 skipped。
自动化测试通过不代表真实设备、云端接口或 GUI 验收通过。

| ID | 验收项 | 当前证据 | 真实验收 |
|---|---|---|---|
| V01 | 默认无麦克风访问 | 显式录音入口 | 待测 |
| V02 | 30秒/960000字节限制 | Core 缓冲及协调器测试 | 待测 |
| V03 | 取消、切换角色、关闭清理 | 模拟生命周期测试 | 待测 |
| V04 | ASR 默认关闭及逐次授权 | 服务授权测试、UI 代码 | 待测 |
| V05 | ASR 北京节点、无境外回退 | HTTP 模拟测试 | 待测 |
| V06 | 识别只回填、不自动发送 | UI 代码 | 待测 |
| V07 | 迟到结果不跨会话 | 取消及所有者检查 | 待测 |
| V08 | TTS 默认关闭、逐次确认 | 授权测试、UI 代码 | 待测 |
| V09 | TTS 仅回复文本及参数 | HTTP 模拟测试 | 待测 |
| V10 | 音频 HTTPS 北京白名单、无密钥转发 | HTTP 模拟测试 | 待测 |
| V11 | 播放、停止、设备故障 | Windows 适配器代码 | 待测 |
| V12 | 录音与朗读互斥 | UI 锁定代码 | 待测 |
| V13 | 背景音乐协调 | VoiceMusicPlaybackPolicy状态测试、AudioService暂停/恢复代码与CI；真实MediaPlayer GUI待测 | 待测 |
| V14 | 无本地音频文件、日志泄漏 | 代码审查，非完整取证 | 待测 |
| V15 | 大陆无 VPN 网络、账号、计费、数据条款 | 未验证 | 阻断正式云功能 |
| V16 | Chat/记忆/成长/关怀回归 | 新增ASR转写→本地Chat持久化→所属角色记忆/成长测试；TTS授权跨角色/会话拒绝；Chat可见或语音仍播放时关怀抑制 | CI 393/393 通过 |
| V17 | 真实设备长时间循环、退出时延 | 未验证 | 待测 |
| V18 | M4 延期环境验证 | 见 M4_FREEZE_REVIEW | 待测 |

## 候选冻结门槛
全量 CI 通过；无已知未修复 P0；明确记录 P1、用户批准延期范围；真实云端服务未通过准入时默认禁用。实验开关不是正式准入证明。TTS已改为北京HTTP SSE Base64 PCM，不再使用临时OSS下载URL；真实服务响应、PCM格式、计费与数据条款仍待验证。背景音乐协调已实现但真实MediaPlayer GUI待测。不得将本矩阵提交视为冻结批准。\n\nM5-5B：MainWindow 将 AudioService.SetVoicePlaybackActive 注入 Chat；朗读开始暂停背景音乐，停止/完成/失败 finally 恢复。用户在朗读期间关闭音乐则不恢复；期间开启音乐则朗读结束后恢复。恢复仍需真实 MediaPlayer GUI 验收。\n\nM5-5C风险发现：当前 CosyVoice 非流式适配器假设 HTTPS 固定 OSS 主机，但官方示例存在 HTTP `dashscope-result-bj.oss-cn-beijing.aliyuncs.com` 地址，故该实现很可能拒绝真实官方响应。不能放宽为 HTTP；下一步应切换到官方 SSE 流式 `audio.data` Base64 方案，避免临时 OSS URL。现有测试仅验证模拟HTTPS路径，不能证明真实服务可用。


## M5-5D 自动化集成补充（2026-12-01）
- VoiceChatIntegrationTests：模拟ASR识别结果进入指定角色/会话的本地聊天记录；只允许该角色的自动记忆观察该消息；ASR/TTS授权均绑定角色ID+会话ID，拒绝跨角色或跨会话使用。
- CareDeliveryIntegrationTests：Chat窗口可见（语音交互发生在Chat窗口内）时，主动关怀不投递且不消耗提醒预算；Chat关闭后策略可重新评估。
- 现有 PersonalityGrowthStoreTests 覆盖成长设置默认关闭、只处理本角色已持久化用户消息及跨角色隔离；CareDeliveryIntegrationTests 覆盖关怀频率、勿扰及忙碌状态。
- 这些是Core/服务层模拟集成测试，不是WPF GUI自动化，不代表真实音频设备或真实云服务通过。AudioService已将状态转入VoiceMusicPlaybackPolicy纯状态机，覆盖用户在朗读期间启用/关闭音乐的偏好变化；MainWindow在语音仍播放时将CareContext.Busy置为true，即使Chat窗口隐藏也不投递主动关怀。

## M5-5E 冻结结论
当前仅具备候选代码与自动化验收条件，不满足正式候选冻结：必须等待本轮CI全部成功，并完成真实设备、真实北京端点、数据处理条款和大陆网络验证。若用户环境/账号不可用，应明确标为延期，不得用模拟测试替代。


## M5-5E 代码候选状态
代码候选基线：`653c2333`；自动化CI Run `46550057017` 成功（393项通过）。此状态仅代表自动化测试和代码审查达到候选标准；真实Windows音频设备、阿里云北京Workspace、无VPN网络及数据条款仍未验收，正式发布仍阻断。
