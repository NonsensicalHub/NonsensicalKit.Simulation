using System;
using UnityEngine;

namespace NonsensicalKit.ScriptAnimation
{
    /// <summary>
    /// 场景物体引用。Inspector 里显示成普通物体槽，并写入当前 PlayableDirector 的 ExposedReference。
    /// </summary>
    [AttributeUsage(AttributeTargets.Field)]
    public sealed class SceneExposedAttribute : PropertyAttribute
    {
        public bool Required { get; }

        public SceneExposedAttribute(bool required = true)
        {
            Required = required;
        }
    }
}
