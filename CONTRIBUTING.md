# 开发与测试

从仓库根目录运行脚本。平台代码、测试和工具各自放在 `platforms/windows/` 与 `platforms/macos/`，运行时图集放在 `shared/`。构建产物写入各平台的 `build/`，Git 忽略这些目录。

## 修改动作

[动画贡献指南](packages/animation/README.md) 提供一个可操作的「看手机」示例及新增动作清单。修改姿势或表情时，编辑 [模型源码](packages/animation/model.mjs)，使用 `sample` 预览，再用 `bake` 更新图集。调整播放时机或组合顺序可直接修改两端状态机。

在仓库根目录运行 `npm test --prefix packages/animation` 可核对动作编号、图集结构和指尖数据。此项检查也在 GitHub Actions 中运行。

## 回归测试

### Windows

使用 Windows PowerShell 5.1 或 PowerShell 7 和 .NET Framework 4.8。先构建，再依次运行测试。

```powershell
.\platforms\windows\build.ps1
.\platforms\windows\tests\test.ps1
.\platforms\windows\tests\replay.ps1
.\platforms\windows\tests\smoke.ps1
```

`test.ps1` 覆盖动作、输入和图集读取。`replay.ps1` 回放合成轨迹，便于观察方向切换与步点中断。`smoke.ps1` 引用刚构建的 EXE，校验嵌入的文件，并在隐藏窗口测试面板、指尖位置和偏好设置。[Windows 指南](platforms/windows/README.md) 另列有截图、指针恢复和运行中升级的操作。

### macOS

安装 Xcode 命令行工具后运行以下命令。

```bash
bash platforms/macos/test.sh
bash platforms/macos/package.sh
```

第一步构建 Universal 2 应用，在当前处理器上跑动作、资源与位置测试。第二步打包已验证的应用并重新解压检查。真机还需按 [Mac 实测清单](platforms/macos/README.md#验证) 覆盖多显示器、触控板和睡眠唤醒。

## 图集格式

`shared/poses.bin` 以 ASCII 标记 `NAI2` 和动作数开头。每个动作依次记录视角数、每个视角的帧数和按视角分组的 PNG 序列。每个 PNG 前有字节长度。末尾 `TIP1` 段保存起手式的帧数和每帧的指尖 X、Y 浮点坐标。数值均为 32 位小端格式，PNG 数据无需按字对齐。

| 序号 | Windows 动作 | 视角 × 帧数 | 单次时长 |
| --- | --- | --- | --- |
| 0 | Idle | 5 × 36 | 3.8 秒 |
| 1 | Kungfu | 1 × 27 | 0.9 秒 |
| 2 | Run | 64 × 24 | 基础步频下 14/30 秒 |
| 3 | LaughDown | 1 × 120 | 4 秒 |
| 4 | Love | 1 × 54 | 2.1 秒 |
| 5 | Laugh | 1 × 120 | 4 秒 |
| 6 | Phone | 1 × 46 | 2.7 秒 |
| 7 | Boxing | 1 × 180 | 6 秒 |

这份图集共有 2,263 帧和 27 个指尖位置。修改动作时对照 [Windows 状态机](platforms/windows/src/Motion.cs)、[Windows 读取器](platforms/windows/src/PoseLibrary.cs)、[Mac 状态机](platforms/macos/Sources/Motion.swift) 与 [Mac 读取器](platforms/macos/Sources/Atlas.swift)。待机时两种笑姿共用一条 4 秒时间线，前半仰头，后半低头。组合拳播放一轮后回到静止状态。

## 提交变更

请说明受影响的平台、复现步骤、预期与实际结果、已运行的检查。跨屏问题请补充屏幕排列和缩放比例。分享日志或截图前，遮去个人路径和桌面隐私。代码和图集适用的许可范围见 [NOTICE.md](NOTICE.md)。

推送到 `main` 和提交 Pull Request 都会触发双平台检查。版本更新和手动发布方法见 [发布指南](RELEASING.md)。
