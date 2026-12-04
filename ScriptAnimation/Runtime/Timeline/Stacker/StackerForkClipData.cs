using System;
using UnityEngine;
using UnityEngine.Serialization;

namespace NonsensicalKit.ScriptAnimation
{
    [Serializable]
    public class StackerForkClipData
    {
        [Tooltip("取货：伸到插入/放货位停顿切货后，升降轴抬升抬起量再收回；放货：先抬起并伸到插入/放货位，降回货位高度后停顿切货，再收回。")]
        [InspectorLabel("模式")]
        public ForkliftMode Mode = ForkliftMode.PickUp;

        [Header("升降（抬升/放下整机升降轴，只抬一次）")]
        [Tooltip("抬升量（米，增量）：升降轴相对货位高度向上抬升多少。取货：切货后抬这么多再收回；放货：先抬这么多，伸叉进入后在切货前降回货位高度。")]
        [InspectorLabel("抬起量")]
        [FormerlySerializedAs("ForkLiftOffset")]
        public float LiftOffset = 0.3f;

        [Header("一级货叉位置（米，沿一级货叉本地伸缩轴）")]
        [Tooltip("行驶位的本地轴坐标（不是相对当前位置的增量）。采样只改该轴分量，其余本地坐标不变。取货开场/结束停在这里，放货相反。")]
        [InspectorLabel("一级行驶位")]
        public float ForkTravelOffset;

        [Tooltip("插入货架 / 放货位的本地轴坐标。货叉在这条轴上只做伸（行驶位↔此位）与缩。")]
        [InspectorLabel("一级插入/放货位")]
        public float ForkPlaceOffset = 0.8f;

        [Header("二级货叉位置（米，相对其父节点；未绑定二级货叉时整组忽略）")]
        [Tooltip("二级货叉相对父节点（通常是一级货叉）的本地轴坐标。二级常是一级子节点：一级伸出时它会跟着走，这里配的是额外位移。")]
        [InspectorLabel("二级行驶位")]
        public float SecondaryForkTravelOffset;

        [Tooltip("二级货叉在插入/放货时的本地轴坐标（相对父节点）。")]
        [InspectorLabel("二级插入/放货位")]
        public float SecondaryForkPlaceOffset = 0.8f;

        [Header("速度与货物切换")]
        [Tooltip("一级货叉沿本地伸缩轴的速度（米/秒），决定伸出与收回两段用时。")]
        [InspectorLabel("一级货叉速度")]
        public float ForkSpeed = 0.8f;

        [Tooltip("二级货叉相对父节点的速度（米/秒）；未绑定二级货叉时忽略。")]
        [InspectorLabel("二级货叉速度")]
        public float SecondaryForkSpeed = 0.8f;

        [Tooltip("货叉停在插入/放货位、供车上货与货位货物显隐切换的停顿帧数，按当前 Timeline 帧率换算。设为 0 则不生成货物切换 Marker。")]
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
