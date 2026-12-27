# Architecture

| Part | What it is |
|---|---|
| `LockscreenWeather.Core` | Library without UI: sources, cache, card layout, texts, settings file. All unit tests target it. |
| `LockscreenWeather.App` | The widget provider. A COM local server without visible windows, started by Windows when a widget is needed. |
| `LockscreenWeather.Settings` | The WinUI 3 app the user opens from Start. |
| `scripts` | Builds both programs and assembles the app package. |
| `installer` | Inno Setup script, its PowerShell helper and the build script. |

Both programs are in one MSIX package and share its `LocalState` folder.

## How data flows

1. The user edits places in the app, which writes `config.json`.
2. The provider watches that file, reloads it and pushes new cards to Windows.
3. Every 5 minutes the provider checks whether a refresh is due (every 30–60 minutes, as set by the user). Cards are pushed only when their content changes.
4. `assignments.json` stores which widget shows which place. After each start the provider compares it with the widgets Windows reports and drops the ones that no longer exist.

A card is never empty. Without new data it keeps the last values and says why: stale, offline, data error or app error.

## Sources

Each source implements `IWeatherProvider` and converts its answer to one shared model. MET Norway is asked only if Open-Meteo has a network error, a timeout, a server error (5xx) or a used-up quota (429). It requires contact information in the request, so it stays off while `ProjectInfo.RepositoryUrl` is `null`.

Sources that need a key are hidden until `Verified` is set in `ProviderCatalog`, which requires a test with a real account.

## Things that are easy to break

- **The hidden window of the provider.** Windows asks packaged apps to close by sending `WM_QUERYENDSESSION` and `WM_ENDSESSION` to their top-level windows. Without such a window, Windows waits about 34 seconds and then kills the provider on every update and uninstall. `CloseRequestWindow` exists only for this. A message-only window does not work.
- **The CLSID** must be the same in `WidgetProvider.cs` and twice in `AppxManifest.xml`.
- **The widget name** in the manifest is fixed text. With `ms-resource:`, Windows did not translate it and the widget disappeared from the list.
- **Package name and publisher** decide the package family. Changing either makes Windows treat it as a different app: users lose their settings and pinned widgets.
- **The version** in `AppxManifest.xml` must increase with every release.
