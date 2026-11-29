# 本机环境感知与主动关怀

状态：M4-D3 综合回归实施完成，最终 CI 待确认；Windows 本机交互验收仍待完成。

## 产品原则

桌宠不要求用户填写固定起床/睡觉时间，也不通过持续追踪精确位置来推断生活。优先使用本机可得、低敏感度的信息；外部位置和天气服务必须显式启用。规则引擎判断事实和触发时机，宠物人格只影响措辞。

## 能力组成

### 本机时间

- \`SystemClockService\` 读取 Windows 本地日期时间、星期、时区 ID 和 UTC 偏移。
- \`LocalTimeQueryHandler\` 对明确的“现在几点/当前时间/今天几号/今天星期几”等问题直接本地回答，不调用 Qwen。
- 其他 Qwen 对话的 system context 也会附带当前本机时间；时间信息在请求时生成，不缓存为静态文本。

### 活动节奏

- \`WindowsActivityMonitor\` 通过 \`GetLastInputInfo\` 读取最近一次键盘或鼠标输入距今的空闲时长。
- 不读取键盘内容、鼠标坐标、窗口标题、前台应用、网页或文件，不安装输入钩子。
- 空闲达到 5 分钟即结束连续活跃段；连续活跃达到 60 分钟产生一次温和休息建议；下一次提醒至少间隔 90 分钟。
- 用户可以在设置中关闭本地活动感知。
- 当前版本不设定或推断睡觉时间，也不保存跨日活动画像。它是基于当前连续使用时段的第一版规则，不会把深夜使用电脑等同于不健康作息。

### 位置与 VPN/代理识别

位置只用于天气，不用于识别用户身份。

优先级：
1. 用户手动设置的城市（最高优先级）。
2. 用户明确启用后，使用 IPLogs 对当前网络出口进行城市估算和匿名网络检测。
3. 检测到 VPN/代理/中继/不可信网络时，不采用该出口城市；不再使用历史 IP 城市缓存生成天气提醒，可由用户手动设置关注城市。IP 城市经地理编码后还会与 Windows 时区比较，偏差达到 90 分钟时不采用该出口城市。

本地安全检查：
- Windows 系统代理若会影响 IPLogs 请求，则跳过自动 IP 定位。
- 检查已启用的 Tunnel 网络接口或名称包含常见 VPN/隧道标记的网络接口；发现疑似隧道时跳过自动 IP 定位。
- 本地检查是保守启发式，可能误判企业网络或特殊适配器。

IPLogs 远端检查：
- 仅在用户开启天气提醒且勾选自动 IP 城市定位后调用 \`POST https://iplogs.com/v1/check\`，发送空 JSON 对象并省略 \`ip\` 字段，以检查当前请求来源出口。
- 仅当 verdict 为 \`clean\`、score 小于 0.30、\`is_vpn\` 明确为 false，且响应中任何 proxy/Tor/relay/hosting/satellite 标记均未为 true 时接受其城市/国家；随后由 Open-Meteo Geocoding 将该城市解析为天气坐标。IPLogs 不提供可依赖的城市经纬度字段。
- 任何可疑、缺失或不完整结果均 fail closed：不采用出口位置。
- 不尝试通过 VPN 隧道反查原始公网 IP。无法可靠地从 VPN 出口推断真实位置。

数据处理：
- 设置中默认关闭自动 IP 定位。启用前明确告知当前公网 IP 会发送给 IPLogs。
- IPLogs 的公开 FAQ 声明访问日志保留 30 天；其 API 条款说明地理位置字段来源于 DB-IP，采用 CC BY 4.0。参考：[IPLogs API 文档](https://iplogs.com/docs)、[IPLogs FAQ](https://iplogs.com/faq)、[IPLogs 条款](https://iplogs.com/terms)。
- 本机只保存城市、国家、城市级经纬度、时区/来源和更新时间；不保存原始公网 IP。
- IP 城市是近似位置，不是 GPS 或家庭地址。当前版本没有接入 Windows 精确位置 API。

### 天气与主动关怀

- 手动城市和经 IPLogs 验证可信的城市/国家都通过 Open-Meteo Geocoding API 解析为城市级坐标。
- 天气预报由 Open-Meteo Forecast API 提供逐小时温度、体感温度和降水概率。
- 只有用户开启天气关怀后才会发起城市解析/天气请求；城市坐标和网络请求会被 Open-Meteo 接收。用户关闭天气关怀或更改关注城市时，会取消在途 HTTP 请求；被取消的定位结果不会写入本机缓存。
- 规则阈值：
  - 添衣：当前体感温度不高于 8°C；或未来 6 小时最低温不高于 8°C；或未来 6 小时降温至少 6°C 且最低温不高于 14°C。
  - 带伞：未来 3 小时内任一小时降水概率达到 70%。
  - 防暑：当前体感温度达到 32°C，或未来 6 小时体感温度达到 35°C。
- 每类天气提醒分别持久化 6 小时冷却时间；天气每小时刷新。数据过期、字段缺失或服务不可用时不生成提醒。
- Open-Meteo 的免费 API 仅供非商业用途，天气数据采用 CC BY 4.0 并要求署名。当前集成面向个人/非商业使用；商业发行前必须改用获得商业许可的服务。天气提醒附带 Open-Meteo、DB-IP/GeoNames 和 CC BY 4.0 来源链接。参考：[Open-Meteo Geocoding](https://open-meteo.com/en/docs/geocoding-api)、[Open-Meteo Forecast](https://open-meteo.com/en/docs)、[Open-Meteo 条款](https://open-meteo.com/en/terms)。

## 设置默认值

| 设置 | 默认值 | 说明 |
|---|---|---|
| 本地活动节奏感知 | 开启 | 仅本机空闲时长 |
| IP 自动估算城市 | 关闭 | 需要明确授权 |
| 天气关怀提醒 | 关闭 | 需要关注城市 |
| 手动关注城市 | 空 | 如填写则优先于 IP 城市 |

天气提醒开启但未设置城市、也未授权 IP 定位时，应用会提示补充城市，不会自行定位。

## 验收清单

- 当前时间、日期和星期可在未配置 Qwen API Key 时正常回答。
- “你觉得我几点睡觉比较好”等建议问题不会被误判为时间查询。
- 连续活跃 60 分钟触发休息建议；空闲 5 分钟后重新计时；90 分钟冷却有效。
- IP 自动定位默认关闭；开启后只有可信出口才被采用。
- VPN/代理/中继/数据中心/卫星出口不作为用户城市；每次天气刷新重新验证自动位置；风险或解析失败时不使用历史 IP 城市缓存。
- 手动城市覆盖 IP 定位；城市输入无结果时不产生天气提醒。
- 天气数据使用目标城市时区解释；过期/缺失数据不触发提醒。
- 同类天气提醒冷却跨应用重启仍有效。
- 关闭天气关怀或更改关注城市时，在途定位/天气请求被取消，且不再写入已取消请求的定位结果。
- IPLogs 和 Open-Meteo HTTP 适配器使用模拟响应进行自动化测试，不在 CI 中访问真实外部服务。
- 关闭天气关怀后不再请求 IPLogs、地理编码或天气服务。



## M4-C initial integrated increment (C1–C5)

Activity and validated weather candidates share ProactiveCarePolicy and CareContext in MainWindow. Visible chat, known idle, explicit temporary quiet and busy feedback suppress delivery. Breaks require known active state. Weather can use unknown activity when activity consent is disabled. Existing weather source validation and six-hour per-type cooldown remain.
Default shared process-local cooldown is 90 minutes and rolling 24-hour budget four; reduced-frequency feedback uses three hours and two. Reduced break feedback currently suppresses break notifications. Concise feedback applies to break wording. Feedback requires both automatic memory and retrieval consent for the active companion. No extra Qwen request or inferred sleep schedule.
Policy unit tests added; Windows CI pending. Remaining hardening: persist shared budget across restart, separate candidate observation from delivery acknowledgement, independent immediate quiet controls, role-switch and UI integration tests, weather concise feedback, positive frequency feedback and local acceptance. This is an initial integrated implementation, not final C5 acceptance.


## M4-C hardening and acceptance boundary

- Initial C1–C5 CI and subsequent delivery acknowledgement/persisted budget CI succeeded.
- Local exact pause/resume commands work without Qwen or memory consent; pause is device-wide, persisted, and expires after two hours. Commands remain in local chat history. Resume does not override other suppression rules.
- Shared rolling budget survives restart. Reduced frequency uses 180 minutes/two deliveries, default 90 minutes/four, increased frequency 60 minutes/four. Existing candidate-specific cooldowns still apply.
- Two intermediate frequency commits failed CI; subsequent test and command commits succeeded.
- Dedicated allowlisted care preference retrieval avoids chat context ranking/budget, requires both memory consents, filters expiry/archive and scopes to companion. Concise feedback applies to both reminder builders with attribution retained.
- Added database integration regression for role isolation and consent revocation. Final hardening CI pending.
- Remaining M4-D local checks: real Windows restart, role switching, notification display, settings persistence, offline commands, Qwen and weather integration. Reduced break frequency currently uses shared last delivery rather than separate break history. No claim of full UI acceptance.


## M4-D3 综合回归

- D3-1：跨日、时区偏移及系统时间回拨测试；活动周期回拨时重置。向前跳变及单调时钟改造仍待评估。
- D3-2：明确存在但格式异常的网络风险字段拒绝定位；可选字段缺失仍兼容。
- D3-3：拒绝异常预报时间，避免数组错位；过滤超出 -100 至 70 摄氏度的温度及超出 0 至 100 的降雨概率；缓存有效期及预报窗口边界测试。
- D3-4：天气 HTTP 429 与异常时间测试；活动、天气、共享额度、免打扰、忙碌及重启恢复集成测试。
- D3-5：审计 MainWindow 调用链，取消自动 IP 位置的 12 小时直接复用及 7 天失败回退。每次天气刷新重新验证网络出口并解析城市；失败时停止该轮天气提醒。手动城市缓存策略不变。历史城市仍可能保存在设置中，但不作为自动定位失败的天气依据。
- 前四轮九次 CI 全部通过；D3-5 最终 CI 待确认。新增网络请求频率与服务限流需在本机验收；无法保证识别所有 VPN。真实断网、网络切换、取消请求及 WPF 展示仍需本机验证。

## 2026-11-29 国内网络迁移及 M4 候选审查

本节覆盖此前关于当前运行服务的描述：默认天气及城市搜索改为和风天气（专属 Host、环境变量凭据），未配置时停用，不回退 Open-Meteo。IPLogs 不再实例化，自动 IP 定位暂停，保留手动城市及本地关怀。旧适配器仅保留源码及测试。国内无 VPN 实测、真实账号及授权仍待验收。M5 语音仅完成设计，国内节点优先且不得隐式境外回退。M4-D5 候选审查不等于冻结批准；P1 逐项检查或明确延期仍是实施门槛。参见 M4_TECHNICAL_DEBT_AND_FREEZE.md、QWEATHER_CONFIGURATION.md。
