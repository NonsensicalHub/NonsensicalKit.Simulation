using NonsensicalKit.Core;
using NonsensicalKit.DigitalTwin.Warehouse;
using UnityEngine;
using UnityEngine.Serialization;

namespace NonsensicalKit.ScriptAnimation
{
    /// <summary>
    /// 堆垛机脚本动画：按货位坐标（层/列/排/深）取世界位置，
    /// 双轴（行走 + 升降）各沿一个可配置世界轴向同时梯形加减速移动。
    /// 位置解析：优先 <see cref="WarehouseManager"/>，否则用 <see cref="CellPositionTable"/>。
    /// </summary>
    [AddComponentMenu("ScriptAnimation/堆垛机 (StackerAnim)")]
    public class StackerAnim : ScriptMovementActor
    {
        [Header("货位坐标解析")]
        [Tooltip("有仓库时：通过 WarehouseManager.GetRuntimeBinData 解析")]
        [InspectorLabel("仓库管理器")]
        [SerializeField] private WarehouseManager m_warehouse;

        [Tooltip("无仓库时使用：货位坐标 → 世界位置表")]
        [InspectorLabel("货位坐标表")]
        [SerializeField] private CellPositionTable m_cellTable;

        [Header("轴引用（可空）")]
        [Tooltip("行走轴 Transform；为空则移动本物体。")]
        [InspectorLabel("行走轴")]
        [SerializeField] private Transform m_travelAxis;

        [Tooltip("升降轴 Transform；为空则与行走轴相同（或本物体）。")]
        [InspectorLabel("升降轴")]
        [SerializeField] private Transform m_liftAxis;

        [Header("轴向方向（每轴仅一个方向）")]
        [Tooltip("行走轴世界方向（例如巷道 +Z）")]
        [InspectorLabel("行走方向")]
        [SerializeField] private SignedAxis m_travelDirection = SignedAxis.PositiveZ;

        [Tooltip("升降轴世界方向（通常 +Y）")]
        [InspectorLabel("升降方向")]
        [SerializeField] private SignedAxis m_liftDirection = SignedAxis.PositiveY;

        [Header("新增 Clip 默认值（写入 Clip，可再改）")]
        [Tooltip("最大行走速度（米/秒）")]
        [InspectorLabel("行走速度")]
        [SerializeField] private float m_travelSpeed = 2f;

        [Tooltip("行走加速度（米/秒²），减速与加速相同")]
        [InspectorLabel("行走加速度")]
        [SerializeField] private float m_travelAcceleration = 1.5f;

        [Tooltip("最大升降速度（米/秒）")]
        [InspectorLabel("升降速度")]
        [SerializeField] private float m_liftSpeed = 1.2f;

        [Tooltip("升降加速度（米/秒²），减速与加速相同")]
        [InspectorLabel("升降加速度")]
        [SerializeField] private float m_liftAcceleration = 1f;

        [Header("货叉（取放货时停在原地，仅货叉与升降轴运动）")]
        [Tooltip("一级货叉 Transform。Clip 里收回/伸出坐标都写在下面这条本地伸缩轴上；托货抬升作用在升降轴上。")]
        [InspectorLabel("一级货叉")]
        [FormerlySerializedAs("m_fork")]
        [SerializeField] private Transform m_primaryFork;

        [Tooltip("一级货叉伸缩轴：货叉 localPosition 在这条轴上的分量会被 Clip 的收回/伸出坐标覆盖，其余分量不变。伸叉多为水平方向。")]
        [InspectorLabel("一级货叉伸缩轴")]
        [FormerlySerializedAs("m_forkAxisLocal")]
        [SerializeField] private Vector3 m_primaryForkAxisLocal = Vector3.forward;

        [Tooltip("二级货叉 Transform；通常是一级货叉子节点，可为空。为空时 Clip 的二级参数整组忽略。")]
        [InspectorLabel("二级货叉")]
        [SerializeField] private Transform m_secondaryFork;

