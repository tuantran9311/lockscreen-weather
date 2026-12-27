# Lockscreen Weather

**English** · [Français](docs/readme/README.fr.md) · [Deutsch](docs/readme/README.de.md) · [Русский](docs/readme/README.ru.md) · [日本語](docs/readme/README.ja.md) · [한국어](docs/readme/README.ko.md) · [简体中文](docs/readme/README.zh-Hans.md) · [繁體中文](docs/readme/README.zh-Hant.md) · [Tiếng Việt](docs/readme/README.vi.md)

Weather widgets for the Windows 11 lock screen. Up to 4 places, no account needed.

![Four weather cards on the Windows 11 lock screen](docs/images/lock-screen.png)

![The app window: current weather, next 24 hours and next days](docs/images/weather.png)

*Sample places. The lock screen background was replaced with a plain one for this picture.*

- One widget per place, up to 4 places.
- Each card shows the temperature, the condition and the details you choose: high/low, chance of rain, feels-like, humidity, wind, pressure, UV, sunrise/sunset.
- An app window with the current weather, the next 24 hours and up to 10 days.
- 9 languages: English, French, German, Russian, Japanese, Korean, Simplified Chinese, Traditional Chinese and Vietnamese.
- No ads, no tracking, no server of our own. See [PRIVACY.md](PRIVACY.md).

> This is an early version (0.9). It has been tested on one PC, with Windows 11 26H2 (build 26300). Reports from other versions are welcome.

## Install

You need Windows 11 (x64) with lock screen widgets, and two free Microsoft components. The installer checks for both and links to whatever is missing.

- [.NET 10 Runtime (x64)](https://aka.ms/dotnet/10.0/dotnet-runtime-win-x64.exe)
- [Windows App Runtime 2.7 (x64)](https://aka.ms/windowsappsdk/2.7/latest/windowsappruntimeinstall-x64.exe)

1. Download `LockscreenWeather-Setup-…-x64.exe` from [Releases](../../releases).
2. Optional: check the file. In PowerShell, run `Get-FileHash .\LockscreenWeather-Setup-*.exe` and compare the result with the SHA-256 on the release page.
3. Run the installer. The `.exe` is not signed, so Windows SmartScreen may warn you. If the hash matches, choose **More info → Run anyway**.
4. Read the [terms of use](installer/terms.txt), decide whether to trust the certificate (see below), then finish the installation.

### About the certificate

Windows only installs an app package if it trusts the certificate that signed it. This project uses its own certificate, not one bought from a certificate authority. The installer therefore asks you first:

- If you agree, the certificate is added to **Trusted People** for every account on this PC. Windows will then accept any app signed with it. It is never added to the trusted root authorities.
- If you do not agree, the installation stops and nothing is installed.
- Uninstalling the app removes the certificate.

Thumbprint: `5608A0E248FAD7716CFA237E48EDBDDE8E2C0E80`

## Set up

1. Open **Lockscreen Weather** from Start, choose **Edit widgets**, add your places and save.
2. Open Windows **Settings → Personalization → Lock screen → Widgets → Add widget**.
3. Add the widget named **Weather** from **Lockscreen Weather**, once for each place. Microsoft has a widget with the same name; ours has a yellow sun on a blue square.
4. Press **Win+L** to see the result.

The first widget you add shows place 1, the second shows place 2, and so on. The lock screen has room for 4 widgets in total, from all apps.

| ![Edit widgets: places](docs/images/edit-places.png) | ![Edit widgets: appearance of the card](docs/images/edit-appearance.png) |
|---|---|

### Settings

The **Settings** page has the app language, theme, refresh interval and units.

| ![The Settings page](docs/images/settings.png) | ![The list of 9 languages](docs/images/languages.png) | ![The Settings page in Japanese](docs/images/settings-ja.png) |
|---|---|---|

## Update and uninstall

**Update:** run the newer installer. Your places and pinned widgets are kept.

**Uninstall:** in **Settings → Apps → Installed apps**, remove **Lockscreen Weather (setup)**. This removes the app, its data and the certificate. .NET and Windows App Runtime stay, because other apps may use them.

If you uninstall and install again, you need to pin the widgets again.

## Problems you may see

| What you see | What to do |
|---|---|
| A widget has no name or icon in Windows Settings | Close Settings and open the page again. If that does not help, remove the widget and add it again. |
| The card says there is no place for this slot | You have more widgets than places. Add a place in the app or remove a widget. |
| "Stale", "Offline" or "Data error" | The card keeps the last data it received and shows its time. It recovers on its own at the next successful refresh. |
| Chinese characters in Japanese style on the lock screen | See below. |

**Known limits**

- The widget is always called "Weather" in Windows, in every language.
- On the test PC, which has Japanese among its Windows languages, cards in Chinese use Japanese character shapes. The text is readable, but some strokes differ. PCs set to Chinese probably show it correctly; we have not been able to check.
- Translations have not been reviewed by native speakers. Corrections are welcome.
- Sources that need your own API key are in the code but switched off, because they have not been tested with real accounts.

## Weather data

- [Open-Meteo](https://open-meteo.com/) is the main source (CC BY 4.0). Place search also uses Open-Meteo, with data from [GeoNames](https://www.geonames.org/).
- [MET Norway](https://api.met.no/) is the backup when Open-Meteo is unavailable (CC BY 4.0).

**Open-Meteo's free API is for non-commercial use only.** The MIT license covers this project's code, not the weather data.

Forecasts can be wrong. Do not rely on this app for decisions about safety.

## Help and contribute

Report bugs and suggest improvements in [Issues](../../issues). To build the app or fix a translation, see [CONTRIBUTING.md](CONTRIBUTING.md). For security problems, see [SECURITY.md](SECURITY.md).

## License

[MIT](LICENSE). Weather icons are Fluent Emoji by Microsoft, also MIT. Details: [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

This is an independent volunteer project. It is not affiliated with, endorsed by or sponsored by Microsoft, Open-Meteo, MET Norway or GeoNames. Microsoft and Windows are trademarks of the Microsoft group of companies.
