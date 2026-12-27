# Lockscreen Weather

[English](../../README.md) · [Français](README.fr.md) · [Deutsch](README.de.md) · [Русский](README.ru.md) · [日本語](README.ja.md) · [한국어](README.ko.md) · [简体中文](README.zh-Hans.md) · **繁體中文** · [Tiếng Việt](README.vi.md)

> 本文為機器翻譯，尚未經母語人士審閱。如有出入，以[英文版](../../README.md)為準。

Windows 11 鎖定畫面天氣小工具。最多 4 個地點，無需帳號。

![Windows 11 鎖定畫面上的四張天氣卡片](../images/lock-screen.png)

![應用程式視窗：目前天氣、未來 24 小時和未來幾天](../images/weather.png)

*圖中地點僅為範例。鎖定畫面背景已替換為簡單背景。介面為英文。*

- 每個小工具顯示一個地點，最多 4 個地點。
- 卡片顯示氣溫、天氣狀況，以及您選擇的項目：最高/最低氣溫、降雨機率、體感溫度、濕度、風、氣壓、紫外線、日出/日落。
- 應用程式視窗可查看目前天氣、未來 24 小時和最多 10 天的預報。
- 9 種語言：英文、法文、德文、俄文、日文、韓文、簡體中文、繁體中文和越南文。
- 沒有廣告、沒有追蹤，也沒有自己的伺服器。詳見 [PRIVACY.md](../../PRIVACY.md)（英文）。

> 這是早期版本 (0.9)，只在一台執行 Windows 11 26H2（組建 26300）的電腦上測試過。歡迎回報在其他版本上的使用情況。

## 安裝

您需要支援鎖定畫面小工具的 Windows 11 (x64)，以及兩個免費的 Microsoft 元件。安裝程式會檢查，並提供所缺元件的連結。

- [.NET 10 Runtime (x64)](https://aka.ms/dotnet/10.0/dotnet-runtime-win-x64.exe)
- [Windows App Runtime 2.7 (x64)](https://aka.ms/windowsappsdk/2.7/latest/windowsappruntimeinstall-x64.exe)

1. 從 [Releases](../../../../releases) 下載 `LockscreenWeather-Setup-…-x64.exe`。
2. 選用：檢查檔案。在 PowerShell 中執行 `Get-FileHash .\LockscreenWeather-Setup-*.exe`，並與發行頁面上的 SHA-256 比對。
3. 執行安裝程式。`.exe` 檔案沒有簽章，因此 Windows SmartScreen 可能會發出警告。如果 SHA-256 相符，請選擇 **其他資訊 → 仍要執行**。
4. 決定是否信任憑證（見下文），然後完成安裝。

### 關於憑證

只有信任用於簽章的憑證時，Windows 才會安裝應用程式套件。本專案使用自己的憑證，而不是向憑證授權單位購買的憑證，因此安裝程式會先詢問您：

- 如果同意，憑證會為這台電腦上的所有帳戶加入 **受信任的人** (Trusted People)。之後，Windows 會接受以該憑證簽署的任何應用程式。憑證絕不會加入受信任的根憑證授權單位。
- 如果不同意，安裝會停止，不會安裝任何內容。
- 解除安裝應用程式時，憑證也會一併移除。

Thumbprint: `5608A0E248FAD7716CFA237E48EDBDDE8E2C0E80`

## 設定

1. 從「開始」功能表開啟 **Lockscreen Weather**，選擇 **編輯小工具**，新增地點並儲存。
2. 開啟 Windows 的 **設定 → 個人化 → 鎖定畫面 → 小工具**，然後新增小工具。
3. 新增 **Lockscreen Weather** 的 **Weather** 小工具，每個地點新增一次。Microsoft 也有同名的小工具；本應用程式的圖示是藍色方塊上的黃色太陽。
4. 按 **Win+L** 查看結果。

第一個新增的小工具顯示地點 1，第二個顯示地點 2，依此類推。鎖定畫面上所有應用程式合計最多可放 4 個小工具。

| ![編輯小工具：地點](../images/edit-places.png) | ![編輯小工具：卡片外觀](../images/edit-appearance.png) |
|---|---|

### 應用程式設定

在**設定**頁面可以變更語言、佈景主題、更新間隔和單位。

| ![設定頁面](../images/settings.png) | ![9 種語言的清單](../images/languages.png) | ![日文的設定頁面](../images/settings-ja.png) |
|---|---|---|

## 更新和解除安裝

**更新：** 執行較新的安裝程式。您的地點和已釘選的小工具都會保留。

**解除安裝：** 在 **設定 → 應用程式 → 已安裝的應用程式** 中移除 **Lockscreen Weather (setup)**。這會移除應用程式、其資料和憑證。.NET 和 Windows App Runtime 會保留，因為其他應用程式可能需要它們。

如果解除安裝後再重新安裝，需要重新釘選小工具。

## 可能遇到的問題

| 現象 | 處理方式 |
|---|---|
| Windows 設定中的小工具沒有名稱或圖示 | 關閉「設定」，再重新開啟該頁面。如果仍然如此，請移除該小工具並重新新增。 |
| 卡片提示尚未設定地點 | 小工具多於地點。請在應用程式中新增地點，或移除一個小工具。 |
| 「已過期」、「離線」或「資料錯誤」 | 卡片會保留最後收到的資料並顯示其時間。下次重新整理成功後會自動恢復。 |
| 鎖定畫面上的中文漢字顯示為日文字形 | 見下文。 |

**已知限制**

- 在 Windows 中，小工具在任何語言下都叫「Weather」。
- 測試電腦的 Windows 語言中包含日文，中文卡片在該電腦上顯示為日文字形。文字可以閱讀，但部分筆畫不同。設定為中文的電腦可能會正確顯示，但我們未能驗證。
- 譯文未經母語人士審閱，歡迎指正。
- 需要您自己的 API 金鑰的資料來源已在程式碼中，但處於關閉狀態，因為尚未以真實帳號測試。

## 天氣資料

- [Open-Meteo](https://open-meteo.com/) 是主要資料來源 (CC BY 4.0)。地點搜尋也使用 Open-Meteo，其資料來自 [GeoNames](https://www.geonames.org/)。
- [MET Norway](https://api.met.no/) 是 Open-Meteo 無法使用時的備用來源 (CC BY 4.0)。

**Open-Meteo 的免費 API 僅限非商業用途。** MIT 授權條款適用於本專案的程式碼，不適用於天氣資料。

預報可能有誤。請勿依賴本應用程式做出與安全有關的決定。

## 協助與貢獻

請在 [Issues](../../../../issues) 中回報錯誤或提出建議。建置應用程式或修正譯文請參閱 [CONTRIBUTING.md](../../CONTRIBUTING.md)，安全性問題請參閱 [SECURITY.md](../../SECURITY.md)。這些文件為英文。

## 授權條款

[MIT](../../LICENSE)。天氣圖示為 Microsoft 的 Fluent Emoji，同樣採用 MIT 授權條款。詳情：[THIRD-PARTY-NOTICES.md](../../THIRD-PARTY-NOTICES.md)。

本專案與 Microsoft、Open-Meteo 和 MET Norway 均無關聯。
