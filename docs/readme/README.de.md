# Lockscreen Weather

[English](../../README.md) · [Français](README.fr.md) · **Deutsch** · [Русский](README.ru.md) · [日本語](README.ja.md) · [한국어](README.ko.md) · [简体中文](README.zh-Hans.md) · [繁體中文](README.zh-Hant.md) · [Tiếng Việt](README.vi.md)

> Maschinelle Übersetzung, noch nicht von Muttersprachlern geprüft. Bei Abweichungen gilt die [englische Fassung](../../README.md).

Wetter-Widgets für den Sperrbildschirm von Windows 11. Bis zu 4 Orte, kein Konto nötig.

![Vier Wetterkarten auf dem Sperrbildschirm von Windows 11](../images/lock-screen.png)

![Das App-Fenster: aktuelles Wetter, nächste 24 Stunden und nächste Tage](../images/weather.png)

*Beispielorte. Der Hintergrund des Sperrbildschirms wurde für das Bild durch einen schlichten ersetzt. Oberfläche auf Englisch.*

- Ein Widget pro Ort, bis zu 4 Orte.
- Jede Karte zeigt die Temperatur, die Wetterlage und die Angaben Ihrer Wahl: Höchst-/Tiefstwert, Regenwahrscheinlichkeit, gefühlte Temperatur, Luftfeuchtigkeit, Wind, Luftdruck, UV, Sonnenauf-/-untergang.
- Ein App-Fenster mit dem aktuellen Wetter, den nächsten 24 Stunden und bis zu 10 Tagen.
- 9 Sprachen: Englisch, Französisch, Deutsch, Russisch, Japanisch, Koreanisch, vereinfachtes Chinesisch, traditionelles Chinesisch und Vietnamesisch.
- Keine Werbung, kein Tracking, kein eigener Server. Siehe [PRIVACY.md](../../PRIVACY.md) (Englisch).

> Dies ist eine frühe Version (0.9). Sie wurde auf einem einzigen PC mit Windows 11 26H2 (Build 26300) getestet. Rückmeldungen zu anderen Versionen sind willkommen.

## Installation

Sie benötigen Windows 11 (x64) mit Sperrbildschirm-Widgets und zwei kostenlose Microsoft-Komponenten. Das Setup prüft beide und verlinkt, was fehlt.

