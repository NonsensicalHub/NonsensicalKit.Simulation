using System.Collections.Generic;
using UnityEngine;
namespace Frame.BizKit.WMS.Equipment
{
    public class GlossariesTableManager : MonoBehaviour
    {
        [SerializeField] GlossariesTable manager;
        
        public void UpDateInfo( Dictionary<string, string> info)
        {
            if (manager == null || info == null)
                return;
            manager.SetElement(info);
        }
    }
}
