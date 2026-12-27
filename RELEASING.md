# 构建与发布

[Desktop 工作流](.github/workflows/desktop.yml) 使用 GitHub 托管的 Windows、macOS 和 Linux 运行器。请将本仓库的根目录推送到 GitHub 的 `main` 分支，并在仓库中启用 Actions。工作流使用内置的 `GITHUB_TOKEN`。普通构建只读仓库，发布任务单独请求 `contents: write`。组织策略和标签规则需允许创建对应标签及 Release。

## 选择触发方式

| 触发方式 | 成功后的结果 |
| --- | --- |
| 提交 Pull Request 或推送到 `main` | 构建两端并运行测试，在该次运行的 **Artifacts** 中提供 `windows` 和 `macos` |
| **Actions → Desktop → Run workflow**，保持发布选项未勾选 | 按所选分支的代码构建和测试，可勾选「仅构建 Windows」 |
| **Run workflow** 选择 `main`，只勾选发布选项 | 构建两端并创建正式 Release，缺少标签时自动创建 |
| **Run workflow** 选择 `main`，同时勾选发布和「仅构建 Windows」 | 跳过 macOS 任务，创建只含 Windows EXE 和校验文件的正式 Release |
| 推送与应用版本相同的 `vX.Y.Z` 标签 | 为标签对应的提交创建正式 Release |
| 将仓库变量 `PUBLISH_PREVIEWS` 设为 `true` 后推送到 `main` | 额外发布 `vX.Y.Z-preview.运行编号` 预发布版，保留现有 Latest |

自动预发布默认关闭。只有发布任务需要写权限。所选平台的测试、打包和已启用的签名步骤都通过后，工作流才会使用同一次运行的产物创建 Release。每个版本包含 `NaiWaPointer-Windows.exe` 和 `SHA256SUMS.txt`，双平台版本还包含 `NaiWaPointer-macOS-universal.zip`。用户在 Release 的 **Assets** 区下载即可，无需取源码或打开 Actions。

当 macOS 运行器长时间排队时，可手动选择仅发布 Windows。此选项仍会校验两端版本和共享图集，并使用同一个正式版本号。工作流不会自动为已发布的版本补传 macOS 附件。

## 发布一个正式版本

1. 确认[代码、角色形象、图集和录音](NOTICE.md)的授权覆盖本次分发。源码包、两端客户端和预发布版均含 4 秒原版笑声。工作流使用仓库内的 [shared/audio](shared/audio)，校验录音并随包提供上游许可和署名。
2. 更新 [Info.plist](platforms/macos/Info.plist) 的 `CFBundleShortVersionString`，递增 `CFBundleVersion`。将 [Program.cs](platforms/windows/src/Program.cs) 中两个程序集版本和 [app.manifest](platforms/windows/src/app.manifest) 中的版本同步为 `X.Y.Z.0`。
3. 在仓库根目录运行 `python .github/scripts/prepare.py` 检查版本。合并到 `main` 后等待所选平台构建通过。首次启用工作流时可先手动构建并在对应系统上验证下载件。
4. 使用上表的手动发布，或从目标提交推送标签。以应用版本 `4.1.0` 为例，标签命令如下。

```bash
git tag -a v4.1.0 -m "NaiWaPointer 4.1.0"
git push origin v4.1.0
```

已有标签必须指向本次提交。工作流不会覆盖已发布的版本。若附件上传中断，检查 Releases 中是否留下未发布的草稿，再决定如何恢复。不要移动已发布标签。

## 可选的发行签名

首次配置前，限制 `main` 和 `v*` 的写入权限。使用 **Settings → Secrets and variables → Actions**。开关放在 **Variables**，证书、密码与账号放在 **Secrets**。只在准备发布的构建中读取签名凭据。开启签名后若缺少凭据或签名验证失败，发布会停止。

| 仓库变量 | 需要的仓库密钥 | 工作流执行的操作 |
| --- | --- | --- |
| `WINDOWS_SIGNING=true` | `WINDOWS_PFX_BASE64`、`WINDOWS_PFX_PASSWORD` | 用包含私钥的代码签名 PFX 和 Windows SDK SignTool 签名、加时间戳并验证 |
| `MACOS_SIGNING=true` | `MACOS_P12_BASE64`、`MACOS_P12_PASSWORD`、`APPLE_ID`、`APPLE_TEAM_ID`、`APPLE_APP_PASSWORD` | 在临时钥匙串导入 Developer ID Application 证书和私钥，签名并向 Apple 提交公证，将公证票据附到应用后重新打包 |

两个证书值都使用单行 Base64。Apple 账号密码字段使用 App 专用密码。签名步骤参见 [Windows 脚本](.github/scripts/sign-windows.ps1) 与 [macOS 脚本](.github/scripts/sign-macos.sh)。未配置时 Windows 为未签名程序，macOS 使用临时签名，系统可能拦截首次启动。发布说明会标明实际状态。

## 核对下载

将校验文件与应用放在同一目录。在 Windows PowerShell 运行 `Get-FileHash .\NaiWaPointer-Windows.exe -Algorithm SHA256`，在 Mac 终端运行 `shasum -a 256 NaiWaPointer-macOS-universal.zip`。将结果与 `SHA256SUMS.txt` 中相应的文件核对。
