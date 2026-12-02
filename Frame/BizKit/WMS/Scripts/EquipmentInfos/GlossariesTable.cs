using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using NonsensicalKit.Core;
using NonsensicalKit.Tools.ObjectPool;
using UnityEngine;
namespace Frame.BizKit.WMS.Equipment
{
    public class GlossariesTable : NonsensicalMono
    {
        [SerializeField] private Transform m_btn_fold;
        [SerializeField] private GlossariesTableElement m_elementPrefab;
        [SerializeField] private GlossariesTableElement[] elements;

        private ComponentPoolMk2<GlossariesTableElement> _pool;

        // 料箱库:任务ID请求任务信息 
        private void Reset()
        {
            elements = GetComponentsInChildren<GlossariesTableElement>();
        }

        private void Awake()
        {
            EnsurePool();
        }

        /// <summary>
        /// Glossaries 挂在默认关闭的详情面板下。父卡 OnEnable 会先关掉详情，
        /// 子物体 Awake 可能从未执行，<see cref="_pool"/> 仍为 null。
        /// </summary>
        private void EnsurePool()
        {
            if (_pool != null)
                return;
            if (m_elementPrefab == null)
            {
                Debug.LogWarning("[GlossariesTable] m_elementPrefab 未绑定。", this);
                return;
            }

            _pool = new ComponentPoolMk2<GlossariesTableElement>(
                prefab: m_elementPrefab,
                resetAction: null,
                initAction: (element) =>
                {
                    element.gameObject.SetActive(true);
                    element.transform.SetParent(this.transform);
                    element.transform.localScale = Vector3.one;
                },
                createAction: null
            );
        }

        private void SetElements(List<GlossariesTableElementData> elementDatas)
        {
            EnsurePool();
            if (_pool == null)
                return;

            _pool.Clear();
            if (elementDatas != null)
            {
                foreach (var item in elementDatas)
                {
                    _pool.New().SetValue(item);
                }
            }

            m_btn_fold?.SetAsLastSibling();
        }

        public void SetElement(Dictionary<string, string> info)
        {
            List<GlossariesTableElementData> temps = new();
            if (info.TryGetValue("DeviceCode", out string deviceCode) == false) return;

            foreach (var kp in info)
            {
                if (kp.Key == "DeviceCode") continue;
                temps.Add(new GlossariesTableElementData(GlossariesInfoType.info, kp.Key, kp.Value, deviceCode));
            }

            SetElements(temps);
        }
    }
}
