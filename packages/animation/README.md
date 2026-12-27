# 贡献奶蛙动作

[model.mjs](model.mjs) 用 Three.js 描述角色的形体、关节姿势、表情、相机和动作曲线。[atlas.cjs](atlas.cjs) 中的 `actions` 决定动作编号、视角数和帧数。[bake.cjs](bake.cjs) 在无头 Chrome 中逐帧渲染，再把 PNG 和点击时的指尖坐标写入 [shared/poses.bin](../../shared/poses.bin)。两端直接读取这份图集。

只改触发条件、播放速度或待机顺序时，可直接改 [Windows 状态机](../../platforms/windows/src/Motion.cs) 和 [macOS 状态机](../../platforms/macos/Sources/Motion.swift)，无需重新渲染。

## 试改一个动作

以下命令从仓库根目录运行。准备 Node.js 18 或更新版本、npm 和桌面版 Google Chrome。安装依赖后，模型使用本机文件渲染，无需额外的模型资源或音频。

```sh
npm ci --prefix packages/animation --ignore-scripts
npm run sample --prefix packages/animation -- Phone
```

打开 `packages/animation/build/Phone.png` 查看「看手机」的七个姿势。尝试将 [model.mjs](model.mjs) 的 `pose()` 中 `case 6` 里的 `q.neck=.31*reading` 改为 `q.neck=.44*reading`，再次运行预览命令，观察低头角度。确认后运行以下命令。

```sh
npm run bake --prefix packages/animation -- Phone
npm test --prefix packages/animation
```

这次只重绘 `Phone`。其他动作沿用图集中原有的 PNG，只有重绘 `Kungfu` 才会更新指尖投影。生成脚本先在内存中校验图集，再替换 `shared/poses.bin`。**重新构建客户端**后，才能在应用内看到新动作。请按[回归测试说明](../../CONTRIBUTING.md#回归测试)检查客户端。

## 常用命令

| 在仓库根目录运行 | 结果 |
| --- | --- |
| `npm run sample --prefix packages/animation` | 生成 `build/模型三视图.png` 和 `build/动作分解.png`，不修改图集 |
| `npm run sample --prefix packages/animation -- Boxing` | 只生成 `build/Boxing.png` |
| `npm run bake --prefix packages/animation -- Boxing` | 更新组合拳，保留其他动作 |
| `npm run bake --prefix packages/animation` | 重新生成整份图集，适合改动模型、镜头或光照后使用 |
| `npm test --prefix packages/animation` | 检查脚本、动作顺序、图集读写和无效数据。只需 Node.js 与 npm |
| `npm run preview --prefix packages/animation` | 从现有图集导出 `build/组合拳.webp`，需支持 `libwebp_anim` 的 FFmpeg，也可设置 `FFMPEG` 指向可执行文件 |

可选的动作名区分大小写，见[图集格式表](../../CONTRIBUTING.md#图集格式)。不指定动作时，分解图从上到下依次是奔跑、起手式、绷不住了、看手机、仰头笑、低头笑、捧肚待机和组合拳。红圈标记指尖，便于检查点击位置。

## 添加一个新动作

1. 在 [atlas.cjs](atlas.cjs) 的 `actions` 末尾追加条目，例如 `{name: 'Wave', views: 1, frames: 45, includeEnd: true}`。现有编号和名称要保留。一次性动作可用 `includeEnd` 采到最后一个姿势，循环动作通常省略它，避免首尾重复。
2. 在 [model.mjs](model.mjs) 的 `pose(a,t,angle)` 中实现新编号的分支。时间 `t` 在 0 到 1 之间。简单动作可参考 `case 6` 的抬手和转头，连续发力可参考 `boxingKeys` 与 `combination()`。用 `sample` 检查构图、脚底和动作衔接。
3. 按相同顺序追加 Windows 的 `Act` 和 macOS 的 `Action`。同步 Windows 的 `Pose.Length`、`Labels`、`Samples`，macOS 的 `seconds` 和 [Atlas.swift](../../platforms/macos/Sources/Atlas.swift) 中的 `expectedSteps`、`expectedViews`。给新动作安排触发条件。若是待机动作，同步两端的随机选择、是否接笑声以及被鼠标操作打断时的行为。
4. 在 Windows [Studio.cs](../../platforms/windows/src/Studio.cs) 的 `slots` 和 `hints` 加入缩略图和提示，检查悬停框与键盘切换。更新 [MotionTest.cs](../../platforms/windows/tests/MotionTest.cs)、[ArtTest.cs](../../platforms/windows/tests/ArtTest.cs)、[Smoke.cs](../../platforms/windows/tests/Smoke.cs) 和 [Mac 动作测试](../../platforms/macos/Tests/main.swift)。
5. 渲染新动作并运行测试。一次追加多个动作时请完整渲染。提交模型与动作代码、更新后的图集、客户端和测试变更。在 PR 中附上预览和验证结果。预览文件及 `node_modules/` 留在本地。

程序代码和角色形象的许可范围见 [NOTICE.md](../../NOTICE.md)。
