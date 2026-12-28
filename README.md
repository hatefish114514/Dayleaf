# 叶历 · Dayleaf

轻量、无第三方框架依赖的极简日历与日程工具，包含 **Android** 与 **Windows 桌面挂件** 双端，支持本地日程与多源 iCalendar（`.ics`）订阅同步。

## 下载与使用

前往本仓库的 **Releases** 页面下载安装包：
- **Android（8.0+）**：下载并安装 `Dayleaf-1.0.apk`。
- **Windows（.NET Framework 4.x）**：下载 `Dayleaf-Windows.zip`，完整解压（保留同级 `assets` 目录）后运行 `Dayleaf.exe`，详细操作见 [`Windows/使用说明.txt`](Windows/使用说明.txt)。

## 主要功能

- **Android 端**：月历 / 周历 / 日程三视图、农历与周末高亮；支持本地日程、系统日历与 `https://` / `webcal://` 订阅；5 套主题色、自定义字体与字号缩放、紧凑排列与隐私模式。
- **Windows 端**：桌面置底 / 普通 / 置顶窗口、自由缩放、边缘吸附、锁定防误触与鼠标穿透（双击托盘图标找回）；浅色 / 系统 / 深色 / 纯黑主题、毛玻璃与透明度调节；农历、二十四节气、2026 休班标记、进度条与气泡提醒；支持网络与本地 `.ics` 订阅、开机自启及 XML 备份恢复。
- **iCal 与时区**：内置 [Unicode CLDR 47](https://github.com/unicode-org/cldr/blob/release-47/common/supplemental/windowsZones.xml) 离线时区表，支持常见 `RRULE`（`DAILY`/`WEEKLY`/`MONTHLY`/`YEARLY`）、`EXDATE` 与 `RECURRENCE-ID`，单条异常日程自动跳过，网络失败保留本地缓存。

## 目录结构

```text
Dayleaf/
├── Android/    # Android 源码（Kotlin）、测试与构建脚本
├── Windows/    # Windows 源码（C# / WinForms）、使用说明与构建脚本
└── README.md
```

## 本地构建

在项目根目录使用 PowerShell 执行（脚本内含本机工具路径，换机编译请先按实际环境修改）：

- **Android**（需 JDK、Kotlin、Android SDK 36 / Build Tools 36.0.0）：`powershell -ExecutionPolicy Bypass -File .\Android\build.ps1`
- **Windows**（需 .NET Framework 4.x `csc.exe`）：`powershell -ExecutionPolicy Bypass -File .\Windows\build.ps1`

## 字体与许可

- 内置中文字体为 [小赖字体](https://github.com/lxgw/kose-font) 精简版（GB2312 常用字 + 标点与界面字符，SIL OFL 1.1），搭配英文字体 Nunito。
- 字体与 Unicode CLDR 47 许可文件均位于各平台 `assets/` 目录中。
