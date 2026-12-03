using UnityEngine;

namespace CineShot.Core
{
    /// <summary>Scene 预览 gizmo 调色板。默认值即原硬编码色；只影响编辑器绘制。</summary>
    [System.Serializable]
    public struct CineGizmoColors
    {
        [Tooltip("gizmo 提示文本（镜头/注视/跟随等所有 Scene 标签）的颜色")]
        public Color label;
        [Tooltip("镜头锥体线框")]
        public Color frustum;
        [Tooltip("匹配帧锥体线框")]
        public Color matchPoint;
        [Tooltip("注视点、注视连线与瞄准虚线")]
        public Color lookAt;
        [Tooltip("注视路径与注视手柄")]
        public Color lookAtPath;
        [Tooltip("跟随锚点圆盘")]
        public Color follow;
        [Tooltip("机位引导线/圆盘（偏移线、轨道线、环绕圆盘、推拉轴）")]
        public Color rigGuide;
        [Tooltip("机位轨迹（轨道/摇臂/摇镜机位）")]
        public Color rigPath;
        [Tooltip("样条机位路径")]
        public Color splinePath;
        [Tooltip("手持振幅圆盘")]
        public Color handheld;

        public static CineGizmoColors Default
        {
            get
            {
                return new CineGizmoColors
                {
                    label = Color.white,
                    frustum = new Color(0.35f, 0.75f, 1f, 0.95f),
                    matchPoint = new Color(1f, 0.45f, 0.85f, 0.95f),
                    lookAt = new Color(1f, 0.85f, 0.2f, 0.9f),
                    lookAtPath = new Color(1f, 0.75f, 0.15f, 0.9f),
                    follow = new Color(0.4f, 1f, 0.55f, 0.9f),
                    rigGuide = new Color(0.4f, 0.85f, 1f, 0.7f),
                    rigPath = new Color(0f, 1f, 1f, 1f),
                    splinePath = new Color(1f, 0.55f, 0.2f, 0.9f),
                    handheld = new Color(1f, 0.45f, 0.3f, 0.85f)
                };
            }
        }
    }
}