        [Tooltip("二级货叉相对其父节点（通常是一级货叉）的运动轴；与一级轴同向时，二级位置是额外伸出量。")]
        [InspectorLabel("二级货叉运动轴")]
        [SerializeField] private Vector3 m_secondaryForkAxisLocal = Vector3.forward;

        [Header("新增货叉 Clip 默认值 - 一级货叉")]
        [Tooltip("货叉沿本地轴的速度（米/秒），用于把三个位置之间的距离换算成时间。")]
        [InspectorLabel("一级货叉速度")]
        [FormerlySerializedAs("m_forkSpeed")]
        [SerializeField] private float m_primaryForkSpeed = 0.8f;

        [Tooltip("货叉缩回、可沿巷道行走时的本地轴坐标；采样只改该轴分量，不是相对当前位置的增量。")]
        [InspectorLabel("一级收回坐标")]
        [FormerlySerializedAs("m_defaultForkTravelOffset")]
        [SerializeField] private float m_defaultPrimaryForkTravelOffset;

        [Tooltip("货叉伸进货格、对接托盘时的本地轴坐标。")]
        [InspectorLabel("一级伸出坐标")]
        [FormerlySerializedAs("m_defaultForkPlaceOffset")]
        [SerializeField] private float m_defaultPrimaryForkPlaceOffset = 0.8f;

        [Header("新增货叉 Clip 默认值 - 二级货叉")]
        [Tooltip("二级货叉相对父节点的运动速度（米/秒）。")]
        [InspectorLabel("二级货叉速度")]
        [SerializeField] private float m_secondaryForkSpeed = 0.8f;

        [Tooltip("二级货叉相对父节点、缩回时的本地轴坐标。")]
        [InspectorLabel("二级收回坐标")]
        [SerializeField] private float m_defaultSecondaryForkTravelOffset;

        [Tooltip("二级货叉相对父节点、伸进货格时的本地轴坐标。")]
        [InspectorLabel("二级伸出坐标")]
        [SerializeField] private float m_defaultSecondaryForkPlaceOffset = 0.8f;

        [Header("新增货叉 Clip 默认值 - 升降")]
        [Tooltip("升降轴相对货位高度再向上抬多少（米，增量）。取货切货后抬这么多再收叉；放货先抬这么多，切货前降回货位高度。")]
        [InspectorLabel("托货抬升量")]
        [FormerlySerializedAs("m_defaultPrimaryForkLiftOffset")]
        [FormerlySerializedAs("m_defaultForkLiftOffset")]
        [SerializeField] private float m_defaultLiftOffset = 0.3f;

        [Tooltip("新增货叉 Clip 的货物切换停顿帧数；设为 0 则不生成货物切换 Marker。")]
        [InspectorLabel("货物切换停顿帧数")]
        [SerializeField] private int m_defaultCargoSwapHoldFrames = 5;

        [HideInInspector]
        [SerializeField] private bool m_holdMigrated = true;

        [Header("Home（无前序 / 未指定起点坐标时的回退）")]
        [InspectorLabel("Home 位置")]
        [SerializeField] private Vector3 m_homePosition;
        [InspectorLabel("已设置 Home")]
        [SerializeField] private bool m_hasHome;

        public WarehouseManager Warehouse => m_warehouse;
        public CellPositionTable CellTable => m_cellTable;

        public Transform TravelAxis => m_travelAxis != null ? m_travelAxis : transform;
        public Transform LiftAxis => m_liftAxis != null ? m_liftAxis : TravelAxis;

        public SignedAxis TravelDirection => m_travelDirection;
        public SignedAxis LiftDirection => m_liftDirection;

        public float TravelSpeed => m_travelSpeed;
        public float TravelAcceleration => m_travelAcceleration;
        public float LiftSpeed => m_liftSpeed;
        public float LiftAcceleration => m_liftAcceleration;

        public Transform PrimaryFork => m_primaryFork;
        public Transform SecondaryFork => m_secondaryFork;

        /// <summary>一级货叉（兼容旧 API）。</summary>
        public Transform Fork => m_primaryFork;

