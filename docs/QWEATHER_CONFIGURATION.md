# 和风天气接入（M4-D5-N2）

采用专属 API Host（控制台设置中获取，形如 xxx.xy.qweatherapi.com）、HTTPS、X-QW-Api-Key 请求头。禁止旧公共域名和把密钥写入 URL、日志或 Git。API Key 自 2027-01-01 起存在日请求限制；JWT、费用、配额及地域需在启用前确认。

官方参考：
- https://dev.qweather.com/docs/configuration/authentication/
- https://dev.qweather.com/docs/configuration/api-config/
- https://dev.qweather.com/docs/api/weather/weather-hourly-forecast/
- https://dev.qweather.com/docs/api/geoapi/city-lookup/

N2 新增独立 QWeatherForecastClient，未接入 MainWindow。按小时预报使用 v1、12 小时、UTC，雨概率折算百分比，仅 rain 类型参与现有雨提醒。接入前必须核实实时天气完整响应结构、数据新鲜度、归因元数据传播、gzip 解压和禁止重定向的 HttpClient、配置存储及取消测试。不得沿用 Open-Meteo 来源标注或将和风天气代码当作 WMO 代码。

下一轮实现城市检索和配置，随后移除境外运行路径。当前依然未完成国内运行迁移。无真实账号、无大陆无 VPN 连通性测试；未确认免费额度或商业许可。每小时两次天气请求约48次/天（连续24小时运行，不含城市查询和设置变更）。
