<p align="center">
  <img src="docs/images/naiwapointer.png" width="104" height="104" alt="奶蛙跟班图标">
</p>

<h1 align="center">奶蛙跟班 · NaiWaPointer</h1>

<p align="center">
  <strong>鼠标一动，奶蛙就跑。滚轮一转，它就笑。</strong><br>
  适用于 Windows 和 macOS，完全离线运行。
</p>

<p align="center">
  <a href="https://github.com/vvayvvay/NaiWaPointer/releases/latest/download/NaiWaPointer-Windows.exe"><strong>下载 Windows 版（免安装）</strong></a> ·
  <a href="#下载与启动">下载与启动</a> ·
  <a href="#常用操作">使用</a> ·
  <a href="#从源码构建">构建</a> ·
  <a href="#参与贡献">贡献</a> ·
  <a href="#灵感与致谢">致谢</a> ·
  <a href="#非商业许可">非商业许可</a>
</p>

<p align="center">
  <img src="docs/images/cursor-demo.gif" width="760" alt="奶蛙跟着鼠标跑，用指尖点亮爱心。滚轮向上时仰头笑，向下时低头笑。"><br>
  <sub>Windows 版放大演示（已关闭「隐藏箭头」）</sub>
</p>

<p align="center">
  <strong>Inspired by</strong> <a href="https://www.catcursor.space/">Cat Cursor</a> · 感谢 <a href="https://x.com/bitan_builds">Bitan</a><br>
  <strong>原版笑声</strong> 来自《<a href="https://github.com/yugh6/Naiwa">奶蛙桌宠</a>》· 感谢 <a href="https://github.com/yugh6">yugh6</a>
</p>

## 下载与启动

