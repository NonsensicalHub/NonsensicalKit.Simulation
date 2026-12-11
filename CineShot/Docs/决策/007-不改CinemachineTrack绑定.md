# 007 — 不改 CinemachineTrack 绑定

## 状态

Accepted

## 日期

2026-12-11

## 上下文

`Interrupt` / `Release` / 隐藏时，`CinePlayer` 曾按类型名解绑当前导演上的 `CinemachineTrack`（`SetGenericBinding(track, null)` 再 `RebuildGraph`），`Play` / `Resume` / `Stop` 再绑回。这是为了官方渲染相机轨不占 Brain。

多条导演共用一个 Rig 时，只记一台 `m_UnboundDirector`：后 Play 的那条成为 `ActiveDirector`，解绑/绑回会落到错误的导演上，把 Brain 轨道配置改掉。

## 决策

- CineShot **不读不写** 导演上的 `CinemachineTrack` 绑定，不为它 `RebuildGraph`。
- 关掉运镜只 `SetControlling(false)`。官方相机轨是否占 Brain，由 Timeline 资产和场景绑定决定。
- 多导演：只订阅绑定本 Rig 的 `played/paused/stopped`，后 Play 的成为 `Rig.ActiveDirector`。不要 Pause/Stop 其它导演，也不要动它们的轨道绑定。

## 后果

- 006「解绑 CinemachineTrack 仍保留」作废。
- `link.xml` 不再为按类型名解绑而保住 `CinemachineTrack`。
- 同一 Timeline 上若仍挂官方相机轨，关掉运镜后那条轨可能继续写 Brain；不要在模块里解绑来规避。
