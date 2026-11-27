using UnityEditor;

namespace VectorVisualizer
{
    [InitializeOnLoad]
    public class VectorVisualizerInitializer
    {
        static VectorVisualizerInitializer()
        {
            EditorApplication.delayCall += Init;
        }

        static void Init()
        {
            EditorApplication.delayCall -= Init;
            VectorVisualizer.instance.Init();
        }
    }
}