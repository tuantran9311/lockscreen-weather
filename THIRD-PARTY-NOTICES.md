# Third-party notices

The [MIT license](LICENSE) of this project does not cover the items below.

## Weather data

| Source | Used for | License |
|---|---|---|
| [Open-Meteo](https://open-meteo.com/) | Forecasts, place search | [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/); the free API is for [non-commercial use](https://open-meteo.com/en/terms) |
| [MET Norway](https://api.met.no/) | Backup forecasts, sunrise and sunset; two recorded responses in the test fixtures | [CC BY 4.0](https://api.met.no/doc/License.html) |
| [GeoNames](https://www.geonames.org/) | Place names, through Open-Meteo | [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) |

The app converts units, rounds values and maps weather codes to its own icons and texts.

## Included in the app package

| Component | License |
|---|---|
| Windows App SDK, including WinUI and the Windows ML and AI libraries that come with it | [Microsoft Software License Terms](https://www.nuget.org/packages/Microsoft.WindowsAppSDK/2.7.2/License) |
| Microsoft Edge WebView2 SDK | [License](https://www.nuget.org/packages/Microsoft.Web.WebView2/1.0.3719.77/License) |
| Windows SDK projection for .NET | [Windows SDK license](https://aka.ms/WinSDKLicenseURL) |
| System.Numerics.Tensors | [MIT](https://licenses.nuget.org/MIT), © .NET Foundation and Contributors |

.NET Runtime and Windows App Runtime are not included. Users install them from Microsoft.

## Installer

Built with [Inno Setup](https://jrsoftware.org/isinfo.php) ([license](https://jrsoftware.org/files/is/license.txt)). The files in `installer/languages` are translations from the Inno Setup project; their authors are named in the files.

## Fluent Emoji

The weather icons in `src/LockscreenWeather.Core/Icons` are from [Fluent Emoji](https://github.com/microsoft/fluentui-emoji) (3D style), scaled down from 256 to 96 pixels.

```
MIT License

Copyright (c) Microsoft Corporation.

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE

```
