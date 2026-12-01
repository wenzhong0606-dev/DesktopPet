# M5-4 TTS 候选实现与验收

更新：2026-12-01。M5-4A 至 M5-4E 基线CI已通过；M5-5C修复及M5-5D新测试的最新CI待最终确认。

## 当前候选配置
- 地域：华北2（北京），专属业务空间域名 `{WorkspaceId}.cn-beijing.maas.aliyuncs.com`
- 模型：`cosyvoice-v3-flash`
- 系统音色：`longanyang`（按官方 CosyVoice HTTP API 示例修正；不是 Qwen Audio TTS 的音色）
- 格式：16kHz / mono / 16-bit PCM
- 传输：HTTP SSE，`X-DashScope-SSE: enable`，按序解码 `output.audio.data` Base64 分片，收到 `finish_reason=stop` 后停止读取
- 安全：只向北京模型域名发送带 Bearer Key 的合成请求；不再请求临时OSS URL，不将API Key转发给音频下载端点
- 限制：500字符、30秒请求超时、PCM不超过30秒/960000字节、SSE单事件不超过64KiB、拒绝空/奇数字节/未完成音频
- 默认关闭：`BICHON_TTS_ENABLE_EXPERIMENTAL=1` 才启用，且每次朗读需用户确认
- 独立配置：`QWEN_TTS_WORKSPACE_ID`、`QWEN_TTS_API_KEY`

官方接口：https://help.aliyun.com/zh/model-studio/cosyvoice-tts-http-api 。官方文档列明 SSE 音频块为 Base64，最终事件 `finish_reason=stop`，CosyVoice 示例音色为 `longanyang`。代码实现与协议测试不能替代真实账号和真实网络验收。

## 自动化覆盖
- 模拟北京端点、Bearer授权头、模型/音色/采样参数
- 多个SSE音频分片顺序拼接
- 最终完成事件、缺失完成事件、超大SSE事件
- 错误/空/奇数长度音频的边界检查由后续回归继续补足

## 待验收/阻断正式开放
- 真实北京账号、API Key权限、计费和实际配额
- 中国大陆普通网络（无VPN）可达性与企业/家庭网络兼容性
- 真实返回 Content-Type、SSE事件结构、PCM字节格式与音色质量
- 服务端请求与音频数据处理、日志、留存、删除条款
- 真实麦克风、扬声器、停止延迟、设备切换、连续播放及窗口关闭
- M4延期项和M5完整GUI/长时间运行验收

未完成以上验收前，实验开关保持默认关闭，不宣称正式发布或候选冻结。
