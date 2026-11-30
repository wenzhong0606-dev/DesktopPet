# M5-4 TTS 候选实现与验收

2026-11-30。M5-4A CI 通过；B-E 新提交待 CI 确认。

国内服务候选：北京 CosyVoice-v3-flash，系统音色 longanhuan_v3，16kHz PCM。
官方参考：https://help.aliyun.com/zh/model-studio/cosyvoice-tts-http-api
及 https://help.aliyun.com/zh/model-studio/qwen-audio-tts-csharp-sdk

默认禁用。实验环境变量 BICHON_TTS_ENABLE_EXPERIMENTAL=1、QWEN_TTS_WORKSPACE_ID、QWEN_TTS_API_KEY 独立配置，逐次确认最近一条非欢迎助手回复。最多500字符、30秒请求、30秒音频上限，过长失败而非自动截断或重试。只发送回复及合成参数，不发送独立角色、历史、记忆字段；回复本身可能包含敏感内容。非流式接口由服务端生成临时 OSS 音频 URL（官方示例有效期24小时），并非云端无存储。只允许 HTTPS 北京指定 OSS 主机，禁止重定向，不传 API Key 到 OSS。官方示例返回 HTTP URL，候选实现拒绝，实际是否返回 HTTPS 或支持安全转换需验证；未验证前不开放正式功能。

## 待验收
- 真实北京账号、计费、数据留存及无 VPN 可达性；OSS URL、PCM 格式及音色真实性。
- 发声质量、设备异常、关闭/切换角色时停止时延、连续播放、背景音乐协调。
- 朗读期间当前实现锁定发送/会话与录音；停止后恢复。停止按钮常驻，实际 GUI 体验待测。
- 服务异常、超时、超长、奇数 PCM、空音频、HTTP 重定向、取消、关闭竞态及内存残留。
- ASR 实验开关 BICHON_ASR_ENABLE_EXPERIMENTAL=1；默认禁用。M5-3 应用级回归待补。
- 所有 M4 延期项和 M5 本地音频验收仍保留，不视为通过。

未执行真实网络、设备或 GUI 验收，不宣称正式发布或候选冻结。 
