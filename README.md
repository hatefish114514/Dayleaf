# 叶历 · Dayleaf

一款轻量、无第三方框架依赖的极简日历与日程工具，包含 **Android 客户端** 与 **Windows 桌面挂件版**，均支持本地日程管理与多源 iCalendar（`.ics`）订阅同步。

## 主要特性

### Android 端（v1.0 · Android 8.0+）
- **多视图与农历**：支持月历、周历、日程三种视图，可切换周日/周一为每周第一天，支持农历显示与周末高亮。
- **多源日程整合**：支持本地日程管理、可选读取手机系统日历，以及多个 `https://` / `webcal://` iCal 订阅（支持将只读订阅复制到本地编辑）。
- **外观与字体**：提供 5 套主题色，内置小赖字体 + Nunito 混排字体，支持导入本地 `.ttf` / `.otf` 自定义字体、字号缩放与正文加粗。
- **日程过滤与隐私**：支持紧凑排列、合并重复日程、隐藏已结束日程、隐私模式（隐藏日程详情）。

### Windows 桌面版（.NET Framework 4.x）
- **桌面挂件体验**：支持桌面置底、普通窗口、始终置顶三种层级，支持四边/四角自由缩放、屏幕边缘吸附、锁定防误触与鼠标穿透（双击托盘图标可一键找回并解锁）。
- **外观定制**：浅色 / 跟随系统 / 深色 / 纯黑四种主题，支持自定义强调色、背景透明度、毛玻璃效果、中英文字体独立选择与整体缩放，设置页支持实时预览。
- **日历与日程**：支持月历/周历/仅日程/仅日历等排版，内置农历、二十四节气与 2026 年中国大陆休班标记；支持进行中进度条、一小时内倒计时与开始前气泡提醒。
- **订阅与备份**：支持多个 `https://`、`webcal://` 及本地 `.ics` 文件订阅并分配颜色；支持开机自启及 XML 数据导出/恢复。

## 目录结构

```text
Dayleaf/
├── Android/                 # Android 1.0 源码（Kotlin）、单元测试与构建脚本
├── Windows/                 # Windows 桌面版源码（C# / WinForms）、使用说明与构建脚本
├── LeafWin/                 # 已解压的 Windows 可运行目录（含 assets）
├── releases/
│   ├── Dayleaf-1.0.apk      # Android 最新安装包
│   └── Dayleaf-Windows.zip  # Windows 免安装压缩包
├── README.md                # 项目说明
└── .gitignore               # Git 忽略规则
```

## 安装与运行

- **Android**：下载并安装 [`releases/Dayleaf-1.0.apk`](releases/Dayleaf-1.0.apk)。
- **Windows**：直接运行 [`LeafWin/Dayleaf.exe`](LeafWin/Dayleaf.exe)，或完整解压 [`releases/Dayleaf-Windows.zip`](releases/Dayleaf-Windows.zip)（保留同级 `assets` 目录）后双击 `Dayleaf.exe` 启动。详细操作见 [`Windows/使用说明.txt`](Windows/使用说明.txt)。

## iCal 订阅与时区说明

- 双端均内置 [Unicode CLDR 47](https://github.com/unicode-org/cldr/blob/release-47/common/supplemental/windowsZones.xml) 离线时区对照表，覆盖常见 IANA 与 Windows 时区 ID（Windows 时区映射到代表性 IANA 区域，极少数历史偏移可能存在差异）。
- 支持 `DAILY` / `WEEKLY` / `MONTHLY` / `YEARLY` 基本重复规则、`EXDATE` 排除及 `RECURRENCE-ID` 单次改期/取消；其中 `BYDAY` 仅在 `FREQ=WEEKLY` 时生效。
- 单条含未知时区、不支持参数或无效 `COUNT` 的日程会自动跳过并在状态中提示；整份订阅解析或网络失败时保留上次缓存。

## 本地构建

在项目根目录使用 PowerShell 执行对应脚本（脚本内含本机工具路径，换机编译前请按实际环境调整）：

- **Android**：运行 `powershell -ExecutionPolicy Bypass -File .\Android\build.ps1`
  - 依赖：JDK、Kotlin 编译器（`kotlinc`）、Android SDK 36 与 Build Tools 36.0.0。
  - 输出位于项目根目录 `daybuild/`；首次构建会生成调试签名（勿将 `.jks` 密钥提交至仓库），覆盖安装需使用原签名。
- **Windows**：运行 `powershell -ExecutionPolicy Bypass -File .\Windows\build.ps1`
  - 依赖：.NET Framework 4.x 64 位 C# 编译器（`csc.exe`）。
  - 输出为 `Windows/Dayleaf.exe`。

## 运行测试

### Android iCal 多时区测试
```powershell
kotlinc Android/src/Ical.kt Android/Tests.kt -jvm-target 1.8 -include-runtime -d "$env:TEMP\Dayleaf-check.jar"
foreach ($zone in 'Asia/Shanghai','Asia/Tokyo','UTC','America/Los_Angeles') {
    java "-Duser.timezone=$zone" -jar "$env:TEMP\Dayleaf-check.jar"
    if ($LASTEXITCODE) { throw "Failed $zone" }
}
```

### Windows 自动化测试
编译后执行以下命令，结果输出在 `Windows/report.txt`（使用临时目录测试数据，期间会短暂显示窗口）：
```powershell
Start-Process -FilePath .\Windows\Dayleaf.exe -ArgumentList '--test' -Wait
```

## 资源与许可

- 内置中文字体为 [小赖字体](https://github.com/lxgw/kose-font) 裁剪精简版（`GB2312` 常用简体字 + 常用标点 + UI 字符，约 2.97 MB，`SIL OFL 1.1`），可自由商用及随软件分发。
- 小赖字体、英文字体 Nunito 及 Unicode CLDR 47 的许可文件分别位于各平台的 `assets/` 目录中（`Xiaolai-OFL.txt`、`Nunito-OFL.txt`、`Unicode-LICENSE.txt`）。
- 仓库不包含任何个人日程或私人订阅链接。
