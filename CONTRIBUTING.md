# Contributing

Bug reports, translation fixes and pull requests are welcome. For larger changes, please open an issue first.

Never put API keys, passwords or your own places into issues, code or test data.

## Fix a translation

Texts of the app and the cards are in `src/LockscreenWeather.Core/Resources/Strings.<language>.resx`. Texts of the installer are in `installer/messages.iss`. English is the original.

- Keep placeholders such as `{0}`. Tests check them.
- Card texts must be short: the lock screen card is narrow, and a test checks their width.
- You can also open an issue with the "Translation" form instead of editing files.

## Build and test

The core library and its tests need only the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0), on Windows. The tests do not use the network.

```
dotnet test src/LockscreenWeather.sln
```

To run the app during development, turn on Developer Mode in Windows, then run this in PowerShell 7:

```
src\app-build-and-register.ps1
```

It builds in `%LOCALAPPDATA%\lockscreen-weather-public` and registers the app for your account. `src\app-show-log.ps1` shows the log of the widget. If you installed the released version, uninstall it first: both use the same package name.

`installer\build-installer.ps1` builds the installer. It needs the Windows SDK, Inno Setup 6.7 or newer and a code signing certificate of your own whose subject equals `Publisher` in `AppxManifest.xml`. The project's signing key is not in this repository and never will be.

[docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) explains how the parts work together.
