# 005 — 不改运镜相机优先级，交权混合交给 Cinemachine

## 状态

Accepted（「从游戏相机 Play」用语已被 006 取代。不改 Priority、交权交给 Brain 仍有效）

## 日期

2026-12-11

## 上下文

`AdapterCameraOutput.SetControlling` 曾在启用时把输出虚拟相机优先级改成 100、关掉时改回空闲值，并在输出相机上插值到游戏相机位姿。这会覆盖场景里填的 Priority，也绕开 CinemachineBrain 的 Default Blend。

## 决策

- 输出虚拟相机的 Cinemachine Priority **只由场景/预制体上的组件决定**，CineShot 运行时不读不写。
- `SetControlling` 只开关 `enabled`。启用后 Brain 按各活相机优先级和 Default Blend 接管；禁用后同样由 Brain 混到下一台活相机。
- `Interrupt` / `Release` / `Resume` / 从游戏相机 `Play` 不再在输出相机上做位姿交权插值（`BeginHandoffBlend` / `BlendToGameCamera` / `BlendToSolvedPose` 不再走这条路径）。镜头与镜头之间的 `ShotBlend` 仍由 CineShot Mixer 自己做。

## 后果

- 运镜要压过游戏相机，须在 Cinemachine 组件上把运镜相机优先级设得更高，不要指望模块改成 100。
- 交权快慢跟 Brain 的 Default Blend / Custom Blends，不跟 `Interrupt(blend)` 的秒数。
- 002/003 里「启用时优先级 100」作废。
