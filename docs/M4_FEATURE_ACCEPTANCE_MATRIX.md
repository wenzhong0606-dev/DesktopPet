# M4 功能验收矩阵

状态：M4-D5-2；2026-11-29。M4-D1–D4 CI 已通过，D5-1 两次 CI 已通过。以下测试类为仓库现有覆盖索引，不是逐项实测报告；本机验收仍延后。

| ID | 功能及验收条件 | 自动化覆盖索引（类名省略 Tests） | 本机验收 / 限制 |
|---|---|---|---|
| A01 | 显式文字聊天、事实优先、无动作旁白 | ChatContextBuilder, ChatReplySanitizer, QwenChatCompletionProvider | 真实 Qwen、缺密钥、超时；待验收 |
| A02 | 角色隔离、历史分页30条、最近12条上下文、删除会话 | ChatHistoryStore, ChatTransactionRecovery, CompanionLifecycleIntegration | UI 分页、切换及删除；待验收 |
| A03 | 本机时间日期星期离线回答 | LocalTimeQueryHandler, LocalTimeBoundary | 校时、时区切换、复杂问句；待验收 |
| A04 | 活动感知仅使用空闲时长 | ActivityRhythmEngine | 真实 Windows 输入、休眠唤醒；待验收 |
| A05 | 手动城市优先；自动定位授权、风险校验、失败不采用旧 IP 城市 | IpLocationService, LocationTrustPolicy | VPN/代理、真实网络、MainWindow 无旧缓存回退专项测试缺口 |
| A06 | 天气冷热雨规则、异常数据拒绝 | OpenMeteoWeatherService, WeatherReminderPolicy | 真实 API、城市变更、取消；待验收 |
| B01 | 独立角色自动记忆及检索授权，默认关闭，不回放旧聊天 | CompanionMemoryStore, LegacyCompanionUpgrade, MemoryContextLifecycle | UI 开关、重启；待验收 |
| B02 | 偏好、修正、经历、交流反馈及短期状态 | LocalMemoryExtractor, TemporalPreference, PreferenceFollowUp, ExperienceMemoryExtractor, ShortTermIntegration, AdvancedMemoryQuality | 自然语料范围有限；非通用理解 |
| B03 | 记忆查看、编辑、归档、过期、删除、清空及角色隔离 | MemoryContextLifecycle, CompanionArchiveRecovery, CompanionMemoryStore | UI 管理及删除确认；待验收 |
| B04 | 无固定总条数上限、分页、相关性检索及字节预算 | MemoryScaleAndConcurrency, MemoryHardening, MemoryContextBudget | 大库实际延迟待测；非精确 token 预算 |
| B05 | 可选云证据及查询扩展、独立授权、共享请求额度 | CloudMemoryEvidence, MemoryPrivacyAndCorpus, MemoryScaleAndConcurrency | 真实 Qwen 质量待测；敏感识别非全面 |
| B06 | 独立成长授权、重复反馈、暂停、回滚、重置，核心人格不变 | PersonalityGrowthStore, GrowthContextLifecycle, CompanionLifecycleIntegration | UI 及自然互动；待验收 |
| B07 | 记忆写入事务恢复及角色归档恢复 | MemoryRecovery, CompanionArchiveRecovery, LegacyCompanionUpgrade | 实际故障恢复待测；SQLite 未加密 |
| C01 | 统一关怀门控、共享额度、聊天/忙碌/免打扰抑制 | ProactiveCarePolicy, CareDeliveryIntegration | 通知展示、重启及实际活动；待验收 |
| C02 | 本地暂停恢复命令、偏好联动、简短提醒及天气归属 | CareControlCommand, CarePreferenceIntegration, CareFeedback, CareMessageRegression, SettingsService | 真实 UI 和角色切换；待验收 |
| D01 | 配置独立临时写入、失败清理、默认关闭联网授权 | SettingsService | 磁盘满、权限、多写入者竞争未专项验证 |
| D02 | 单调活动及天气调度、资源释放、关闭取消 | LocalTimeBoundary, ActivityRhythmEngine（仅核心规则） | WPF 接入、音频/动画、取消竞态、长期资源曲线缺专项测试 |
| D03 | 角色身份、记忆、成长、历史的跨重启连续性 | CompanionLifecycleIntegration, CompanionArchiveRecovery, GrowthContextLifecycle, LegacyCompanionUpgrade | 实际角色快速切换及重启；待验收 |

## 隐私验收硬边界

- 自动记忆、检索、成长及云辅助分别遵循现有授权依赖；不得把默认关闭功能自动开启。
- 自动 IP 定位及天气默认关闭；手动城市不要求 IP 定位。IP 风险检测不是绝对准确的地理定位。
- 活动感知不记录键入内容、应用名或窗口标题；本地暂停命令本次不发送云端，但历史消息可能进入后续显式聊天上下文。
- 本地 SQLite 未加密；删除聊天不等同于删除独立记忆，清空记忆不等同于删除历史。
- 云辅助为有限词汇和证据规则，不保证识别全部敏感内容。不得宣称通用语义记忆。

## 本机验收记录模板

每个 ID 记录：构建 commit、Windows 版本、测试步骤、预期、实际、通过/失败/未测、证据、缺陷编号。性能测试另记录硬件、时长、工作集、私有字节、CPU、句柄及趋势。未测不得填通过。

## 冻结门槛

当前允许整理文档和 M5 接口设计；M4 功能冻结不等于用户验收。最终 CI 需确认，无已知阻断缺陷方可形成候选基线；本机验收延后及专项缺口须显式保留并由用户确认后续安排。参见 M4D_STABILITY_ACCEPTANCE.md。