        public Vector3 PrimaryForkAxisLocal => NormalizeAxis(m_primaryForkAxisLocal);
        public Vector3 SecondaryForkAxisLocal => NormalizeAxis(m_secondaryForkAxisLocal);

        /// <summary>一级货叉运动轴（兼容旧 API）。</summary>
        public Vector3 ForkAxisLocal => PrimaryForkAxisLocal;

        public float PrimaryForkSpeed => m_primaryForkSpeed;
        public float SecondaryForkSpeed => m_secondaryForkSpeed;

        /// <summary>一级货叉速度（兼容旧 API）。</summary>
        public float ForkSpeed => m_primaryForkSpeed;

        public float DefaultPrimaryForkTravelOffset => m_defaultPrimaryForkTravelOffset;
        public float DefaultPrimaryForkPlaceOffset => m_defaultPrimaryForkPlaceOffset;

        public float DefaultSecondaryForkTravelOffset => m_defaultSecondaryForkTravelOffset;
        public float DefaultSecondaryForkPlaceOffset => m_defaultSecondaryForkPlaceOffset;

        public float DefaultLiftOffset => m_defaultLiftOffset;
        /// <summary>旧组件没有停顿帧字段，反序列化得到 0；迁移前按 5 帧处理。</summary>
        public int DefaultCargoSwapHoldFrames
            => !m_holdMigrated ? 5 : Mathf.Max(0, m_defaultCargoSwapHoldFrames);

        /// <summary>兼容旧 API。</summary>
        public float DefaultForkTravelOffset => m_defaultPrimaryForkTravelOffset;
        public float DefaultForkPlaceOffset => m_defaultPrimaryForkPlaceOffset;
        public float DefaultForkLiftOffset => m_defaultLiftOffset;

        static Vector3 NormalizeAxis(Vector3 axis)
            => axis.sqrMagnitude > 1e-6f ? axis.normalized : Vector3.forward;

        public bool HasHome => m_hasHome;
        public Vector3 HomePosition => m_homePosition;

        /// <summary>写入 Home 货位（未配置时不改 Transform）。</summary>
        public void ApplyHomePose()
        {
            if (!m_hasHome)
                return;
            ApplySlotPosition(m_homePosition);
        }

        /// <summary>首 Clip 之前：Home 货位 + 货叉行驶偏移。</summary>
        public void ApplyDefaultTravelPose()
        {
            ApplyHomePose();
            ApplyForkTravelOffsets(
                m_defaultPrimaryForkTravelOffset,
                m_defaultSecondaryForkTravelOffset);
        }

        public void ApplyForkTravelOffsets(float primaryTravel, float secondaryTravel)
        {
            SetForkOffset(m_primaryFork, PrimaryForkAxisLocal, primaryTravel);
            SetForkOffset(m_secondaryFork, SecondaryForkAxisLocal, secondaryTravel);
        }

        static void SetForkOffset(Transform fork, Vector3 axisLocal, float offset)
        {
            if (fork == null)
                return;

            Vector3 axis = axisLocal.sqrMagnitude > 1e-6f ? axisLocal.normalized : Vector3.forward;
            Vector3 local = fork.localPosition;
            local -= axis * Vector3.Dot(local, axis);
            local += axis * offset;
            fork.localPosition = local;
        }

        /// <summary>将本组件默认值写入堆垛机行走 Clip（新增 Clip 时调用）。</summary>
        public void ApplyClipDefaults(StackerClipData data)
        {
            if (data == null)
                return;

            data.TravelSpeed = m_travelSpeed;
            data.TravelAcceleration = m_travelAcceleration;
            data.LiftSpeed = m_liftSpeed;
            data.LiftAcceleration = m_liftAcceleration;
        }

