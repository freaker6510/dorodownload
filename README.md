<div align="center">

# dorodownload

**一个轻巧的 Windows 视频与音频下载工具**

粘贴链接即可预览，选好格式或集数后开始下载。

[项目主页](https://freaker6510.github.io/dorodownload/) · [构建说明](#从源码构建)

![dorodownload 界面预览](docs/screenshot.png)

</div>

## 功能

- 支持哔哩哔哩、YouTube 和 X 的链接预览。
- 支持 B 站番剧选集、队列下载和暂停后继续。
- 支持 MP4、MP3、M4A 和 WAV，提供 96 kbps 的小体积 MP3 选项。
- 支持 B 站官方扫码。YouTube 要求验证时，可以打开官方登录页。
- B 站网络自动选择，下载进度按已接收字节显示。

平台验证、地区和账号权限会影响可用格式。请下载你有权保存的内容。

## 从源码构建

环境为 Windows x64、Windows PowerShell 5.1、.NET Framework 4.8 和 Microsoft Edge WebView2 Runtime。准备下列依赖并放进仓库的 `bin` 目录。

| 依赖 | 文件 |
| --- | --- |
| [yt-dlp](https://github.com/yt-dlp/yt-dlp/releases) | `yt-dlp.exe` |
| [FFmpeg](https://ffmpeg.org/download.html) | `ffmpeg.exe` |
| [Node.js](https://nodejs.org/en/download) | `node.exe` |
| [Microsoft.Web.WebView2](https://www.nuget.org/packages/Microsoft.Web.WebView2/) | 将 .NET Framework 版 Core 和 WinForms DLL，以及 x64 的 `WebView2Loader.dll` 放入 `bin` |

在仓库根目录运行下面的命令，再双击生成的 `dorodownload.exe`。

```powershell
powershell.exe -NoProfile -STA -File .\src\build.ps1
```

## 源码与许可

`app.ps1` 连接界面、账号和下载任务，`src` 包含 WinForms 界面和平台登录组件，`bin` 里的 PowerShell 模块负责队列和进度。

仓库以 MIT 许可提供项目自有源码和原创插画。第三方依赖沿用各自的许可证。公开版采用原创猫耳吉祥物。第三方 Doro 表情和 GIF 未随仓库发布。

