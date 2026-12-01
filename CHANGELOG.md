# Changelog

All notable changes to this package will be documented in this file.

The format is based on [Keep a Changelog](http://keepachangelog.com/en/1.0.0/)
and this project adheres to [Semantic Versioning](http://semver.org/spec/v2.0.0.html).

## [0.9.0] - 2026-04-14

### Added

- 基础功能，具体参考README文档

## [0.9.1] - 2026-04-16

### Fixed

- 修复Core包更新导致的示例错误

## [0.9.2] - 2026-05-21

### Added

- 添加 接收远程设备输入与信息解析注入

## [0.9.3] - 2026-09-14

### Added

- 新增仓储模拟模块 `WarehouseSimulation`（输送线地图编辑器、离散事件仿真、回放与控制面板等）及 Sample「WarehouseSimulation」
- 并入 ScriptAnimation 模块（Timeline 脚本动画：路网、叉车、堆垛机、机械臂、开箱、缠膜等）
- 新增 Sample「ScriptAnimation」（含 OpenBox / FilmWrapping 子场景）
- `package.json` 声明对 Core、DigitalTwin、Timeline 的依赖
- 添加用于同步 GitCode 的 GitHub Actions 工作流

### Changed

- 整理包内布局：实训相关能力归入 `SimulationPracticum`，远程输入、路网导航、参数化货架等模块目录与程序集对齐
- 优化仓库模拟输送线地图编辑器
- 仓储模拟命名空间与程序集整理（合并拆分过细的 asmdef，统一到 `WarehouseSimulation`）
- 文档目录由 `~document` 调整为 `Documentation~`；补充 ScriptAnimation 模块说明

### Fixed

- 修复布局调整后的程序集引用问题

## [0.9.4] - 2026-11-20

### Added

- 新增 CineShot 运镜模块（Timeline 电影运镜：九种机位、焦点/景深、分镜铺轨）及 Sample「CineDemo」
- 并入 DaTang Frame（数字孪生 UI、窗口、MQTT、WebBrowser 等）及 Sample「Frame Sample」；XCharts 在 Sample 内，ZCalendar 在包内 `Frame/ThirdParty`
- Frame 补充 WMS 工具（数字孪生 UI、实时告警等）与 Core 工具类
- 新增温度可视化模块 `TemperatureVisualization`
- 新增 Sample「RemoteInput」「VectorVisualizer」
- `package.json` 增加对 UGUI 的依赖
- CineShot 镜头配置窗：复制当前/序列尾帧机位，粘贴时按机位反解参数（`ShotPositionFit`）
- Frame 告警回合支持 MQTT 聚合快照（含 AGV 子设备）；货位详情可从物料检索填充，网格坐标 Zero 也可定位

### Changed

- 仓储仿真完善到可运行：货位分配与空间索引、堆垛机运动与货物交接、输送线回放；控制面板改为包内 UI Toolkit
- 仿真 HTML 报告「任务与子任务明细」改为紧凑 JSON + 前端按需渲染，业务数据保留，显著减小单文件体积，并去掉冗余日志
- ScriptAnimation 模块优化；输送线地图编辑窗口优化
- `RotateSampler` 原地旋转不再改位置
- Sample「Frame Sample」目录由 `Samples~/FrameSample` 调整为 `Samples~/Frame Sample`
- Frame 可选模块（WebGL、VLC、Hikvision、ZCalendar、XCharts）拆成独立程序集
- 清理仓储仿真冗余代码与无效配置
- CineShot 编辑预览按片段索引缓存，避免每帧全轨扫描
- CineShot 播放在 LateUpdate 再采样目标，与 Timeline / ScriptAnimation 同帧对齐
- CineShot 叠化时静态、过肩、环绕、推拉、摇臂、轨道的注视点随混合曲线过渡，不再一上来硬切后一条
- CineShot 机位锚点只认跟随（不绑跟随不平移）；轨道取消速度前馈
- Frame MQTT 去掉 `csc.rsp` 程序集引用；设备详情术语表改为展开后再写入

### Fixed

- 修复堆垛机动作、堵路和加工选点问题
- 修复仓储仿真编辑菜单冲突
- 修复 WebGL 目标下 Editor 可编过 WebBrowser；可选模块增加 `defineConstraints`
- CineShot 检查器拖物体时输出适配器能认到同一物体上的虚拟相机；游戏虚拟相机可空
- CineShot 注视与跟随绑同一物体时跟拍颤抖
- Frame 预制体引用丢失（ColorPicker、ZCalendar、SearchTool）
- Frame Standalone WebBrowser：Vuplex `InitialUrl` 按字段写入，初始化完成前改 URL 不再丢失
- Frame 设备详情默认折叠时术语表对象池未初始化导致无法填表