- [.NET 10 Runtime (x64)](https://aka.ms/dotnet/10.0/dotnet-runtime-win-x64.exe)
- [Windows App Runtime 2.7 (x64)](https://aka.ms/windowsappsdk/2.7/latest/windowsappruntimeinstall-x64.exe)

1. Laden Sie `LockscreenWeather-Setup-…-x64.exe` unter [Releases](../../../../releases) herunter.
2. Optional: Prüfen Sie die Datei. Führen Sie in PowerShell `Get-FileHash .\LockscreenWeather-Setup-*.exe` aus und vergleichen Sie das Ergebnis mit dem SHA-256 auf der Release-Seite.
3. Starten Sie das Setup. Die `.exe` ist nicht signiert, deshalb kann Windows SmartScreen warnen. Stimmt der SHA-256 überein, wählen Sie **Weitere Informationen → Trotzdem ausführen**.
4. Entscheiden Sie, ob Sie dem Zertifikat vertrauen (siehe unten), und schließen Sie die Installation ab.

### Zum Zertifikat

Windows installiert ein App-Paket nur, wenn es dem Zertifikat vertraut, mit dem es signiert wurde. Dieses Projekt verwendet ein eigenes Zertifikat, das nicht von einer Zertifizierungsstelle gekauft wurde. Das Setup fragt Sie deshalb vorher:

- Wenn Sie zustimmen, wird das Zertifikat für alle Konten auf diesem PC zu **Vertrauenswürdige Personen** (Trusted People) hinzugefügt. Windows akzeptiert dann jede damit signierte App. Es wird nie zu den vertrauenswürdigen Stammzertifizierungsstellen hinzugefügt.
- Wenn Sie nicht zustimmen, bricht die Installation ab und es wird nichts installiert.
- Beim Deinstallieren der App wird das Zertifikat entfernt.

Thumbprint: `5608A0E248FAD7716CFA237E48EDBDDE8E2C0E80`

## Einrichten

1. Öffnen Sie **Lockscreen Weather** über das Startmenü, wählen Sie **Widgets bearbeiten**, fügen Sie Ihre Orte hinzu und speichern Sie.
2. Öffnen Sie in Windows **Einstellungen → Personalisierung → Sperrbildschirm → Widgets** und fügen Sie ein Widget hinzu.
3. Fügen Sie das Widget **Weather** von **Lockscreen Weather** einmal pro Ort hinzu. Microsoft hat ein Widget mit demselben Namen; unseres zeigt eine gelbe Sonne auf blauem Quadrat.
4. Drücken Sie **Win+L**, um das Ergebnis zu sehen.

Das erste hinzugefügte Widget zeigt Ort 1, das zweite Ort 2 und so weiter. Auf dem Sperrbildschirm ist Platz für insgesamt 4 Widgets aus allen Apps.

| ![Widgets bearbeiten: Orte](../images/edit-places.png) | ![Widgets bearbeiten: Aussehen der Karte](../images/edit-appearance.png) |
|---|---|

### Einstellungen

Auf der Seite **Einstellungen** finden Sie Sprache, Design, Aktualisierungsintervall und Einheiten.

| ![Die Seite mit den Einstellungen](../images/settings.png) | ![Die Liste der 9 Sprachen](../images/languages.png) | ![Die Einstellungen auf Japanisch](../images/settings-ja.png) |
|---|---|---|

## Aktualisieren und deinstallieren

**Aktualisieren:** Starten Sie das neuere Setup. Ihre Orte und angehefteten Widgets bleiben erhalten.

**Deinstallieren:** Entfernen Sie unter **Einstellungen → Apps → Installierte Apps** den Eintrag **Lockscreen Weather (setup)**. Damit werden die App, ihre Daten und das Zertifikat entfernt. .NET und Windows App Runtime bleiben, weil andere Apps sie verwenden können.

Wenn Sie die App deinstallieren und neu installieren, müssen Sie die Widgets erneut anheften.

## Mögliche Probleme

| Was Sie sehen | Was Sie tun können |
|---|---|
| Ein Widget hat in den Windows-Einstellungen keinen Namen oder kein Symbol | Schließen Sie die Einstellungen und öffnen Sie die Seite erneut. Hilft das nicht, entfernen Sie das Widget und fügen Sie es neu hinzu. |
| Die Karte meldet, dass es für diesen Platz noch keinen Ort gibt | Sie haben mehr Widgets als Orte. Fügen Sie in der App einen Ort hinzu oder entfernen Sie ein Widget. |
| „Veraltet“, „Offline“ oder „Datenfehler“ | Die Karte behält die zuletzt empfangenen Daten und zeigt deren Uhrzeit. Bei der nächsten erfolgreichen Aktualisierung ist das behoben. |
| Chinesische Zeichen in japanischer Form auf dem Sperrbildschirm | Siehe unten. |

**Bekannte Einschränkungen**

- In Windows heißt das Widget in jeder Sprache „Weather“.
- Auf dem Test-PC, der Japanisch unter seinen Windows-Sprachen hat, erscheinen chinesische Karten mit japanischen Zeichenformen. Der Text ist lesbar, aber einige Striche weichen ab. Auf Chinesisch eingestellte PCs zeigen ihn wahrscheinlich richtig an; das konnten wir nicht prüfen.
- Die Übersetzungen wurden nicht von Muttersprachlern geprüft. Korrekturen sind willkommen.
- Quellen, die einen eigenen API-Schlüssel brauchen, sind im Code enthalten, aber abgeschaltet, weil sie nicht mit echten Konten getestet wurden.

## Wetterdaten

- [Open-Meteo](https://open-meteo.com/) ist die Hauptquelle (CC BY 4.0). Auch die Ortssuche nutzt Open-Meteo, mit Daten von [GeoNames](https://www.geonames.org/).
- [MET Norway](https://api.met.no/) springt ein, wenn Open-Meteo nicht verfügbar ist (CC BY 4.0).

**Die kostenlose API von Open-Meteo ist nur für nicht kommerzielle Nutzung bestimmt.** Die MIT-Lizenz gilt für den Code dieses Projekts, nicht für die Wetterdaten.

Vorhersagen können falsch sein. Verlassen Sie sich bei sicherheitsrelevanten Entscheidungen nicht auf diese App.

## Hilfe und Mitarbeit

Melden Sie Fehler und Vorschläge unter [Issues](../../../../issues). Wie Sie die App bauen oder eine Übersetzung korrigieren, steht in [CONTRIBUTING.md](../../CONTRIBUTING.md). Bei Sicherheitsproblemen siehe [SECURITY.md](../../SECURITY.md). Diese Dokumente sind auf Englisch.

## Lizenz

[MIT](../../LICENSE). Die Wettersymbole sind Fluent Emoji von Microsoft, ebenfalls unter MIT. Einzelheiten: [THIRD-PARTY-NOTICES.md](../../THIRD-PARTY-NOTICES.md).

Dieses Projekt steht in keiner Verbindung zu Microsoft, Open-Meteo oder MET Norway.