        /// <summary>将本组件默认值写入堆垛机货叉 Clip（新增 Clip 时调用）。</summary>
        public void ApplyClipDefaults(StackerForkClipData data)
        {
            if (data == null)
                return;

            data.ForkTravelOffset = m_defaultPrimaryForkTravelOffset;
            data.ForkPlaceOffset = m_defaultPrimaryForkPlaceOffset;
            data.ForkSpeed = m_primaryForkSpeed;

            data.SecondaryForkTravelOffset = m_defaultSecondaryForkTravelOffset;
            data.SecondaryForkPlaceOffset = m_defaultSecondaryForkPlaceOffset;
            data.SecondaryForkSpeed = m_secondaryForkSpeed;

            data.LiftOffset = m_defaultLiftOffset;
            data.CargoSwapHoldFrames = DefaultCargoSwapHoldFrames;
        }

        /// <summary>当前货位参考点：行走轴位置上，用升降轴覆盖其轴向分量。</summary>
        public Vector3 CurrentSlotPosition
        {
            get
            {
                Transform travel = TravelAxis;
                Transform lift = LiftAxis;
                if (travel == lift)
                    return travel.position;

                Vector3 p = travel.position;
                return SignedAxisUtil.WithComponent(
                    p, m_liftDirection, SignedAxisUtil.GetComponent(lift.position, m_liftDirection));
            }
        }

        /// <summary>
        /// 货位坐标 → 世界位置。优先 WarehouseManager，否则 CellPositionTable。
    /// </summary>
        public bool TryGetCellWorldPosition(Int4 cell, out Vector3 worldPos)
        {
            if (WarehouseCellResolver.TryGetWorldPosition(m_warehouse, cell, out worldPos))
                return true;

            if (m_cellTable != null && m_cellTable.TryGet(cell, out worldPos))
                return true;

            worldPos = default;
            return false;
        }

        [ContextMenu("从当前位置捕获 Home")]
        public void CaptureHomeFromCurrent()
        {
            m_homePosition = CurrentSlotPosition;
            m_hasHome = true;
        }

        /// <summary>
        /// 将行起升降轴放到目标货位：各轴只写各自配置方向上的分量。
    /// </summary>
        public void ApplySlotPosition(Vector3 slotWorld)
        {
            Transform travel = TravelAxis;
            Transform lift = LiftAxis;

            if (travel == lift)
            {
                Vector3 p = travel.position;
                p = SignedAxisUtil.WithComponent(
                    p, m_travelDirection, SignedAxisUtil.GetComponent(slotWorld, m_travelDirection));
                p = SignedAxisUtil.WithComponent(
                    p, m_liftDirection, SignedAxisUtil.GetComponent(slotWorld, m_liftDirection));
                travel.position = p;
                return;
            }

            travel.position = SignedAxisUtil.WithComponent(
                travel.position,
                m_travelDirection,
                SignedAxisUtil.GetComponent(slotWorld, m_travelDirection));

            lift.position = SignedAxisUtil.WithComponent(
                lift.position,
                m_liftDirection,
                SignedAxisUtil.GetComponent(slotWorld, m_liftDirection));
        }

        /// <summary>当前升降轴在升降方向上的世界高度（绝对坐标）。</summary>
        public float CurrentLiftHeight
            => SignedAxisUtil.GetComponent(LiftAxis.position, m_liftDirection);

        /// <summary>只写升降轴在升降方向上的世界高度分量，不动行走轴。</summary>
        public void ApplyLiftHeight(float height)
        {
            Transform lift = LiftAxis;
            lift.position = SignedAxisUtil.WithComponent(
                lift.position, m_liftDirection, height);
        }

#if UNITY_EDITOR
        private void Reset()
        {
            CaptureHomeFromCurrent();
        }

        private void OnValidate()
        {
            if (!m_holdMigrated)
            {
                if (m_defaultCargoSwapHoldFrames <= 0)
                    m_defaultCargoSwapHoldFrames = 5;
                m_holdMigrated = true;
            }

            if (!m_hasHome)
                CaptureHomeFromCurrent();

            if (SignedAxisUtil.ToComponentIndex(m_travelDirection)
                == SignedAxisUtil.ToComponentIndex(m_liftDirection))
            {
                Debug.LogWarning(
                    "[StackerAnim] 行走轴与升降轴配置为同一世界分量，运动将互相覆盖。",
                    this);
            }
        }
#endif
    }
}
