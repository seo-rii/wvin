# Third-party notices

The [wvin MIT license](LICENSE) covers the project's original code and documentation. External software, brands and data retain their respective terms.

## Windows x64 build

Review and accept the applicable component terms before using or redistributing a packaged build. The self-contained application includes runtime files. Keep the accompanying licenses and notices with those files.

| Component | Terms bundled in the published folder |
| --- | --- |
| [.NET runtime](https://github.com/dotnet/runtime) | `licenses/dotnet/LICENSE.TXT` and `THIRD-PARTY-NOTICES.TXT` in the same folder |
| [Windows App SDK and WinUI](https://github.com/microsoft/WindowsAppSDK) | Microsoft Windows App SDK terms and notices in `licenses/winui/` and additional notices in `licenses/windowsappsdk/` |
| [WebView2 SDK](https://www.nuget.org/packages/Microsoft.Web.WebView2) | `licenses/webview2/LICENSE.txt` and `NOTICE.txt` |

The build uses the [Windows SDK](https://aka.ms/WinSDKLicenseURL) and C++ build tools under their own terms. Test frameworks and build tools are development dependencies.

## Device presets and AutoEq

The built-in presets are wvin tuning suggestions. Model names identify compatible devices. See the sources for [laptop speakers](docs/devices.md) and [Galaxy Buds4 Pro](docs/presets.md#galaxy-buds4-pro). The project is independent of the manufacturers.

[AutoEq](https://github.com/jaakkopasanen/AutoEq) by Jaakko Pasanen supplies the online headphone index and correction curves on demand. The repository and builds do not bundle the AutoEq dataset. Its [license](https://github.com/jaakkopasanen/AutoEq/blob/master/LICENSE) follows.

```text
MIT License

Copyright (c) 2018-2022 Jaakko Pasanen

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
SOFTWARE.
```
