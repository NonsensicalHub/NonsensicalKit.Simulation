using UnityEngine;

namespace NonsensicalKit.ScriptAnimation
{
    /// <summary>
    /// PathMove 转向方式：决定何时转向、给转向留多少时间。
    /// 目标朝向是否带坡度俯仰由 <see cref="PathMoveClipData.FollowMoveDirection"/> 单独控制，与本枚举正交。
    /// </summary>
    public enum PathMoveMode
    {
        [InspectorName("边走边转")]
        FaceWhileMove = 0,

        [InspectorName("先转后移")]
        RotateThenMove = 1,

        [InspectorName("仅移动")]
        MoveOnly = 3,
    }
}
