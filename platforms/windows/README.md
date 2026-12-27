# 奶蛙跟班 · Windows

在 Windows 10 或 11 上双击 `NaiWaPointer-Windows.exe`。程序使用 .NET Framework 4.8，图标、动画和[许可](../../LICENSE.md)均已嵌入单文件。首次运行打开控制面板，关闭窗口或按 Esc 收进托盘。

## 操作与恢复

- 左键单击托盘图标打开控制面板。在「动作图鉴」中单击缩略图预览动作，用方向键切换，按空格键重播。
- 「待机笑声」和「滚轮笑声」首次使用时都开启，可在控制面板或托盘菜单分别开关。手动点选仰头笑或低头笑可试听滚轮笑声。选中「看手机」或「绷不住了」后，等动作进入大笑即可试听待机笑声。自动轮播不会出声。
- 默认隐藏系统箭头。打开「定位点」可看见鼠标落点。按 **Ctrl + Alt + F9** 暂停或恢复，快捷键被占用时可用托盘菜单。
- 退出时在托盘菜单选择「退出并恢复光标」。若异常退出后仍看不到系统箭头，在程序所在目录运行 `.\NaiWaPointer-Windows.exe --restore`。
- 启动参数 `--tray` 只显示托盘图标，`--paused` 以暂停状态启动，`--exit` 请求当前实例退出。

偏好设置保存在 `%LOCALAPPDATA%\NaiWaPointer\NaiWaPointer.ini`。从改名前的版本升级时，请先从托盘退出旧版。要沿用设置，请在首次启动新版前将旧版的 INI 文件复制到这个位置，文件名改为 `NaiWaPointer.ini`。

## 构建与验证

在仓库根目录用 Windows PowerShell 5.1 或 PowerShell 7 运行以下命令。构建使用系统的 C# 编译器，无需下载依赖。

```powershell
.\platforms\windows\build.ps1
.\platforms\windows\tests\test.ps1
.\platforms\windows\tests\replay.ps1
.\platforms\windows\tests\smoke.ps1
```

程序生成在 `platforms/windows/build/NaiWaPointer-Windows.exe`。若旧程序仍在运行，可给构建和 smoke 两条命令都加上 `-StageUpgrade`，生成并测试 `NaiWaPointer-Windows.pending.exe`。

- `test.ps1` 检查动作、输入、图集帧和缓存。`replay.ps1` 用合成数据检查移动方向和步点。
- `smoke.ps1` 直接引用构建出的 EXE，核对资源并在隐藏窗口测试指尖、面板和声音选项。加 `-Screenshots` 将面板截图写入 `build/`。运行这些测试不会启动桌面光标。
- 如需实测隐藏箭头，请手动启动程序并开启「隐藏箭头」，运行 `.\platforms\windows\tests\verify-pointer.ps1 -RequireHidden`，随后从托盘退出并确认指针恢复。

默认构建会校验 [4 秒原版笑声](../../shared/audio/laugh-full.wav)，将录音、上游许可和署名嵌入 EXE。文件缺失或录音校验失败会停止构建。仅在本地试音时，可将环境变量 `NAIWAPOINTER_AUDIO_DIR` 设为另一个包含 `laugh-full.wav`、`LICENCE` 和 `laugh-source.txt` 的目录。构建与 smoke 需使用相同设置，清除变量后重新构建即可恢复仓库原声。
