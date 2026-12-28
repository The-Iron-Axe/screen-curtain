# 屏幕遮罩 ScreenCurtain

Windows 屏幕遮罩工具，可通过矩形、多边形、圆形等选区遮挡屏幕的指定区域。

支持独立的颜色、不透明度和边框设置，鼠标穿透，顶点编辑与整体移动，以及坐标导入和导出。程序可最小化到任务栏或关闭到托盘。

聚光灯支持矩形或圆形亮区，可以固定位置或跟随鼠标。在“快捷键”中查看临时聚光操作：按住 Ctrl+Alt+空格显示圆形聚光灯，滚轮调整大小，松开后恢复。

https://github.com/user-attachments/assets/fd9bd409-a4e1-4b6d-8f1e-8fb9ed22a922

## 使用

从 [GitHub Releases](https://github.com/The-Iron-Axe/screen-curtain/releases/latest) 下载单文件 EXE 并运行。程序首次启动会在当前用户的本地应用数据目录解压运行组件，之后复用缓存。无需单独安装 .NET 或 WinUI 运行库。当前发布构建为 Windows x64，尚未在全新 Windows 环境中完成兼容性验证。

## 遮罩吸附与对齐

绘制遮罩、拖动顶点或整体移动时，靠近屏幕边缘、窗口边缘或其他已启用遮罩的边缘和中心线，就会自动吸附。虚线框表示其他遮罩的范围，黄色辅助线表示当前对齐位置。

- 同一行或同一列已有两个遮罩时，可以沿用它们的间距，也可以在中间留出相等的空隙。吸附时会显示间距的像素值。
- 按住 `Alt` 暂时关闭吸附，松开恢复。编辑时用方向键逐像素移动，精确尺寸放置只调整位置。
- 窗口位置以开始框选或编辑时为准。冻结画面和聚光灯的框选保持自由定位。

## 局部画面冻结

在主面板的「冻结画面」菜单中选择「框选冻结」，也可以从托盘菜单启动或按 `Ctrl+Alt+F`。拖出矩形，松开鼠标后，选中的画面会固定在原位置，底下的应用继续运行。框选时可按 `S` 输入尺寸，按 `Esc` 或右键取消。

- 可以同时冻结多处。按 `Ctrl+Alt+U` 解除最近一处，或在主面板、托盘中选择「解除全部冻结」。
- 关闭鼠标穿透时，右键点击冻结画面即可单独解除。开启穿透后，点击会作用于下方正在运行的应用，即使冻结画面没有变化。
- 冻结与普通遮罩开关相互独立，普通遮罩显示在冻结画面上方。冻结图像只保留在内存中，解除或退出时释放，不写入配置或剪贴板。

受系统保护的视频或窗口可能无法截取。冻结画面只能固定当前可见的内容，录屏或分享时请用普通遮罩保护敏感信息。

### 在冻结画面上标注

关闭鼠标穿透时，双击要标注的冻结画面。也可以在控制面板或托盘中选择「标注最近冻结」，此时只暂停当前画面的鼠标穿透。

1. 在浮动工具栏选择颜色和工具。箭头、矩形、画笔可直接拖动绘制。选择「文字」后，先输入内容，再单击画面放置。
2. 单击「撤销」或按 `Ctrl+Z` 撤销最近一笔。每块画面都有独立的撤销记录。
3. 单击「完成」、按 `Esc` 或右键单击画面结束标注，保留已画内容并恢复穿透设置。退出标注后，关闭穿透时右键仍可解除冻结。

标注只保留在内存中，可重新进入继续编辑。解除冻结或退出程序会同时清除画面和标注。

## 选区和设置

配置保存在 `%LOCALAPPDATA%\ScreenCurtain\settings.xml`。当前源码在替换配置时保留上一份配置 `settings.xml.bak`。主文件无法读取时，程序会尝试加载备份。恢复后首次保存会将损坏的原文件另存为 `settings.xml.invalid-` 开头的文件。

两份配置都无法读取时，程序会提示本次修改无法保存。退出程序后，先备份该目录，再用有效的配置文件恢复 `settings.xml`。

## 从源码构建

构建需要 Windows x64、.NET 8 SDK、支持 lzma 的 Python 3.11 或更高版本，以及 Windows 的 .NET Framework 4 x64 编译器。首次构建需要还原 NuGet 依赖。在仓库根目录打开 PowerShell，按需运行下列命令。

| 命令 | 用途 |
| --- | --- |
| `.\build.ps1` | 用 Release 配置编译并打包，输出 `build/ScreenCurtain-build.exe` 和构建信息 `build/build-info.json` |
| `.\test.ps1 -Quick` | 使用 Test 配置检查功能、编号、配置恢复、资源和动态打包，跳过完整单文件压缩 |
| `.\test.ps1` | 重新构建并运行全部检查，包括单文件的首次启动、缓存复用、并发和解压中断恢复 |
| `.\release.ps1` | 构建、校验、测试、备份旧程序和配置，在 `outputs/candidates/` 下生成按版本和校验值区分的 EXE 与 SHA256 文件 |
| `.\release.ps1 -UseExistingBuild` | 复用刚生成的单文件，检查版本、校验值和构建输入时间，再跑完整测试并准备候选版 |

发布脚本只准备本地文件，保留 `outputs/屏幕遮罩.exe`。新候选版通过测试与校验后，脚本清理旧候选包，只保留最新一份。脚本会跳过含额外文件、链接或校验不一致的目录。正式版另存为 `archive/releases/ScreenCurtain-v版本号.exe`。

日常开发无需逐次升版。准备发布时，在 `src/ScreenCurtain.WinUI.csproj` 设置 `Version`，同步更新 `src/app.manifest` 的四段数字版本。候选版本可使用 `X.Y.Z-rc.1`。发布前确认项目版本、Git 标签及 Release 附件名称一致。

测试需要可交互的 Windows 桌面。测试配置、截图和报告写入 `build/lab/`，测试窗口不读写日常选区。完整测试套件只编入 Test 构建，正式包保留启动和缓存验证入口。

## 体积和启动性能

Release 和 Test 使用相同的 .NET 8 部分裁剪配置，保留 WinUI 3、Windows Forms 以及系统文件对话框等功能需要的 COM 支持。新增通过反射读写的配置类型时，在 `src/IO/SettingsStore.cs` 中同步声明序列化需要的成员，并用实际发布包验证读写。排查裁剪问题时，可使用 `dotnet publish src/ScreenCurtain.WinUI.csproj -c Release -p:PublishTrimmed=false -o build/untrimmed` 做对照。

单文件使用 XZ/LZMA2 压缩。首次启动时，启动器尝试用 Windows XPRESS16K 压缩组件缓存。设备不支持时保留普通文件。后续启动使用 Windows CNG 逐文件校验 SHA256，发现损坏后自动重建缓存。没有可见遮罩或聚光灯时，程序暂停窗口层级定时检查。

## 目录与维护

| 目录 | 内容 |
| --- | --- |
| `src/UI` | 主面板、选区卡片、编辑和导入导出窗口 |
| `src/Core`、`src/Spotlight` | 遮罩、形状计算、样式和聚光灯 |
| `src/IO`、`src/Interop` | 配置、坐标格式、Windows 窗口与系统交互 |
| `src/Assets` | 图标。单文件启动器与应用共用此图标和 `src/app.manifest` |
| `tests` | 功能、资源和启动器回归测试 |
| `tools/build`、`tools/launcher` | 构建、压缩配置与启动器模板 |
| `tools/benchmark`、`vendor` | 压缩基准工具、解压组件和许可证 |
| `build`、`outputs`、`archive` | 本地生成文件、交付文件和备份，均由 Git 忽略 |

压缩参数在 `tools/build/compression-profile.json` 中。打包脚本会自动收集发布目录中的组件。更新依赖后，可用 `python tools/benchmark/benchmark_suite.py --smoke` 检查工具链。用 `python tools/build/package_extreme.py --benchmark` 比较实际构建的压缩方案，完整测试需要较多时间和临时空间。
