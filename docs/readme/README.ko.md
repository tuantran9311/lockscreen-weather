# Lockscreen Weather

[English](../../README.md) · [Français](README.fr.md) · [Deutsch](README.de.md) · [Русский](README.ru.md) · [日本語](README.ja.md) · **한국어** · [简体中文](README.zh-Hans.md) · [繁體中文](README.zh-Hant.md) · [Tiếng Việt](README.vi.md)

> 기계 번역이며 아직 원어민의 검토를 받지 않았습니다. 내용이 다르면 [영어판](../../README.md)이 우선합니다.

Windows 11 잠금 화면용 날씨 위젯. 최대 4개 지역, 계정 불필요.

![Windows 11 잠금 화면의 날씨 카드 4개](../images/lock-screen.png)

![앱 창: 현재 날씨, 앞으로 24시간, 이후 며칠 예보](../images/weather.png)

*지역은 예시입니다. 잠금 화면 배경은 단순한 배경으로 바꾸었습니다. 화면은 영어로 표시된 것입니다.*

- 위젯 하나에 지역 하나, 최대 4개 지역.
- 카드에는 기온과 날씨 상태, 그리고 직접 고른 항목이 표시됩니다: 최고/최저 기온, 강수 확률, 체감 온도, 습도, 바람, 기압, 자외선, 일출/일몰.
- 앱 창에서 현재 날씨, 앞으로 24시간, 최대 10일 예보를 볼 수 있습니다.
- 9개 언어: 영어, 프랑스어, 독일어, 러시아어, 일본어, 한국어, 중국어 간체, 중국어 번체, 베트남어.
- 광고, 추적, 자체 서버가 없습니다. [PRIVACY.md](../../PRIVACY.md)(영어)를 참고하세요.

> 초기 버전(0.9)입니다. Windows 11 26H2(빌드 26300) PC 한 대에서만 테스트했습니다. 다른 버전에서 사용한 결과를 알려 주세요.

## 설치

잠금 화면 위젯을 지원하는 Windows 11(x64)과 Microsoft의 무료 구성 요소 두 가지가 필요합니다. 설치 프로그램이 확인하고, 없는 항목의 링크를 안내합니다.

