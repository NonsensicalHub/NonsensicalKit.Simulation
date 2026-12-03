using System.Collections.Generic;
using UnityEngine;

namespace CineShot.Editor
{
    /// <summary>检查器重绘用的 GUIContent 缓存。返回实例全编辑器共享，调用方不要改写。</summary>
    static class CineGuiContent
    {
        static readonly Dictionary<string, GUIContent> s_Cache = new Dictionary<string, GUIContent>();

        public static GUIContent Get(string text)
        {
            return Get(text, null);
        }

        public static GUIContent Get(string text, string tip)
        {
            if (text == null)
                text = string.Empty;
            string key = string.IsNullOrEmpty(tip) ? text : text + "\0" + tip;
            GUIContent content;
            if (!s_Cache.TryGetValue(key, out content))
            {
                content = string.IsNullOrEmpty(tip) ? new GUIContent(text) : new GUIContent(text, tip);
                s_Cache[key] = content;
            }
            return content;
        }
    }
}
