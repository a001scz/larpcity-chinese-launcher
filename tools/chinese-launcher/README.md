# LarpCity 中文启动器

这是 `larpcity/larp` 分支中新增的独立 Windows 中文启动器，位于 `tools/chinese-launcher`。它用于整理画质、输入和高级选项，并提供版本查询、更新日志中文显示与全量更新辅助。

> **非官方第三方工具。本工具目录及发布附件不包含任何游戏本体、游戏资源或 LarpCity 官方二进制程序。分支仅保留上游公开源代码及其许可证，未修改上游源码。用户必须自备合法取得且兼容的游戏文件。** 详见[免责声明与版权说明](DISCLAIMER.md)。

## 功能

- 中文图形界面：画质、分辨率、超分辨率、帧生成、输入和实验选项。
- 设置保存在启动器运行目录，存档与游戏本体分离。
- 查询正式版和测试版，显示发布时间、发布说明与兼容的 Windows NVIDIA FULL 包。
- 更新日志自动翻译成中文，支持英文原文切换及标题、列表、代码的富文本排版。
- 仅在用户确认后执行全量更新；下载后校验 SHA-256，安装前备份将被替换的文件、设置和存档。
- 翻译服务不可用时保留英文原文，不影响版本查询和更新功能。

## 下载与使用

1. 按相关第三方项目的官方说明，自行准备合法取得且兼容的游戏与 LarpCity 运行环境。
2. 从本分支的 Releases 下载独立的 `LarpCity-Chinese-Launcher.exe`；也可以从源码自行构建。
3. 将启动器放入你的 LarpCity 工作目录后运行，并在界面中选择实际游戏目录。
4. 核对发布页提供的 SHA-256。启动器未进行代码签名，Windows 可能显示未知发布者提示。

**不要把启动器放进源码目录后直接用于管理个人文件。** 运行时产生的配置、缓存和日志已加入本目录的 `.gitignore`，公开提交前仍应自行检查。

## 从源码构建

要求：

- Windows 10/11。
- .NET Framework 4.x 及自带的 C# 编译器（`csc.exe`）。
- 无需 NuGet 包，无需下载任何游戏文件。

在 `tools/chinese-launcher` 目录执行：

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
```

输出：

```text
artifacts\LarpCity-Chinese-Launcher.exe
artifacts\LarpCity-Chinese-Launcher.exe.sha256.txt
```

## 目录

```text
src/
  ChineseLauncher.cs           主界面、设置与启动逻辑
  LauncherUpdates.cs           发布查询、翻译、下载与校验
  LauncherUpdateInstaller.cs   全量更新脚本与更新模块自检
  LauncherNotesFormatting.cs   更新日志富文本排版
build.ps1                     本地构建脚本
LICENSE                       仅适用于本启动器原创代码和文档
DISCLAIMER.md                 非官方、无游戏文件及用户责任声明
THIRD_PARTY_NOTICES.md        第三方名称、服务和运行环境说明
```

## 隐私与网络访问

本工具不要求 GitHub 账号，不包含分析统计或广告模块。以下操作需要网络：

- 查询版本和发布说明：GitHub 公共接口。
- 可选更新日志翻译：必应中国公共翻译页面。
- 用户主动确认的全量更新：LarpCity 官方 GitHub 发布附件。

翻译会话参数在运行时从公共页面获取，不附带用户账号凭据。游戏路径和个人设置仅保存在本机运行目录，不应被提交到公开仓库。

## 许可与分支说明

- 2026-12-10：在 `chinese-launcher` 分支新增本独立工具，未修改上游已有文件。
- 本启动器的原创源码和文档采用 [MIT License](LICENSE)。
- 上游 LarpCity 源代码及其版权、许可证保留在仓库原有位置；根目录的 GPLv3 `LICENSE` 不因本工具的单独许可而改变。
- 本目录的许可证仅覆盖新增工具，不授予任何第三方游戏、软件、商标或资源的权利。
