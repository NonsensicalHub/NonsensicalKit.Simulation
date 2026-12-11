# CineShot — Agent 约束

> 常驻、要短。不要整份读 `Docs/变更记录.md`。桌面方案原稿不是实现真相。给人看的用法：`Docs/使用说明.md`。

最后维护：2026-12-11（不改 CinemachineTrack 绑定）

Timeline 电影运镜：片段引用 `ShotAsset`，求解机位后写入一台 Cinemachine 输出虚拟相机。镜头之间的叠化由 Mixer 做；与其它虚拟相机的混合交给 Brain。只开关运镜 `enabled`，不改 Priority，不切游戏相机。

改 `CineShot/**` 或 `Assets/NonsensicalSamples/NonsensicalKit.Simulation/CineDemo/**` 时走这套文档。流程见 skill `dev-trace`。

## 先读哪篇（只读本次相关）

| 这次改什么 | 读 |
|---|---|
| 程序集 / 文件布局 | `Docs/当前/架构.md` |
| 每帧时序 / 混轨 / 预览同步 | `Docs/当前/管线.md` |
| 机位 / 样条 / 转场 / 焦点 / 播放器 | `Docs/当前/运行时.md` |
| 检查器 / 窗口 / gizmo / 演示 | `Docs/当前/编辑器.md` |
| 为什么曾经这样改 | `Docs/变更记录.md` 按标题搜，或 `Docs/决策/` |
| 字段含义、操作步骤 | `Docs/使用说明.md` |

## 不变量（不要改回去）

- **C# 9 only**：不用 file-scoped namespace、record、global using、`new()` 目标类型推断以外的新语法。目标兼容 Unity 2021.3 / CM 2.8。
- Editor 里 `FindObjectsByType` / `FindFirstObjectByType` 必须包 `#if UNITY_2023_1_OR_NEWER`，否则用 `FindObjectsOfType` / `FindObjectOfType`。
- Cinemachine 只允许出现在 `Runtime/Output` 和 `Runtime/Compat`（`CM_V3_OR_NEWER` / `CM_2_8_OR_NEWER`）。URP 只允许 `Runtime/Output.URP`。Unity Splines 只允许 Editor 且 `#if CINE_SPLINES`；运行时 Evaluate 禁止引用；仿真包不硬依赖 `com.unity.splines`。
- **禁止** `CinemachineBrain.ManualUpdate`。编辑预览 `PushGameCamera` 只摆 `Camera.main`，不是游戏相机槽。
- Core 不认识 Cinemachine / URP：输出后端启动时注册到 `CineOutputFactory`。`CreateFromComponent` 必须在同一物体上找虚拟相机，不能只 `as`。Player 注册必须挂 `AfterAssembliesLoaded` / `BeforeSceneLoad`，不能只靠 `SubsystemRegistration` 或 Editor `InitializeOnLoad`。Output 必须 `[assembly: AlwaysLinkAssembly]`，`RuntimeInitialize` 必须 **public**。反射只能在程序集已经进包时补调 `Register`。
- Mixer 只收集输入；播放模式在 `CineShotRig.LateUpdate`（order 80）再采样、求解、提交。见 `Docs/当前/管线.md`、`Docs/决策/001-混轨晚于目标采样.md`。
- `SolverMath.Anchor` 只认跟随，不回退注视。目标采样按 (实例, 偏移) 分槽，不要改回共用一个槽。
- 焦点嵌在 `ShotAsset` / `ShotOverride`，没有独立焦点资产。`DofMode.Off` ≠ 焦点模式「无」。
- `CinePlayer.Play(shot, t)` 总是从 t 开始并丢弃续播点；续播只走 `Resume`。`CineShotPlayer` 不因 `Play` 重建状态机。
- **只控制运镜输出虚拟相机**。没有游戏相机槽，不切游戏相机。`SetControlling` 只开关 `enabled`，**禁止改 Priority**。与其它虚拟相机的混合交给 Brain Default Blend；镜头之间的 `ShotBlend` 仍由 Mixer 做。见 `Docs/决策/005-运镜优先级交给Cinemachine.md`、`006-只保留运镜相机.md`。
- `Interrupt` 暂停导演并关运镜；`Release` 不暂停只关运镜；`Resume` 再启用（打断回打断点，交还跟播放头）。**禁止**改导演上的 `CinemachineTrack` 绑定，禁止为此 `RebuildGraph`。多导演只听 `played/paused/stopped` 和切 `ActiveDirector`。见 `Docs/决策/007-不改CinemachineTrack绑定.md`。
- Player 听绑定本 Rig 的 `played/paused/stopped`。`Pause` 只在播放头仍落在 CineShot 片段上时定格。`Stop` / 播完（含 Hold 片尾 `paused`）/ 片段已结束 / 隐藏：立刻关运镜。不自动停其它导演。Mixer 只让 `Rig.ActiveDirector` 写机位。见 `Docs/决策/002`～`004`。
- 改播放语义必须同步 Scene 预览。退出 Timeline 预览必须 `SetControlling(false)`。Scene GUI 禁止每帧 `QueuePlayerLoopUpdate` / `ApplyPreview`。
- 操作 Unity 只用 MCP 的 `unity_*`。未要求不 commit；临时文件同轮删除。

### 已删除，不要加回来

- 2026-11-13 收尾：`IFocusProvider`、`PoseAccumulator`、`CineFrameProbe`、`ShotThumbnailBaker`、能力报告写盘、`CineCapabilities` 的 Impulse/CM 轨道/Brain/镜头写入位、`ICameraOutput` 多余成员与 `m_FallbackCamera`、`ISolver`/`SolveGeneric`、`CineTargetTag`/`CineBrainPreview` 等。见变更记录「模块收尾验收」。
- 游戏相机槽：`m_GameVcam`、`SetGameVcam`、`BeginHandoffBlend` / `BlendToGameCamera` / `BlendToSolvedPose`、演示 HUD 1/2/3。见 `Docs/决策/006-只保留运镜相机.md`。
- 解绑官方相机轨：`UnbindCameraTracks` / `RestoreCameraTracks` / `RestoreTimelineCameraTracks` / `SetCinemachineTracksDriving` / `RebuildGraphPreserveTime`。见 `Docs/决策/007-不改CinemachineTrack绑定.md`。

## 本轮收工

1. 就地改 `Docs/当前/` 对应篇，不要把新行为只写进变更记录
2. `Docs/变更记录.md` **顶部追加**本日要点（只追加，不改写旧条）
3. 贵、不能撤销的决策 → `Docs/决策/` 新开一篇，并在「不变量」加一行
4. 改了求解/混合/焦点/播放器：跑 EditMode（`NonsensicalKit.CineShot.Tests.EditMode`）；动了播放器再跑 PlayMode
5. 字段或操作变了才改 `Docs/使用说明.md`
6. `unity_get_compilation_errors` 为 0；删掉本轮临时文件

未按上面更新文档不算完成。