- **[Windows 10 / 11](platforms/windows/README.md)**（.NET Framework 4.8）<br>
  [下载 NaiWaPointer-Windows.exe](https://github.com/vvayvvay/NaiWaPointer/releases/latest/download/NaiWaPointer-Windows.exe)，双击运行，无需安装。首次启动会自动打开控制面板。
- **[macOS 12 及以上](platforms/macos/README.md)**（Apple 芯片或 Intel）<br>
  [下载 NaiWaPointer-macOS-universal.zip](https://github.com/vvayvvay/NaiWaPointer/releases/latest/download/NaiWaPointer-macOS-universal.zip)，解压后将 `NaiWaPointer.app` 拖进「应用程序」并双击打开。

若系统拦截启动，请先确认下载来源，查看 [Releases](https://github.com/vvayvvay/NaiWaPointer/releases) 中的签名和公证状态，并用同版本的 `SHA256SUMS.txt` [核对文件](RELEASING.md#核对下载)。

## 常用操作

| 鼠标操作 | 奶蛙的反应 |
| --- | --- |
| 移动 | 跟着鼠标跑，能朝 64 个方向转身。拖动文件时也会跟随。 |
| 点击 | 指尖对准点击位置。按住左键不动，它就保持起手式。 |
| 滚动 | 向上滚，奶蛙仰头笑。向下滚，它就低头笑。 |
| 待机 | 默认静止 8 秒后，奶蛙会看手机、憋笑或打组合拳。 |

移动鼠标就能打断待机动作。奶蛙不会挡住点击或拖放。客户端只在本机处理鼠标事件，不记录键盘内容或鼠标轨迹。

### 设置与快捷键

单击 Windows 托盘或 macOS 菜单栏中的奶蛙图标，即可调整大小、待机时间和声音。

<p align="center">
  <img src="docs/images/windows-panel.png" width="600" alt="Windows 控制面板，展示奶蛙奔跑、八个动作缩略图和两项笑声开关"><br>
  <sub>Windows 版控制面板与动作图鉴</sub>
</p>

- **静音**　「待机笑声」和「滚轮笑声」默认开启，可以单独关闭。关闭两项即可静音，动画照常播放。
- **预览动作**　Windows 版的「动作图鉴」收录了八个动作。单击缩略图预览，用方向键切换，按 <kbd>空格</kbd> 重播。
- **Windows**　按 <kbd>Ctrl</kbd> + <kbd>Alt</kbd> + <kbd>F9</kbd> 暂停或继续。关闭面板会收进托盘。要退出，请右键单击托盘图标，选择「退出并恢复光标」。
- **macOS**　奶蛙跟在系统指针旁边。单击菜单栏中的奶蛙图标，可暂停、继续或退出。

<details>
<summary>Windows 上如何恢复系统箭头？</summary>

Windows 版默认隐藏系统箭头。要让箭头和奶蛙一起显示，关闭控制面板中的「隐藏箭头」。只想标出点击位置时，可以开启「定位点」。

若程序异常退出后箭头仍未恢复，在程序所在目录打开 PowerShell，运行以下命令。

```powershell
.\NaiWaPointer-Windows.exe --restore
```

</details>

<details>
<summary>设置保存在哪里？</summary>

Windows 将设置写入 `%LOCALAPPDATA%\NaiWaPointer\NaiWaPointer.ini`，macOS 使用 `app.naiwapointer.desktop` 的 UserDefaults。

从改名前的版本升级时，请先退出旧版。Windows 用户可[复制旧版设置文件](platforms/windows/README.md#操作与恢复)，macOS 用户需在菜单栏重新设置偏好。

</details>

## 从源码构建

仓库已包含[动画图集](shared/poses.bin)和[原版笑声](shared/audio)，构建客户端无需安装 Node.js 或 Chrome。以下命令均在仓库根目录执行。

**Windows（PowerShell）**　构建脚本使用 .NET Framework 4.8 自带的 C# 编译器。

```powershell
.\platforms\windows\build.ps1
.\platforms\windows\build\NaiWaPointer-Windows.exe
```

**macOS（终端）**　请先安装 Xcode 命令行工具。

```bash
bash platforms/macos/build.sh
open platforms/macos/build/NaiWaPointer.app
```

## 参与贡献

- **反馈问题**　请附上系统版本、复现步骤、预期和实际表现。跨屏问题请补充显示器排列和缩放比例。
- **设计动作**　跟着[动画贡献指南](packages/animation/README.md)调整「看手机」的低头角度，预览满意后只需重新渲染这一个动作。
- **开发客户端**　[贡献指南](CONTRIBUTING.md)介绍了两端的代码入口、图集格式和回归测试。[发布指南](RELEASING.md)介绍了打包、签名和发布流程。

## 灵感与致谢

**交互灵感**　感谢 [Bitan](https://x.com/bitan_builds) 创作的 [Cat Cursor](https://www.catcursor.space/)。奶蛙跟随鼠标、响应点击和滚动的方式都受它启发。转动滚轮时，小猫会打个滚，奶蛙则会捧腹大笑。本项目独立实现了客户端、三维模型和动作。

**原版笑声**　感谢 [yugh6（握石竹）](https://github.com/yugh6) 制作的《[奶蛙桌宠](https://github.com/yugh6/Naiwa)》。待机和滚轮共用的 [4 秒笑声](shared/audio/laugh-full.wav)节选自该项目的 `原版笑声.wav`。据作者介绍，录音提取自原视频。详见[笑声来源](shared/audio/laugh-source.txt)和[上游许可](shared/audio/LICENCE)。

## 非商业许可

客户端、建模与动作代码、测试和构建脚本采用 [PolyForm Noncommercial 1.0.0](LICENSE.md)。可按许可条款进行非商业使用、修改和分发。商业用途需另获授权。

代码许可不涵盖录音、奶蛙角色形象、动画图集和图标。使用或分发这些素材前，请先核实授权范围，详见 [NOTICE.md](NOTICE.md)。

按[奶蛙桌宠的版权与转载声明](https://github.com/yugh6/Naiwa#版权与转载声明)，分享时请注明作者和原项目地址。用于短视频公开发布前，请先取得上游作者许可。
