# 溪边 · StardewFishingHelper

溪边是一款用于《星露谷物语》的 Windows 桌面钓鱼助手。它在本机识别游戏画面中的蓄力条、咬钩提示、鱼和绿条，再根据所选模式显示提示或发送 C 键。无需安装 SMAPI，不读取游戏进程内存，也不改动存档。

**[下载 V0.19.2 测试版（Windows x64）](https://github.com/Otter-star/StardewFishingHelper/releases/download/v0.19.2/Pond-v0.19.2-Windows-x64.zip)** · [所有版本](https://github.com/Otter-star/StardewFishingHelper/releases)

支持手抛第一竿、自动提竿和跟鱼、连续 2 至 99 竿，以及只追鱼、顺带拿箱和主动拿箱三种策略。默认启用卡尔曼滤波估计鱼速。主动拿箱可能丢完美或跑鱼。请在允许使用自动化的环境中使用，联机请先征得其他玩家同意。

## 第一次使用

1. 完整解压测试包到可写目录，运行 `Pond.exe`。版本号显示在标题栏。若下载的是源码，请按下文构建。
2. 使用普通窗口或无边框窗口，保留游戏默认的 C 键使用工具。选好鱼竿，面向水面，手动按住鼠标左键蓄力后松开。游戏保持在前台。
3. 首次建议单竿、只追鱼，观察是否出现“等鱼”、自动提竿和收鱼。选项更改后自动保存在程序旁的 `Pond.settings`，重启后待命。
4. **F8 暂停或恢复**。切出游戏会打断本轮。连钓时请留意体力、时间和背包。疑似获得宝箱后，请手动收取物品再抛竿。

助手通过蓄力位置关联咬钩提示，不识别玩家身份。未支持同机分屏。界面美化、遮挡、独占全屏和非常规缩放都可能影响识别。若漏提竿，可以手动提竿再观察是否接管跟鱼。

## 主动拿箱

下拉框选第三项“主动拿箱”。V0.19.2 会在鱼和箱子能同时放进绿条时向箱子偏移，尽量保持鱼在条内。这样移动不会用掉每竿仅有的一次远箱尝试。鱼冲刺后，助手会根据最近的鱼速、绿条长度、距离和收鱼进度重新判断。轻微波动只扣减已积累的平稳时间，突然变速或丢帧仍会重计。取远箱途中，鱼再次猛冲或收鱼余量不足就会回撤。

默认仍为“只追鱼”。升级时保留程序旁的 `Pond.settings` 即可沿用选择。

## 遇到问题

若始终停在“待命”，切回游戏后先等约两秒。V0.19.1 在全窗口扫描时若连续约 0.65 秒且至少四次取不到画面或只得到黑屏，会停止本轮自动抛竿，改为从屏幕读取游戏窗口所在的可见区域。画面恢复后可重新识别蓄力条，也可以接管已经出现的钓鱼条。

- **兼容待命** 表示正在使用备用方式。请保持游戏窗口完整可见，手动蓄力约一秒并松开，观察是否变为“等鱼”。
- **无画面** 表示备用方式仍未取得有效画面。请切换到普通窗口，确保游戏无遮挡，再切回游戏重试。切出再切回时助手会重新尝试窗口捕获。
- 日志里的 `capture-empty`、`capture-bounds`、`capture-size`、`capture-timeout` 和 `capture-black` 分别表示没收到帧、读取越界、尺寸变化、复制超时和采样处全黑。`desktop-fallback` 表示切换捕获方式，`capture-ready` 表示首次取得非黑画面，末列 1 为窗口、0 为兼容方式。

测试版在程序旁的 `logs` 目录中每次启动生成一份 CSV。游戏在前台时按 **F9** 标记问题，随后切回助手，点右上角的“定位日志”。忘了标记也可以按时间查找。直接转发 [测试说明](docs/QuickStart.txt) 即可指导其他玩家反馈。

- 私下反馈时，请附当次 CSV，并说明期望结果与实际现象。识别异常可附裁剪后的游戏截图。
- 公开反馈请先检查内容，提供必要片段和大约时间即可。请勿上传存档、聊天内容、账户信息或整个程序目录。
- 文件名含启动时间。每行包含相对秒数、事件和四个随事件变化的数值。日志可包含窗口尺寸、游戏界面坐标、选项、按键事件、鱼和绿条位置、宝箱进度及诊断耗时。程序不保存截图，不自动上传日志。
- 从 V0.19.0 起，`start` 后三个数值依次为主版本号、次版本号和修订号。`marker` 的第一个数值是本次启动后的标记编号。`settings` 依次记录宝箱模式、总竿数、连钓和 KF 开关。`seek-start` 表示主动拿箱开始，`return-*` 记录回撤原因。回放可检查决策，无法还原每一帧画面。
- 主动模式下，`box-share` 表示为了同时覆盖鱼和箱子而移动目标，`box-covered` 表示原跟鱼目标已能兼顾。等待原因包括图标不稳定（`box-icon`）、绿条未对齐（`box-bar`）、移动过快（`box-speed`）、等待平稳（`box-calm`）、进度读数不稳（`box-gauge`）、收鱼进度或时间不合适（`box-reserve`）、距离太近无需远行（`box-near`）。`tests/chest-replay.ps1` 加 `-FirstMove` 可在第一次取箱出发或目标偏移超过 1 像素时停止。

## 从源码构建

使用 Windows 64 位、PowerShell 7、.NET Framework 4.x 的 64 位 C# 编译器和 Windows Runtime 元数据。在项目根目录运行下列命令。

```powershell
.\tools\build.ps1 -TestOnly
.\tools\build.ps1
```

| 生成文件 | 用途 |
| --- | --- |
| `Pond.exe` | 自动版，带逐帧诊断、F9 标记和定位日志 |
| `bin/Pond-Auto.exe` | 自动版，不记录诊断 CSV |
| `bin/Pond-Guide.exe` | 只显示操作提示，不发送按键 |

一次只启动一个助手。运行 `tools/package.ps1` 可在 `dist` 生成仅含测试版、快速说明和许可证的压缩包。项目不提供游戏程序或游戏素材。

## 本地验证

```powershell
.\tests\flow.ps1
.\tests\smoke.ps1
.\tests\benchmark.ps1
.\tests\check.ps1 -Game 'C:\Games\Stardew Valley'
```

请将示例安装路径替换为你的游戏目录。`check.ps1` 在内存中读取本机中文界面样本，`flow.ps1` 使用模拟窗口、计时器和按键接收器。`tests/chest-replay.ps1 -Log <CSV路径>` 假定主动模式，只比较首次出发时机。回放结果不代表实机成功率。

## 使用许可

本项目按 [MIT + NO CLAUDE（MITNC-1.0）](LICENSE) 公开源码。许可排除了 Anthropic 及条款中定义的关联方，保留对其抓取、训练和评测等使用的权利限制。再分发时请保留完整许可和署名。该许可不符合 [OSI 开源定义](https://opensource.org/osd) 的第 5 条。具体范围以 [许可原文](https://github.com/the-shop/mitnc/blob/main/versions/MITNC-1.0/LICENSE) 和本仓库 LICENSE 为准。

## 参考

本项目参考了 [StardrewAutoFishing](https://github.com/Lixian-Zhang/StardrewAutoFishing) 和 [stardew_autofish](https://github.com/lovida8254/stardew_autofish) 的识别及运动预测思路。识别和控制逻辑使用 C# 独立实现。项目与游戏开发者及发行商无关联。
