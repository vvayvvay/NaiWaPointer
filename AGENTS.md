# NaiWaPointer 开发指引

本仓库维护奶蛙跟班这一款桌面应用。以本文件所在目录为仓库根目录。单独检出后应能在对应平台离线构建，客户端不需要联网。默认构建内置 `shared/audio/` 中的 4 秒原版笑声、署名和上游许可。待机与滚轮笑声首次使用时都开启，升级保留原设置。

## 按改动定位代码

| 任务 | Windows，位于 `platforms/windows/src/` | macOS，位于 `platforms/macos/Sources/` |
| --- | --- | --- |
| 启动、托盘或菜单栏、偏好 | `Program.cs` | `App.swift` |
| 面板、动作预览 | `Studio.cs` | 菜单在 `App.swift`，暂无动作图鉴 |
| 输入、时序、动作切换 | `Signals.cs`、`Motion.cs` | `App.swift`、`Motion.swift` |
| 图集、透明图层、指尖对齐 | `PoseLibrary.cs`、`Art.cs`、`Desktop.cs` | `Atlas.swift`、`Overlay.swift` |
| 指针恢复 | `PointerMark.cs` | 保留系统指针 |

## 修改约束

- 模型、姿势与图集生成工具位于 [packages/animation](packages/animation/README.md)。修改单个动作时先用 `npm run sample --prefix packages/animation -- Phone` 预览，再用 `npm run bake --prefix packages/animation -- Phone` 更新图集，按需替换动作名。共用模型或相机改动需要完整渲染。
- 修改动画包后运行 `npm test --prefix packages/animation`。按编号同步 `atlas.cjs` 的动作清单和两端的枚举，新增动作应追加在末尾。更新图集时同时提交对应源文件。
- Windows 使用 .NET Framework 4.8 自带的 C# 5 编译器。macOS 使用 Swift 5 模式和 AppKit，最低部署版本 12.0。保留旧设置、启动参数和单实例通信兼容性。
- `shared/poses.bin` 是两端共同的运行时输入。一般的 UI、设置和动作时序修改无需动它。变更动作编号、视角数或帧数时，同步更新两端读取器、动作定义和测试，参见 [图集格式](CONTRIBUTING.md#图集格式)。
- 保持点击穿透、暂停与退出时的指针恢复。测试使用合成输入和隐藏窗口。实机更改系统指针前需取得操作者同意。
- 提交应用代码、运行必需的资源、文档、测试与构建配置。音频只保留 `shared/audio/laugh-full.wav`、校验值和必要声明。排除构建结果、个人数据、其他录音和证书。不要在构建脚本中扫描仓库外的目录来自动引入资源。

## 验证

从仓库根目录运行相关平台的检查。共享行为变更要覆盖两个平台，说明当前环境里未运行的测试。

```powershell
.\platforms\windows\build.ps1
.\platforms\windows\tests\test.ps1
.\platforms\windows\tests\replay.ps1
.\platforms\windows\tests\smoke.ps1
```

```bash
bash platforms/macos/test.sh
bash platforms/macos/package.sh
```

改动版本或流水线时，用 Python 3 运行 `python .github/scripts/prepare.py` 核对版本，并检查 [Desktop 工作流](.github/workflows/desktop.yml)。发布步骤见 [RELEASING.md](RELEASING.md)。完成前用 `git status --short` 和 `git diff --check` 检查范围。只在明确要求发布时创建远端标签或 Release。
