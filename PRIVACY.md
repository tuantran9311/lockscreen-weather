# Privacy

Lockscreen Weather has no server, no accounts, no ads and no analytics. The developers receive nothing from your PC.

## What the app sends

| Sent to | When | What |
|---|---|---|
| Open-Meteo | When the widgets or the app refresh | Coordinates of your places, and which values are needed |
| Open-Meteo | When you search for a place | The text you type and your language |
| MET Norway | Only when Open-Meteo is unavailable or over its limit | Coordinates of your places, rounded to 4 decimals; the app name, its version and the address of this project |

The app does not use the location of your PC. It only knows the places you add. As with any internet request, these services can see your IP address. Their own policies apply: [Open-Meteo](https://open-meteo.com/en/terms), [MET Norway](https://api.met.no/doc/TermsOfService).

Windows itself and the Microsoft components the app needs may send data to Microsoft, under the [Microsoft Privacy Statement](https://aka.ms/privacy). Links in the app open in your browser.

## What stays on your PC

Everything is in `%LOCALAPPDATA%\Packages\LockscreenWeather.Desktop_a9x9jbbm389f4\LocalState`: your settings and places, the last weather data and small log files. The logs contain server names and error messages, not your places. Please still read a log before you attach it to a public issue.

Uninstalling the app deletes this folder.

The code also supports sources that need your own API key. They are switched off in this version. If they are enabled later, keys are stored encrypted for your Windows account and sent only to the source they belong to.

## Questions

Open an [issue](../../issues), without personal details. Changes to this page are visible in its history on GitHub.
