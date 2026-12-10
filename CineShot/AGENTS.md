# CineShot — Agent 约束

> 常驻、要短。不要整份读 `Docs/变更记录.md`。桌面方案原稿不是实现真相。给人看的用法：`Docs/使用说明.md`。

最后维护：2026-12-10（WebGL Output 程序集 AlwaysLink）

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
- **禁止** `CinemachineBrain.ManualUpdate`。编辑预览靠 `PushGameCamera` 直接摆 `Camera.main`。
- Core 不认识 Cinemachine / URP：输出后端启动时注册到 `CineOutputFactory`。`AdapterCameraOutput.CreateFromComponent` 必须在同一物体上找虚拟相机，不能只 `as`。Player（含 WebGL）注册必须挂 `AfterAssembliesLoaded` / `BeforeSceneLoad`，不能只靠 `SubsystemRegistration` 或 Editor `InitializeOnLoad`。Output 程序集必须 `[assembly: AlwaysLinkAssembly]`，`RuntimeInitialize` 必须是 **public**（WebGL 默认 Low 裁剪只保 public 成员）。反射只能在程序集已经进包时补调 `Register`，不能把被裁掉的程序集变回来。
- Mixer 只收集输入；播放模式在 `CineShotRig.LateUpdate`（order 80）再采样、求解、提交。细节与测试锁在 `Docs/当前/管线.md`、`Docs/决策/001-混轨晚于目标采样.md`。
- `SolverMath.Anchor` 只认跟随，不回退注视。目标采样按 (实例, 偏移) 分槽，不要改回共用一个槽。
- 焦点嵌在 `ShotAsset` / `ShotOverride`，没有独立焦点资产。`DofMode.Off` ≠ 焦点模式「无」。
- `CinePlayer.Play(shot, t)` 总是从 t 开始并丢弃续播点；续播只走 `Resume`。`CineShotPlayer` 不因 `Play` 重建状态机。
- `Interrupt` 暂停导演并记住时间；`Release` 不暂停，画面交还游戏相机。`Resume` 从游戏相机混回运镜（打断回到打断点，交还混到当前播放头），不要闪现。交还时按类型名解绑导演上的 `CinemachineTrack`（不 mute 资产），Core 不引用 Cinemachine。
- `CineShotPlayer` 听绑定本 Rig 的 `PlayableDirector.played/paused/stopped`。业务可用 `director.Play()` 开播。`Pause` 定格运镜最后一帧。`Stop` / 播完 / 导演或播放器被隐藏：立刻关掉运镜虚拟相机（恢复空闲优先级），不混到游戏相机，避免运镜和游戏相机压住场景里其它相机。从游戏相机再 `Play` 要混入。不自动 Pause/Stop 其它导演。Mixer 只让 `Rig.ActiveDirector` 写机位。
- 改播放语义必须同步 Scene 预览。Scene GUI 禁止每帧 `QueuePlayerLoopUpdate` / `ApplyPreview`。
- 操作 Unity 只用 MCP 的 `unity_*`。未要求不 commit；临时截图/日志同轮删除。

### 已删除，不要加回来

`IFocusProvider`、`PoseAccumulator`、`CineFrameProbe`、`ShotThumbnailBaker`、能力报告写盘、`CineCapabilities` 的 Impulse/CM 轨道/Brain/镜头写入位、`Tools/Cine/校验镜头引用` 与「重建缩略图」、`ICameraOutput` 多余成员与 `m_FallbackCamera`、`IFocusOutputFactory` / `IFocusOutput.IsValid` / `FocusState.Velocity/Pulling`、`TargetBinding.mode/damping`、`FocusSettings.focusLayerMask`、`ShotOverride.tags`、`ISolver`/`SolveGeneric`/`ShotContext.DeltaTime`/`ShotAsset.ApplyResolvedOptics`/`CinePlayer.AlignBeforeResume`、镜头库网格与分镜「批量时长 2.5 秒」、`CineTargetTag`/`CineBrainPreview`/CM2 worktree、全时间轴所有片段 gizmos。原因见历史 `Docs/变更记录.md`「2026-11-13 模块收尾验收」。

## 本轮收工

1. 就地改 `Docs/当前/` 对应篇，不要把新行为只写进变更记录
2. `Docs/变更记录.md` **顶部追加**本日要点（只追加，不改写旧条）
3. 贵、不能撤销的决策 → `Docs/决策/` 新开一篇，并在「不变量」加一行
4. 改了求解/混合/焦点/播放器：跑 EditMode（`NonsensicalKit.CineShot.Tests.EditMode`）；动了播放器再跑 PlayMode
5. 字段或操作变了才改 `Docs/使用说明.md`
6. `unity_get_compilation_errors` 为 0；删掉本轮临时文件

未按上面更新文档不算完成。
