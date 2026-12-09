using System;
using UnityEngine;
using UnityEngine.Serialization;

namespace NonsensicalKit.ScriptAnimation
{
    [Serializable]
    public class StackerForkClipData
    {
        [Tooltip("取货：先伸到伸出坐标、停顿切货，再抬升托货抬升量后收回；放货：先抬升，伸到伸出坐标，降回货位高度后停顿切货，再收回。")]
        [InspectorLabel("模式")]
        public ForkliftMode Mode = ForkliftMode.PickUp;

        [Header("升降轴（相对货位高度抬一次）")]
        [Tooltip("升降轴相对当前货位高度再向上抬多少（米，增量）。用来把货物托离货格或先抬高再伸入。取货：切货后抬这么多再收叉；放货：先抬这么多，伸入后再降回货位高度切货。")]
        [InspectorLabel("托货抬升量")]
        [FormerlySerializedAs("ForkLiftOffset")]
        public float LiftOffset = 0.3f;

        [Header("一级货叉伸缩（本地轴坐标，米）")]
        [Tooltip("货叉缩回、机身可沿巷道行走时的本地轴坐标（不是相对当前位置的增量）。采样只改该轴分量。取货开场/结束停在这里。")]
        [InspectorLabel("一级收回坐标")]
        public float ForkTravelOffset;

        [Tooltip("货叉伸进货格、对接托盘时的本地轴坐标。货叉在伸缩轴上只在「收回坐标 ↔ 伸出坐标」之间运动。")]
        [InspectorLabel("一级伸出坐标")]
        public float ForkPlaceOffset = 0.8f;

        [Header("二级货叉伸缩（相对父节点，米；未绑定则忽略）")]
        [Tooltip("二级货叉相对父节点（通常是一级货叉）缩回时的本地轴坐标。一级伸出时二级会跟着走，这里只配额外位移。")]
        [InspectorLabel("二级收回坐标")]
        public float SecondaryForkTravelOffset;

        [Tooltip("二级货叉相对父节点、伸进货格时的本地轴坐标。")]
        [InspectorLabel("二级伸出坐标")]
        public float SecondaryForkPlaceOffset = 0.8f;

        [Header("速度与货物切换")]
        [Tooltip("一级货叉沿本地伸缩轴的速度（米/秒），决定伸出与收回两段用时。")]
        [InspectorLabel("一级货叉速度")]
        public float ForkSpeed = 0.8f;

        [Tooltip("二级货叉相对父节点的速度（米/秒）；未绑定二级货叉时忽略。")]
        [InspectorLabel("二级货叉速度")]
        public float SecondaryForkSpeed = 0.8f;

        [Tooltip("货叉停在伸出坐标、供车上货与货位货物显隐切换的停顿帧数，按当前 Timeline 帧率换算。设为 0 则不生成货物切换 Marker。")]
        [InspectorLabel("货物切换停顿帧数")]
        public int CargoSwapHoldFrames = 5;

        [InspectorLabel("自动同步时长")]
        public bool AutoSyncDuration = true;

        /// <summary>旧资产没有停顿帧字段，反序列化会得到 0；用它区分“未迁移”和“主动设为 0”。</summary>
        [HideInInspector]
        public bool HoldMigrated = true;

        public int ResolveCargoSwapHoldFrames()
            => !HoldMigrated ? 5 : Mathf.Max(0, CargoSwapHoldFrames);
    }
}
