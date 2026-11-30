# M5-2A/B 国内 ASR 初选与授权

2026-11-30：M5-1E 最终 CI d372ea09 成功，真实设备验收仍未完成。

初选 qwen3-asr-flash 非实时同步识别，华北2（北京）。官方文档确认支持 WAV Base64 Data URI、OpenAI 兼容协议，10MB/5分钟限制。优先业务空间专属域名 https://{WorkspaceId}.cn-beijing.maas.aliyuncs.com/compatible-mode/v1/chat/completions；不允许国际节点或重定向。30秒 PCM 加 WAV 头后约960044字节，Base64 约1.28MB，无需 OSS 或公网音频 URL。独立 ASR 配置，不能推定现有 Qwen Key 有权限。账号、实际费用、国内可达性、服务端数据条款及真实响应仍待验证。

参考官方文档：
- https://help.aliyun.com/zh/model-studio/non-realtime-speech-recognition-user-guide
- https://help.aliyun.com/zh/model-studio/qwen-asr-api-reference
- https://help.aliyun.com/zh/model-studio/qwen3-asr-flash

Core 新增 ISpeechRecognitionProvider、SpeechRecognitionService、SpeechUploadAuthorization。授权按音频对象和角色/会话标识一次性消费，不允许自动重试；30秒协作式取消超时，空录音和预取消不调用 Provider。授权对象仅是应用内部契约，不是安全凭证；必须由后续真实确认 UI 创建，Provider 不应绕过 Service。当前无实际网络 Provider、无确认 UI、无上传。音频所有权仍由调用者管理。后续需验证响应上限、迟到结果、撤销及请求过程中取消；已发送数据不能靠本地取消撤回。三项模拟测试，CI 待确认。

## M5-2C 实施记录

官方接口复核：https://help.aliyun.com/en/model-studio/qwen-asr-api-reference ，https://help.aliyun.com/zh/model-studio/recording-file-recognition-qwen 。WAV 内存封装；北京业务空间固定域名、Bearer 认证、input_audio.data Base64 Data URI、stream=false。独立环境变量 QWEN_ASR_WORKSPACE_ID / QWEN_ASR_API_KEY；缺失返回 null，非法 workspace 拒绝。默认 transport 禁止重定向、无应用层重试；30秒协作取消覆盖响应体；响应64KiB、文本2000字符限制。清除直接拥有的 WAV/JSON 字节数组，不保证字符串及 HTTP 内部缓冲清零。测试使用模拟 handler，不验证真实重定向行为或服务响应；尚未接入 Chat，不实际上传。官方价格页 https://help.aliyun.com/zh/model-studio/model-pricing 当前北京0.00022元/秒，30秒0.0066元，实际账单与账号额度待确认。真实账号权限、数据条款、国内网络及硬件验收仍待验证。

## M5-2D Chat 集成（候选）

Chat 完成录音后保留 AudioClip 于内存，默认不上传；增加“确认上传并识别”及“丢弃录音”控件。只有显式点击确认才创建单次 SpeechUploadAuthorization 并调用北京 Provider。识别成功只回填 MessageInput，若用户识别期间修改输入则不覆盖，结果显示于状态区域；绝不自动发送。ASR 请求在窗口关闭时取消；待识别录音在关闭时清零；待识别期间锁定会话切换及文字发送。无ASR配置时保留录音供重试或丢弃。此实现尚未通过最终 CI，也未做真实账号/网络验证；当前没有隐式后台上传。

## M5-2E 回归补充

363cdc43 的 Chat 集成 CI 已成功（run 46334218658）。补充授权并发单次消费、请求中途取消传播、Provider 未配置拒绝三项服务层测试；新增 Chat 取消识别按钮，调用 CancellationTokenSource.Cancel。窗口关闭也取消请求。取消只停止客户端等待/传输，不能撤回服务端已接收的音频；失败或取消时本地录音保留供重试或丢弃。CI 与本机真实账号/设备验收待确认。
