using System;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace NonsensicalKit.ScriptAnimation.Demo
{
    /// <summary>
    /// 示例场景导览。1–9 与 F1–F10 只显示一个展区并循环该段，0 回到总览。
    /// </summary>
    [AddComponentMenu("")]
    public class ScriptAnimationDemoGuide : MonoBehaviour
    {
        [Serializable]
        public class Zone
        {
            public string Title;
            public Vector3 CameraPosition;
            public Vector3 LookTarget;
            public string Note;
            public double RangeEnd;
        }

        [SerializeField] private PlayableDirector m_director;
        [SerializeField] private Camera m_camera;
        [SerializeField] private Font m_font;
        [SerializeField] private Vector3 m_overviewPosition;
        [SerializeField] private Vector3 m_overviewLookTarget;
        [SerializeField] private string m_overviewNote;
        [SerializeField] private Zone[] m_zones;
        [SerializeField] private GameObject[] m_booths;

        private const double RangeHold = 0.45d;

        private Text m_helpText;
        private RectTransform m_helpBgRect;
        private RectTransform m_helpTextRect;
        private TextMesh[] m_labels;
        private NonsensicalKit.ScriptAnimation.WrapProgressController m_film;
        private int m_index;
        private double m_rangeEnd;

        private void Awake()
        {
            if (m_font == null)
                m_font = FindSceneFont();
            BuildUi();
        }

        private void Start()
        {
            CacheLabels();
            CacheFilm();
            if (m_director != null)
            {
                m_director.extrapolationMode = DirectorWrapMode.Loop;
                m_director.playOnAwake = true;
            }

            Apply(0);
        }

        private void Update()
        {
            int key = ReadKey();
            if (key == -1)
                return;

            int span = ZoneCount + 1;
            if (key == -2)
                Apply((m_index - 1 + span) % span);
            else if (key == -3)
                Apply((m_index + 1) % span);
            else if (key >= 0 && key <= ZoneCount)
                Apply(key);
        }

        private void LateUpdate()
        {
            LoopFocusedRange();

            if (m_camera == null || m_labels == null)
                return;

            Vector3 cam = m_camera.transform.position;
            for (int i = 0; i < m_labels.Length; i++)
            {
                TextMesh label = m_labels[i];
                if (label == null)
                    continue;
                Vector3 forward = cam - label.transform.position;
                if (forward.sqrMagnitude < 1e-6f)
                    continue;
                label.transform.rotation = Quaternion.LookRotation(forward, Vector3.up);
            }
        }

        private int ZoneCount => m_zones != null ? m_zones.Length : 0;

        private void Apply(int index)
        {
            m_index = index;
            m_rangeEnd = RangeEndOf(index);
            MoveCamera(index);
            ShowBooth(index);
            RestartDirector();
            RestartFilm(index);
            RefreshHelp();
        }

        private double RangeEndOf(int index)
        {
            if (index <= 0 || m_zones == null || index > m_zones.Length)
                return 0d;
            return m_zones[index - 1].RangeEnd;
        }

        private void LoopFocusedRange()
        {
            if (m_director == null || m_rangeEnd <= 0d)
                return;

            double limit = m_rangeEnd + RangeHold;
            double duration = m_director.duration;
            if (duration > 0d && limit > duration)
                limit = duration;

            if (m_director.time < limit)
                return;

            m_director.time = 0d;
            m_director.Evaluate();
        }

        private void MoveCamera(int index)
        {
            if (m_camera == null)
                return;

            if (index <= 0 || m_zones == null || index > m_zones.Length)
            {
                m_camera.transform.position = m_overviewPosition;
                m_camera.transform.LookAt(m_overviewLookTarget);
                return;
            }

            Zone zone = m_zones[index - 1];
            m_camera.transform.position = zone.CameraPosition;
            m_camera.transform.LookAt(zone.LookTarget);
        }

        private void ShowBooth(int index)
        {
            if (m_booths == null)
                return;

            for (int i = 0; i < m_booths.Length; i++)
            {
                if (m_booths[i] == null)
                    continue;
                m_booths[i].SetActive(index <= 0 || i == index - 1);
            }
        }

        private void RestartDirector()
        {
            if (m_director == null)
                return;

            m_director.time = 0d;
            m_director.Evaluate();
            m_director.Play();
        }

        private void RefreshHelp()
        {
            if (m_helpText == null)
                return;

            bool overview = m_index <= 0 || m_zones == null || m_index > m_zones.Length;
            if (overview)
            {
                m_helpText.text =
                    BuildKeyLines() +
                    "\n当前：总览" +
                    "\n" + m_overviewNote +
                    "\n先点 Game 视图再按键。单独看某个展区时，只循环那一段。";
                SetHelpSize(1240f, 280f);
                return;
            }

            Zone zone = m_zones[m_index - 1];
            m_helpText.text =
                KeyName(m_index) + "  " + zone.Title +
                "\n" + zone.Note +
                "\n左右方向键切换    0 总览。先点 Game 视图再按键。这一段自己循环。";
            SetHelpSize(1040f, 210f);
        }

        private string BuildKeyLines()
        {
            string top = "0 总览";
            string bottom = "";
            if (m_zones == null)
                return top;

            for (int i = 0; i < m_zones.Length; i++)
            {
                string item = KeyName(i + 1) + " " + m_zones[i].Title;
                if (i < 9)
                    top += "    " + item;
                else
                    bottom += (bottom.Length == 0 ? "" : "    ") + item;
            }

            return bottom.Length == 0 ? top : top + "\n" + bottom;
        }

        private static string KeyName(int zoneNumber)
        {
            if (zoneNumber <= 9)
                return zoneNumber.ToString();
            return "F" + (zoneNumber - 9);
        }

        private void SetHelpSize(float width, float height)
        {
            if (m_helpBgRect != null)
                m_helpBgRect.sizeDelta = new Vector2(width, height);
            if (m_helpTextRect != null)
            {
                m_helpTextRect.anchoredPosition = new Vector2(28f, 20f);
                m_helpTextRect.sizeDelta = new Vector2(width - 44f, height - 36f);
            }
        }

        private void CacheFilm()
        {
            if (m_booths == null || m_booths.Length < 9 || m_booths[8] == null)
                return;

            m_film = m_booths[8].GetComponentInChildren<NonsensicalKit.ScriptAnimation.WrapProgressController>(true);
        }

        private void RestartFilm(int index)
        {
            if (m_film == null || (index != 0 && index != 9))
                return;

            m_film.ResetProgress();
            m_film.SetPlaying(true);
        }

        private void CacheLabels()
        {
            TextMesh[] all = FindObjectsOfType<TextMesh>(true);
            int count = 0;
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null &&
                    (all[i].name == "Label" || all[i].name == "NameLabel"))
                    count++;
            }

            m_labels = new TextMesh[count];
            int write = 0;
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] == null)
                    continue;
                if (all[i].name != "Label" && all[i].name != "NameLabel")
                    continue;
                m_labels[write++] = all[i];
            }
        }

        private void BuildUi()
        {
            var canvasGo = new GameObject("DemoHelpCanvas");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            canvasGo.AddComponent<GraphicRaycaster>();

            var bg = new GameObject("HelpBg");
            bg.transform.SetParent(canvasGo.transform, false);
            m_helpBgRect = bg.AddComponent<RectTransform>();
            m_helpBgRect.anchorMin = Vector2.zero;
            m_helpBgRect.anchorMax = Vector2.zero;
            m_helpBgRect.pivot = Vector2.zero;
            m_helpBgRect.anchoredPosition = new Vector2(16f, 16f);
            m_helpBgRect.sizeDelta = new Vector2(1240f, 280f);
            var image = bg.AddComponent<Image>();
            image.color = new Color(0.06f, 0.07f, 0.08f, 0.78f);
            image.raycastTarget = false;

            var textGo = new GameObject("HelpText");
            textGo.transform.SetParent(canvasGo.transform, false);
            m_helpTextRect = textGo.AddComponent<RectTransform>();
            m_helpTextRect.anchorMin = Vector2.zero;
            m_helpTextRect.anchorMax = Vector2.zero;
            m_helpTextRect.pivot = Vector2.zero;
            m_helpTextRect.anchoredPosition = new Vector2(28f, 20f);
            m_helpTextRect.sizeDelta = new Vector2(1196f, 244f);
            m_helpText = textGo.AddComponent<Text>();
            m_helpText.font = m_font != null
                ? m_font
                : Resources.GetBuiltinResource<Font>("Arial.ttf");
            m_helpText.fontSize = 20;
            m_helpText.lineSpacing = 1.05f;
            m_helpText.alignment = TextAnchor.LowerLeft;
            m_helpText.color = new Color(0.96f, 0.96f, 0.94f);
            m_helpText.horizontalOverflow = HorizontalWrapMode.Wrap;
            m_helpText.verticalOverflow = VerticalWrapMode.Overflow;
            m_helpText.raycastTarget = false;
            var shadow = textGo.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.9f);
            shadow.effectDistance = new Vector2(1.2f, -1.2f);
        }

        private static Font FindSceneFont()
        {
            TextMesh[] meshes = FindObjectsOfType<TextMesh>(true);
            for (int i = 0; i < meshes.Length; i++)
            {
                if (meshes[i] != null && meshes[i].font != null)
                    return meshes[i].font;
            }

            return null;
        }

        private static int ReadKey()
        {
#if ENABLE_INPUT_SYSTEM
            Keyboard kb = Keyboard.current;
            if (kb == null)
                return -1;
            if (kb.leftArrowKey.wasPressedThisFrame)
                return -2;
            if (kb.rightArrowKey.wasPressedThisFrame)
                return -3;
            if (kb.digit0Key.wasPressedThisFrame || kb.numpad0Key.wasPressedThisFrame)
                return 0;
            if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame)
                return 1;
            if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame)
                return 2;
            if (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame)
                return 3;
            if (kb.digit4Key.wasPressedThisFrame || kb.numpad4Key.wasPressedThisFrame)
                return 4;
            if (kb.digit5Key.wasPressedThisFrame || kb.numpad5Key.wasPressedThisFrame)
                return 5;
            if (kb.digit6Key.wasPressedThisFrame || kb.numpad6Key.wasPressedThisFrame)
                return 6;
            if (kb.digit7Key.wasPressedThisFrame || kb.numpad7Key.wasPressedThisFrame)
                return 7;
            if (kb.digit8Key.wasPressedThisFrame || kb.numpad8Key.wasPressedThisFrame)
                return 8;
            if (kb.digit9Key.wasPressedThisFrame || kb.numpad9Key.wasPressedThisFrame)
                return 9;
            if (kb.f1Key.wasPressedThisFrame) return 10;
            if (kb.f2Key.wasPressedThisFrame) return 11;
            if (kb.f3Key.wasPressedThisFrame) return 12;
            if (kb.f4Key.wasPressedThisFrame) return 13;
            if (kb.f5Key.wasPressedThisFrame) return 14;
            if (kb.f6Key.wasPressedThisFrame) return 15;
            if (kb.f7Key.wasPressedThisFrame) return 16;
            if (kb.f8Key.wasPressedThisFrame) return 17;
            if (kb.f9Key.wasPressedThisFrame) return 18;
            if (kb.f10Key.wasPressedThisFrame) return 19;
            return -1;
#else
            if (Input.GetKeyDown(KeyCode.LeftArrow))
                return -2;
            if (Input.GetKeyDown(KeyCode.RightArrow))
                return -3;
            for (int i = 0; i <= 9; i++)
            {
                if (Input.GetKeyDown(KeyCode.Alpha0 + i) || Input.GetKeyDown(KeyCode.Keypad0 + i))
                    return i;
            }

            for (int i = 0; i < 10; i++)
            {
                if (Input.GetKeyDown(KeyCode.F1 + i))
                    return 10 + i;
            }

            return -1;
#endif
        }
    }
}
