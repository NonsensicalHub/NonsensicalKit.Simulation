# 温度场可视化（Temperature Visualization）

立体仓库温度场可视化：离散传感器 → IDW 插值 → 3D 温度场 → 体积云图 / 切片 / 等温面渲染。

## 快速开始（Demo）

演示场景与 Demo 脚本在 `Assets/NonsensicalSamples/NonsensicalKit.Simulation/TemperatureVisualization/`。

1. 打开 `温度可视化.unity`。
2. 选中场景中的搭建物体，在 **`TemperatureVisualizationDemoSetup`** 上用 Inspector 按钮生成核心组件和 Demo UI。
3. 运行 Play：**默认模式为 Volume（整个立方体云图）**，切片默认关闭。
4. 右键拖动旋转视角，滚轮缩放；切片位置用 UI 滑块调节。

## 目录结构

```
TemperatureVisualization/          # 包内核心库
├── Scripts/          # 可复用、可扩展
│   ├── Data/
│   ├── Interpolation/
│   └── Rendering/
├── Shaders/
└── Docs/

Assets/.../TemperatureVisualization/  # 演示场景与 Demo 脚本
├── 温度可视化.unity
└── Demo/
```

**核心与 Demo 分离**：业务集成时只引用包内 `Scripts/` + `Shaders/`。

## 核心 API 速览

```csharp
// 手动设置传感器温度（锁定后不受模拟覆盖）
sensorManager.SetTemperatureManual("sensor_0", 32.5f);

// 外部批量注入
sensorManager.InjectTemperatures(data);

// 切换可视化模式
controller.Mode = VisualizationMode.Volume;
```

## 平台

- Windows PC：后台线程 IDW，推荐 64³
- WebGL：分帧主线程，推荐 32–64³

详见 [Docs/SetupGuide.md](Docs/SetupGuide.md)。
