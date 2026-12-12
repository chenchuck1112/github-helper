# GitHub 浏览助手

一个 Windows 桌面小工具，两件事：

1. **当 GitHub 的快捷入口**：热门榜、按语言热门、仓库直达、网页版 VS Code 看代码、连通性检测。
2. **复制链接就自动加速下载**：后台盯着剪贴板，一识别到 GitHub 文件链接就自动测速、挑最快镜像通道开始下载，支持断点续传。

单文件 32 KB，不需要安装，不依赖 .NET 之外的任何运行库。

## 下载

不用编译，直接下现成的：

**[⬇ GitHubBrowserHelper_v1.0.0.exe](https://github.com/chenchuck1112/github-helper/releases/latest/download/GitHubBrowserHelper_v1.0.0.exe)**（32 KB）

需要 Windows 7 及以上，系统自带的 .NET Framework 4.x 就够，不用装任何东西。

## 界面

![界面截图](assets/screenshot.png)

## 功能

**浏览**
- 热门榜 / 每日热门 / 按语言热门（C#、C++、Python、JavaScript、TypeScript、Java、Go、Rust、Lua、Shell）
- 输入 `owner/repo` 打开仓库，回车即可
- 「代码模式」直接打开 `github.dev`，在网页里像 VS Code 一样读代码，不用克隆
- 「检查连通」实时测 github.com 与 github.dev 的响应延迟

**下载**
- 复制 `releases/download`、`archive`、`raw` 这类链接后自动识别
- 并发测速 10 个镜像通道，自动选最快的
- 流式下载到 `下载\GitHub`，写 `.part` 临时文件，中断后再次下载自动续传
- 下载完成弹出托盘提示
- 最小化缩到托盘，后台继续监听剪贴板

**资源占用**
- 空闲 CPU 0%
- 启动约 50 MB，闲置 20 秒后自动压缩工作集到 6~7 MB

## 使用

1. 双击 `GitHub浏览助手.exe`
2. 复制一个 GitHub 文件链接（比如 Release 里的某个包）
3. 工具自动测速并开始下载，文件在 `下载\GitHub`

也可以手动粘贴链接到「文件地址」，点「测速」或「下载」。

## 编译

只需要 Windows 自带的 .NET Framework 4.x 编译器，不需要 Visual Studio：

```powershell
.\build.ps1
```

脚本会调用 `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`，输出 `dist\GitHub浏览助手.exe`。

手动编译等价命令：

```powershell
csc /target:winexe /out:GitHub浏览助手.exe /optimize+ /codepage:65001 `
    /win32icon:assets\icon.ico `
    /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll `
    src\Main.cs
```

## 说明

- 镜像通道是第三方公共服务，可用性会随时间变化，工具内置自动测速来适应这种情况。
- 仅用于加速 GitHub 公开文件的下载，不做代理、不改变网络环境。

## License

MIT
