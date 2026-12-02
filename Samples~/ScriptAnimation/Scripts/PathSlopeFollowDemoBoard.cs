using UnityEngine;
using UnityEngine.UI;

namespace NonsensicalKit.ScriptAnimation.Demo
{
    /// <summary>
    /// 坡道俯仰示例的说明和车道名。车道名跟着相机转，方便从侧面看清谁在抬头。
    /// </summary>
    [AddComponentMenu("")]
    public class PathSlopeFollowDemoBoard : MonoBehaviour
    {
        struct Lane
        {
            public string Title;
            public Vector3 Position;
            public Color Color;
        }

        static readonly Lane[] Lanes =
        {
            new Lane
            {
                Title = "水平对照\n不贴合坡道",
                Position = new Vector3(-6f, 1.7f, -1.6f),
                Color = new Color(0.82f, 0.84f, 0.86f)
            },
            new Lane
            {
                Title = "先转后移\n贴合坡道",
                Position = new Vector3(-2f, 1.7f, -1.6f),
                Color = new Color(1f, 0.62f, 0.28f)
            },
            new Lane
            {
                Title = "边走边转\n贴合坡道",
                Position = new Vector3(2f, 1.7f, -1.6f),
                Color = new Color(0.45f, 0.9f, 0.98f)
            },
            new Lane
            {
                Title = "仅移动\n贴合坡道",
                Position = new Vector3(6f, 1.7f, -1.6f),
                Color = new Color(0.45f, 0.95f, 0.58f)
            }
        };

        [SerializeField] Font m_font;
        TextMesh[] m_labels;

        private void Awake()
        {
            BuildHud();
            BuildLabels();
        }

        private void LateUpdate()
        {
            Camera cam = Camera.main;
            if (cam == null || m_labels == null)
                return;

            Vector3 camPos = cam.transform.position;
            for (int i = 0; i < m_labels.Length; i++)
            {
                TextMesh label = m_labels[i];
                if (label == null)
                    continue;

                Vector3 forward = camPos - label.transform.position;
                if (forward.sqrMagnitude < 1e-6f)
                    continue;
                label.transform.rotation = Quaternion.LookRotation(forward, Vector3.up);
            }
        }

        private void BuildLabels()
        {
            Font font = FindFont();
            var root = new GameObject("LaneLabels");
            m_labels = new TextMesh[Lanes.Length];
            for (int i = 0; i < Lanes.Length; i++)
            {
                Lane lane = Lanes[i];
                var go = new GameObject("LaneLabel");
                go.transform.SetParent(root.transform, false);
                go.transform.position = lane.Position;
                TextMesh text = go.AddComponent<TextMesh>();
                text.text = lane.Title;
                text.font = font;
                text.fontSize = 48;
                text.characterSize = 0.08f;
                text.anchor = TextAnchor.MiddleCenter;
                text.alignment = TextAlignment.Center;
                text.color = lane.Color;
                go.AddComponent<URPTextMeshRenderer>();
                m_labels[i] = text;
            }
        }

        private void BuildHud()
        {
            Font font = FindFont();
            var canvasGo = new GameObject("SlopeFollowHud");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 20;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            canvasGo.AddComponent<GraphicRaycaster>();

            var panel = new GameObject("Panel");
            panel.transform.SetParent(canvasGo.transform, false);
            var panelRect = panel.AddComponent<RectTransform>();
            panelRect.anchorMin = new Vector2(0f, 1f);
            panelRect.anchorMax = new Vector2(0f, 1f);
            panelRect.pivot = new Vector2(0f, 1f);
            panelRect.anchoredPosition = new Vector2(24f, -24f);
            panelRect.sizeDelta = new Vector2(760f, 250f);
            var image = panel.AddComponent<Image>();
            image.color = new Color(0.06f, 0.07f, 0.09f, 0.82f);
            image.raycastTarget = false;

            var textGo = new GameObject("Text");
            textGo.transform.SetParent(panel.transform, false);
            var textRect = textGo.AddComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(18f, 14f);
            textRect.offsetMax = new Vector2(-18f, -14f);
            var text = textGo.AddComponent<Text>();
            text.font = font;
            text.fontSize = 22;
            text.lineSpacing = 1.08f;
            text.alignment = TextAnchor.UpperLeft;
            text.color = new Color(0.96f, 0.96f, 0.94f);
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            text.text =
                "坡道俯仰    PathMove · 贴合坡道俯仰\n" +
                "四辆车走同一条路：平地、上坡、平台、下坡，再到尽头折返，循环播放。\n" +
                "灰  贴合关闭。上坡下坡车身保持水平。\n" +
                "橙  先转后移。到坡前先抬头或低头，对准了再走。折返时会先原地掉个头。\n" +
                "青  边走边转。爬坡和掉头都在行进中慢慢对准。\n" +
                "绿  仅移动。一进入坡段，车头立刻贴上当前路段的坡度。";
        }

        Font FindFont()
        {
            if (m_font != null)
                return m_font;
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font != null)
                return font;
            return Resources.GetBuiltinResource<Font>("Arial.ttf");
        }
    }
}
