using System.Collections;
using NonsensicalKit.Tools;
using UnityEngine;
using UnityEngine.UI;


namespace Frame.Core.UI
{
    public class EasyButtonAnime : MonoBehaviour
    {
        [SerializeField] private Transform m_controlTarget;
        [SerializeField] private float m_time = 0.5f;

        private Vector3 _endPos;
        private Vector3 _startPos;
        private bool _hasEndPos;
        private Coroutine _playRoutine;

        private void OnEnable()
        {
            if (m_controlTarget == null)
                return;

            m_controlTarget.gameObject.SetActive(false);
            if (_playRoutine != null)
                StopCoroutine(_playRoutine);
            _playRoutine = StartCoroutine(PlayAnimeDelayed());
        }

        private void OnDisable()
        {
            if (_playRoutine != null)
            {
                StopCoroutine(_playRoutine);
                _playRoutine = null;
            }

            if (_hasEndPos && m_controlTarget != null)
                m_controlTarget.position = _startPos;
        }

        private IEnumerator PlayAnimeDelayed()
        {
            // WaitForSeconds(0) 可能在同一帧、Canvas 布局前就回调。
            // 场景首帧 stretch / LayoutGroup 父节点的世界中心会偏，动画会从错误位置飞出。
            yield return null;
            Canvas.ForceUpdateCanvases();
            PlayAnime();
            _playRoutine = null;
        }

        private void PlayAnime()
        {
            if (!isActiveAndEnabled || m_controlTarget == null)
                return;

            // 先激活，再强制布局，最后才记终点。
            m_controlTarget.gameObject.SetActive(true);

            if (!_hasEndPos)
            {
                CaptureEndPos();
                _hasEndPos = true;
            }

            var rect = transform.parent as RectTransform;
            if (rect == null)
                return;

            _startPos = GetGeometricCenter(rect);
            m_controlTarget.position = _startPos;
            m_controlTarget.DoLocalMove(_endPos, m_time);
        }

        private void CaptureEndPos()
        {
            if (transform.parent is RectTransform startRect)
                LayoutRebuilder.ForceRebuildLayoutImmediate(startRect);
            else if (m_controlTarget.parent is RectTransform parentRect)
                LayoutRebuilder.ForceRebuildLayoutImmediate(parentRect);
            else
                Canvas.ForceUpdateCanvases();

            _endPos = m_controlTarget.localPosition;
        }

        public static Vector3 GetGeometricCenter(RectTransform rectTransform)
        {
            Vector3[] corners = new Vector3[4];
            rectTransform.GetWorldCorners(corners);
            return (corners[0] + corners[2]) * 0.5f;
        }
    }
}
