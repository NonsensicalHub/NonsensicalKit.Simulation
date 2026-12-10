using System;
using UnityEngine;

namespace NonsensicalKit.ScriptAnimation
{
    /// <summary>
    /// PathMove Clip 动态参数。
    /// 场景对象请用 PathMoveClip 上的 ExposedReference。
    /// </summary>
    [Serializable]
    public class PathMoveClipData
    {
        [Tooltip("加到路径每个位置上，整条路径沿该向量平移。默认 (0,0,0) 不偏移。")]
        [InspectorLabel("相对偏移")]
        public Vector3 RelativeOffset;

        [InspectorLabel("终点偏移")]
        public Vector3 DestinationOffset;

        [InspectorLabel("移动速度")]
        public float MoveSpeed = 2f;

        [Tooltip("转向时机 / 时间预算：边走边转=行进中同步转；先转后移=路口前先转到位再走；仅移动=不预留转向时间，朝向按下方俯仰开关处理。上下坡要不要抬头低头由「贴合坡道俯仰」单独决定，与本项无关。")]
        [InspectorLabel("转向方式")]
        public PathMoveMode MoveMode = PathMoveMode.FaceWhileMove;

        [Tooltip("度/秒。")]
        [InspectorLabel("旋转速度")]
        public float RotateSpeed = 90f;

        [Tooltip("开启后车头朝向取前进方向的反方向（双向 AGV 倒车/反向行驶，车体不必原地掉头）。")]
        [InspectorLabel("反向行驶")]
        public bool ReverseFacing;

        [Tooltip("只决定目标朝向是否带坡度俯仰，不改变转向时机：开启时目标朝向上坡抬头、下坡低头；关闭时压平到水平面，只转 yaw。三种转向方式都会沿路径转向，本项不是「是否跟随方向」的开关。")]
        [InspectorLabel("贴合坡道俯仰")]
        public bool FollowMoveDirection;

        [InspectorLabel("移动曲线")]
        public AnimationCurve MoveCurve = AnimationCurve.Linear(0f, 0f, 1f, 1f);

        [InspectorLabel("自动同步时长")]
        public bool AutoSyncDuration = true;
    }
}
