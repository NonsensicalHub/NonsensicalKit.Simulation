#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Frame.Sample
{
    /// <summary>
    /// 监控示例读的是 StreamingAssets/Video，而示例视频跟 Sample 走。
    /// 目标文件不存在或为空时，从本 Sample 的 Video 目录补一份。
    /// </summary>
    static class FrameSampleVideoInstaller
    {
        [InitializeOnLoadMethod]
        static void Schedule()
        {
            EditorApplication.delayCall += CopyMissingVideos;
        }

        static void CopyMissingVideos()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
                return;

            var guids = AssetDatabase.FindAssets("FrameSampleVideoInstaller t:MonoScript");
            if (guids.Length == 0)
                return;

            var scriptAsset = AssetDatabase.GUIDToAssetPath(guids[0]).Replace('\\', '/');
            var editorDir = Path.GetDirectoryName(scriptAsset)?.Replace('\\', '/');
            if (string.IsNullOrEmpty(editorDir))
                return;

            var slash = editorDir.LastIndexOf('/');
            if (slash < 0)
                return;

            var sourceAssetDir = editorDir.Substring(0, slash) + "/Video";
            var sourceFull = Path.GetFullPath(Path.Combine(Application.dataPath, "..", sourceAssetDir));
            if (!Directory.Exists(sourceFull))
                return;

            var destFull = Path.Combine(Application.streamingAssetsPath, "Video");
            Directory.CreateDirectory(destFull);

            var copied = false;
            foreach (var file in Directory.GetFiles(sourceFull, "*.mp4"))
            {
                var dest = Path.Combine(destFull, Path.GetFileName(file));
                var info = new FileInfo(dest);
                if (info.Exists && info.Length > 0)
                    continue;

                File.Copy(file, dest, true);
                copied = true;
            }

            if (copied)
                AssetDatabase.Refresh();
        }
    }
}
#endif
