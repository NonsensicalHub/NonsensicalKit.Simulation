using System;
using System.Collections.Generic;
using UnityEngine;

namespace NonsensicalKit.ScriptAnimation
{
    /// <summary>
    /// 播放热路径上的警告。同一对象、同一条文案在清空前只输出一次，避免 ProcessFrame 刷屏。
    /// 进入播放以及域重载时清空，下一次播放仍会再报。
    /// </summary>
    public static class ScriptAnimWarn
    {
        readonly struct Key : IEquatable<Key>
        {
            public readonly int Id;
            public readonly string Message;

            public Key(int id, string message)
            {
                Id = id;
                Message = message ?? string.Empty;
            }

            public bool Equals(Key other) => Id == other.Id && Message == other.Message;

            public override bool Equals(object obj) => obj is Key other && Equals(other);

            public override int GetHashCode()
            {
                unchecked
                {
                    return (Id * 397) ^ Message.GetHashCode();
                }
            }
        }

        static readonly HashSet<Key> Seen = new HashSet<Key>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnLoad() => Seen.Clear();

        /// <summary>清空已报过的记录。编辑器在进入播放前调用。</summary>
        public static void Clear() => Seen.Clear();

        public static void Once(UnityEngine.Object context, string message)
        {
            if (string.IsNullOrEmpty(message))
                return;

            int id = context != null ? context.GetInstanceID() : 0;
            if (!Seen.Add(new Key(id, message)))
                return;

            Debug.LogWarning(message, context);
        }
    }
}
