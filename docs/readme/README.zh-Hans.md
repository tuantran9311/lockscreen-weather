# Lockscreen Weather

[English](../../README.md) · [Français](README.fr.md) · [Deutsch](README.de.md) · [Русский](README.ru.md) · [日本語](README.ja.md) · [한국어](README.ko.md) · **简体中文** · [繁體中文](README.zh-Hant.md) · [Tiếng Việt](README.vi.md)

> 本文为机器翻译，尚未经母语人士审阅。如有出入，以[英文版](../../README.md)为准。

Windows 11 锁屏天气小组件。最多 4 个地点，无需账号。

![Windows 11 锁屏上的四张天气卡片](../images/lock-screen.png)

![应用窗口：当前天气、未来 24 小时和未来几天](../images/weather.png)

*图中地点仅为示例。锁屏背景已替换为纯净背景。界面为英文。*

- 每个小组件显示一个地点，最多 4 个地点。
- 卡片显示气温、天气状况以及您选择的项目：最高/最低气温、降雨概率、体感温度、湿度、风、气压、紫外线、日出/日落。
- 应用窗口可查看当前天气、未来 24 小时和最多 10 天的预报。
- 9 种语言：英语、法语、德语、俄语、日语、韩语、简体中文、繁体中文和越南语。
- 无广告、无跟踪，也没有自己的服务器。详见 [PRIVACY.md](../../PRIVACY.md)（英文）。

> 这是早期版本 (0.9)，只在一台运行 Windows 11 26H2（内部版本 26300）的电脑上测试过。欢迎反馈在其他版本上的使用情况。

## 安装

您需要支持锁屏小组件的 Windows 11 (x64)，以及两个免费的 Microsoft 组件。安装程序会检查，并提供所缺组件的链接。

- [.NET 10 Runtime (x64)](https://aka.ms/dotnet/10.0/dotnet-runtime-win-x64.exe)
- [Windows App Runtime 2.7 (x64)](https://aka.ms/windowsappsdk/2.7/latest/windowsappruntimeinstall-x64.exe)

1. 从 [Releases](../../../../releases) 下载 `LockscreenWeather-Setup-…-x64.exe`。
2. 可选：检查文件。在 PowerShell 中运行 `Get-FileHash .\LockscreenWeather-Setup-*.exe`，并与发布页面上的 SHA-256 比较。
3. 运行安装程序。`.exe` 文件没有签名，因此 Windows SmartScreen 可能会发出警告。如果 SHA-256 一致，请选择 **更多信息 → 仍要运行**。
4. 决定是否信任证书（见下文），然后完成安装。

### 关于证书

只有信任用于签名的证书时，Windows 才会安装应用包。本项目使用自己的证书，而不是从证书颁发机构购买的证书，因此安装程序会先询问您：

- 如果同意，证书会为这台电脑上的所有账户添加到 **受信任人** (Trusted People)。之后，Windows 会接受用该证书签名的任何应用。证书绝不会添加到受信任的根证书颁发机构。
- 如果不同意，安装会停止，不会安装任何内容。
- 卸载应用时，证书也会被删除。

Thumbprint: `5608A0E248FAD7716CFA237E48EDBDDE8E2C0E80`

## 设置

1. 从“开始”菜单打开 **Lockscreen Weather**，选择 **编辑小组件**，添加地点并保存。
2. 打开 Windows 的 **设置 → 个性化 → 锁屏界面 → 小组件**，然后添加小组件。
3. 添加 **Lockscreen Weather** 的 **Weather** 小组件，每个地点添加一次。Microsoft 也有同名的小组件；本应用的图标是蓝色方块上的黄色太阳。
4. 按 **Win+L** 查看效果。

第一个添加的小组件显示地点 1，第二个显示地点 2，依此类推。锁屏上所有应用合计最多可放 4 个小组件。

| ![编辑小组件：地点](../images/edit-places.png) | ![编辑小组件：卡片外观](../images/edit-appearance.png) |
|---|---|

### 应用设置

在**设置**页面可以更改语言、主题、刷新间隔和单位。

| ![设置页面](../images/settings.png) | ![9 种语言的列表](../images/languages.png) | ![日语的设置页面](../images/settings-ja.png) |
|---|---|---|

## 更新和卸载

**更新：** 运行较新的安装程序。您的地点和已固定的小组件都会保留。

**卸载：** 在 **设置 → 应用 → 安装的应用** 中删除 **Lockscreen Weather (setup)**。这会删除应用、应用数据和证书。.NET 和 Windows App Runtime 会保留，因为其他应用可能需要它们。

如果卸载后重新安装，需要重新固定小组件。

## 可能遇到的问题

| 现象 | 处理方法 |
|---|---|
| Windows 设置中的小组件没有名称或图标 | 关闭“设置”，再重新打开该页面。如果仍然如此，请删除该小组件并重新添加。 |
| 卡片提示尚未设置地点 | 小组件多于地点。请在应用中添加地点，或删除一个小组件。 |
| “已过期”“离线”或“数据错误” | 卡片会保留最后收到的数据并显示其时间。下次刷新成功后会自动恢复。 |
| 锁屏上的中文汉字显示为日文字形 | 见下文。 |

**已知限制**

- 在 Windows 中，小组件在任何语言下都叫“Weather”。
- 测试电脑的 Windows 语言中包含日语，中文卡片在该电脑上显示为日文字形。文字可以阅读，但部分笔画不同。设置为中文的电脑可能会正确显示，但我们未能验证。
- 译文未经母语人士审阅，欢迎指正。
- 需要您自己的 API 密钥的数据源已在代码中，但处于关闭状态，因为尚未用真实账号测试。

## 天气数据

- [Open-Meteo](https://open-meteo.com/) 是主要数据源 (CC BY 4.0)。地点搜索也使用 Open-Meteo，其数据来自 [GeoNames](https://www.geonames.org/)。
- [MET Norway](https://api.met.no/) 是 Open-Meteo 不可用时的备用数据源 (CC BY 4.0)。

**Open-Meteo 的免费 API 仅限非商业用途。** MIT 许可证适用于本项目的代码，不适用于天气数据。

预报可能有误。请勿依赖本应用做出与安全有关的决定。

## 帮助与贡献

请在 [Issues](../../../../issues) 中报告错误或提出建议。构建应用或修正译文请参阅 [CONTRIBUTING.md](../../CONTRIBUTING.md)，安全问题请参阅 [SECURITY.md](../../SECURITY.md)。这些文档为英文。

## 许可证

[MIT](../../LICENSE)。天气图标为 Microsoft 的 Fluent Emoji，同样采用 MIT 许可证。详情：[THIRD-PARTY-NOTICES.md](../../THIRD-PARTY-NOTICES.md)。

本项目与 Microsoft、Open-Meteo 和 MET Norway 均无关联。