- [.NET 10 Runtime (x64)](https://aka.ms/dotnet/10.0/dotnet-runtime-win-x64.exe)
- [Windows App Runtime 2.7 (x64)](https://aka.ms/windowsappsdk/2.7/latest/windowsappruntimeinstall-x64.exe)

1. [Releases](../../../../releases)에서 `LockscreenWeather-Setup-…-x64.exe`를 다운로드하세요.
2. 선택 사항: 파일을 확인하세요. PowerShell에서 `Get-FileHash .\LockscreenWeather-Setup-*.exe`를 실행하고 결과를 릴리스 페이지의 SHA-256과 비교합니다.
3. 설치 프로그램을 실행하세요. `.exe` 파일은 서명되지 않아 Windows SmartScreen이 경고할 수 있습니다. SHA-256이 일치하면 **추가 정보 → 실행**을 선택하세요.
4. 인증서를 신뢰할지 결정하고(아래 참고) 설치를 마치세요.

### 인증서 안내

Windows는 서명에 사용된 인증서를 신뢰할 때만 앱 패키지를 설치합니다. 이 프로젝트는 인증 기관에서 구입한 인증서가 아니라 자체 인증서를 사용합니다. 그래서 설치 프로그램이 먼저 묻습니다.

- 동의하면 이 PC의 모든 계정에 대해 인증서가 **신뢰할 수 있는 사용자**(Trusted People)에 추가됩니다. 이후 Windows는 이 인증서로 서명된 모든 앱을 받아들입니다. 신뢰할 수 있는 루트 인증 기관에는 절대 추가되지 않습니다.
- 동의하지 않으면 설치가 중단되고 아무것도 설치되지 않습니다.
- 앱을 제거하면 인증서도 제거됩니다.

Thumbprint: `5608A0E248FAD7716CFA237E48EDBDDE8E2C0E80`

## 설정 방법

1. 시작 메뉴에서 **Lockscreen Weather**를 열고 **위젯 편집**에서 지역을 추가한 뒤 저장하세요.
2. Windows **설정 → 개인 설정 → 잠금 화면 → 위젯**을 열고 위젯을 추가하세요.
3. **Lockscreen Weather**의 **Weather** 위젯을 지역마다 한 번씩 추가하세요. Microsoft에도 같은 이름의 위젯이 있습니다. 이 앱의 위젯은 파란 사각형에 노란 해가 있습니다.
4. **Win+L**을 눌러 결과를 확인하세요.

처음 추가한 위젯은 지역 1, 두 번째 위젯은 지역 2를 표시하며 이후도 같습니다. 잠금 화면에는 모든 앱을 합쳐 위젯 4개까지 놓을 수 있습니다.

| ![위젯 편집: 지역](../images/edit-places.png) | ![위젯 편집: 카드 모양](../images/edit-appearance.png) |
|---|---|

### 앱 설정

**설정** 페이지에서 언어, 테마, 업데이트 간격, 단위를 바꿀 수 있습니다.

| ![설정 페이지](../images/settings.png) | ![9개 언어 목록](../images/languages.png) | ![일본어로 표시한 설정 페이지](../images/settings-ja.png) |
|---|---|---|

## 업데이트와 제거

**업데이트:** 새 설치 프로그램을 실행하세요. 지역과 고정한 위젯은 그대로 유지됩니다.

**제거:** **설정 → 앱 → 설치된 앱**에서 **Lockscreen Weather (setup)**을 제거하세요. 앱과 앱 데이터, 인증서가 제거됩니다. .NET과 Windows App Runtime은 다른 앱이 사용할 수 있어 남겨 둡니다.

제거한 뒤 다시 설치하면 위젯을 다시 고정해야 합니다.

## 발생할 수 있는 문제

| 증상 | 해결 방법 |
|---|---|
| Windows 설정에서 위젯의 이름이나 아이콘이 보이지 않음 | 설정을 닫고 페이지를 다시 여세요. 그래도 안 되면 위젯을 제거하고 다시 추가하세요. |
| 카드에 지정된 지역이 없다고 표시됨 | 위젯이 지역보다 많습니다. 앱에서 지역을 추가하거나 위젯을 제거하세요. |
| “오래됨”, “오프라인” 또는 “데이터 오류” | 카드는 마지막으로 받은 데이터를 유지하고 그 시각을 표시합니다. 다음 새로 고침에 성공하면 정상으로 돌아옵니다. |
| 잠금 화면에서 중국어 한자가 일본식 글자 모양으로 보임 | 아래를 참고하세요. |

**알려진 제한 사항**

- Windows에서 위젯 이름은 모든 언어에서 “Weather”입니다.
- 테스트 PC는 Windows 언어에 일본어가 포함되어 있으며, 중국어 카드가 일본식 글자 모양으로 표시됩니다. 읽을 수는 있지만 일부 획이 다릅니다. 중국어로 설정된 PC에서는 아마 올바르게 표시되겠지만 확인하지 못했습니다.
- 번역은 원어민의 검토를 받지 않았습니다. 수정 제안을 환영합니다.
- 개인 API 키가 필요한 데이터 출처는 코드에 있지만 꺼져 있습니다. 실제 계정으로 테스트하지 않았기 때문입니다.

## 날씨 데이터

- [Open-Meteo](https://open-meteo.com/)가 기본 출처입니다(CC BY 4.0). 지역 검색에도 [GeoNames](https://www.geonames.org/) 데이터를 쓰는 Open-Meteo를 사용합니다.
- [MET Norway](https://api.met.no/)는 Open-Meteo를 사용할 수 없을 때의 예비 출처입니다(CC BY 4.0).

**Open-Meteo의 무료 API는 비상업적 용도로만 사용할 수 있습니다.** MIT 라이선스는 이 프로젝트의 코드에 적용되며 날씨 데이터에는 적용되지 않습니다.

예보는 틀릴 수 있습니다. 안전과 관련된 결정을 이 앱에 의존하지 마세요.

## 도움말과 기여

버그 신고와 제안은 [Issues](../../../../issues)에 남겨 주세요. 앱 빌드와 번역 수정은 [CONTRIBUTING.md](../../CONTRIBUTING.md), 보안 문제는 [SECURITY.md](../../SECURITY.md)를 참고하세요. 이 문서들은 영어로 되어 있습니다.

## 라이선스

[MIT](../../LICENSE). 날씨 아이콘은 Microsoft의 Fluent Emoji이며 역시 MIT입니다. 자세한 내용: [THIRD-PARTY-NOTICES.md](../../THIRD-PARTY-NOTICES.md).

이 프로젝트는 Microsoft, Open-Meteo, MET Norway와 관련이 없습니다.
