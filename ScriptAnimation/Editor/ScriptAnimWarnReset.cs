using UnityEditor;

namespace NonsensicalKit.ScriptAnimation.Editor
{
    /// <summary>
    /// 关闭域重载时静态集合会留到下一次播放。进入播放前清空，让未修好的问题还能再报一次。
    /// </summary>
    [InitializeOnLoad]
    static class ScriptAnimWarnReset
    {
        static ScriptAnimWarnReset()
        {
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        }

        static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingEditMode)
                ScriptAnimWarn.Clear();
        }
    }
}
