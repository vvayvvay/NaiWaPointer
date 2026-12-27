# 奶蛙跟班 · macOS

奶蛙跟班运行在 macOS 12 及以上系统的菜单栏中。Apple 芯片和 Intel Mac 使用同一份压缩包。

1. 打开 [Releases](https://github.com/vvayvvay/NaiWaPointer/releases)，选择提供 `NaiWaPointer-macOS-universal.zip` 的版本。若还没有 Mac 附件，可按下文在本机编译。
2. 下载 ZIP 和同版本的 `SHA256SUMS.txt`。在下载目录打开终端，运行 `shasum -a 256 NaiWaPointer-macOS-universal.zip`，对照校验文件中 ZIP 对应的那一行。若不同，请勿运行。
3. 解压 ZIP，把 `NaiWaPointer.app` 拖进「应用程序」再双击。奶蛙图标会出现在屏幕顶部菜单栏。

校验值只能用来核对文件内容。临时签名无法证明开发者身份，未经 Apple 公证的应用可能被系统拦截。请先核实发布来源和该版本的签名状态，参阅 [Apple 关于安全打开 App 的说明](https://support.apple.com/zh-cn/102445)。

## 本机构建

在 Mac 上安装 Xcode 命令行工具。若终端里运行 `xcrun --find swiftc` 找不到编译器，请先执行 `xcode-select --install`。在仓库根目录运行以下命令。

```bash
bash platforms/macos/test.sh
open platforms/macos/build/NaiWaPointer.app
```

只构建时运行 `bash platforms/macos/build.sh`。脚本从 [共享图集](../../shared/poses.bin) 读取动画和指尖坐标，分别编译 arm64 和 x86_64，再合并成 Universal 2 应用。本地构建使用临时签名。重新构建前请从菜单栏退出旧版。

运行 `bash platforms/macos/package.sh` 可把已测试的应用打包到 `platforms/macos/build/NaiWaPointer-macOS-universal.zip`。该脚本保留现有签名，解压后检查可执行权限、两种架构、签名完整性和 `Contents/Resources` 内的[许可证](../../LICENSE.md)与[声明](../../NOTICE.md)。

## 操作

单击菜单栏里的奶蛙图标即可暂停、继续、退出，或调整大小和待机时间。默认大小 60 点，静置 8 秒开始待机。偏好使用 macOS 的 UserDefaults 保存在本机，标识为 `app.naiwapointer.desktop`。从改名前的版本升级时，需先退出旧版，再在新版菜单栏重新设置偏好。

待机时，奶蛙会从「绷不住了」「看手机」「组合拳」中等概率选一个动作。前两种会接上仰头笑和低头笑，各 2 秒。组合拳持续 6 秒，打完直接收势，全程无声。每轮结束后歇 3.8 秒。静止满 30 秒后，下一轮开始只选看手机。

奶蛙跟在系统指针旁边，保留 macOS 原来的箭头、文本光标和窗口缩放光标。透明窗口允许点击穿透。应用读取指针位置、鼠标按键和滚轮信息，不监听键盘，不写入移动轨迹，不连接网络。可参阅 [Apple 的事件监听说明](https://developer.apple.com/library/archive/documentation/Cocoa/Conceptual/EventOverview/MonitoringEvents/MonitoringEvents.html)。

首次使用时，「待机笑声」与「滚轮笑声」都开启，可在菜单栏中分别开关。关闭两项即可静音，动画照常播放。macOS 版暂未移植 Windows 的动作图鉴。

## 验证

`test.sh` 构建应用并检查两种架构和签名，随后在当前 Mac 上读取打包后的全部帧，验证指尖投影、移动方向、按住和拖动、滚轮换向、三套待机动画及其声音触发时机。测试还会解码笑声并检查时长与偏好，不会启动桌面图层或播放声音。

默认构建会校验 [4 秒原版笑声](../../shared/audio/laugh-full.wav)。打包后会核对录音、署名和上游许可。仅在本地试音时，可将 `NAIWAPOINTER_AUDIO_DIR` 指向另一个含 4 秒 `laugh-full.wav`、`laugh-source.txt` 和 `LICENCE` 的目录。测试与打包需使用相同设置。

在 Mac 上首次试用时，建议再逐项检查以下行为。

| 操作 | 预期 |
| --- | --- |
| 在不同屏幕上移动，沿对角线快速折返 | 奶蛙跟随指针转身，在 Retina 和非 Retina 屏幕间保持合适大小 |
| 单击、双击、按住左键，再拖动文件 | 指尖对准按下点，按住时保持亮掌，拖动时奔跑，文件能正常拖放 |
| 靠近右边缘和底边点击 | 右边缘会换向，底部可能裁去部分身体，实际点击位置保持不变 |
| 在浏览器中向上、向下滚动或使用触控板 | 按系统滚动方向仰头笑、低头笑，换向时动画连续 |
| 把待机时间设为 4 秒，静置 40 秒 | 前几轮随机绷不住、看手机或打组合拳。静置满 30 秒后，新一轮只选看手机 |
| 等奶蛙打出组合拳 | 180 帧动作顺序播放一次，全程无声。移动、按下鼠标或滚动可随时打断 |
| 首次运行时检查两种笑声，分别关闭后重启，再重新开启 | 两项默认开启，开关独立保存。关闭声音不影响动作，移动鼠标会打断待机和对应笑声 |
| 切换桌面、进入全屏、睡眠后唤醒，再暂停和退出 | 图层不抢焦点，恢复后正常跟随，暂停和退出时图层消失 |

若有异常，记录 macOS 版本、芯片型号、触控板或鼠标类型、是否使用外接显示器和具体复现步骤即可。分享日志前请遮掉用户名、私人目录和桌面内容。
