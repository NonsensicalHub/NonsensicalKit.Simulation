using CineShot.Core;
using UnityEngine;
using UnityEngine.Scripting;

[assembly: AlwaysLinkAssembly]

namespace CineShot.Output
{
    /// <summary>
    /// 注册相机输出。Core 不引用本程序集，WebGL/IL2CPP 会把整集裁掉，必须 AlwaysLinkAssembly。
    /// Player 不能只靠 SubsystemRegistration；再挂 AfterAssembliesLoaded / BeforeSceneLoad。
    /// </summary>
#if UNITY_EDITOR
    [UnityEditor.InitializeOnLoad]
#endif
    [Preserve]
    public static class OutputBootstrap
    {
        static OutputBootstrap()
        {
            Register();
        }

        [Preserve]
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void RegisterOnReload()
        {
            Register();
        }

        [Preserve]
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        public static void RegisterAfterAssemblies()
        {
            Register();
        }

        [Preserve]
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        public static void RegisterBeforeScene()
        {
            Register();
        }

        [Preserve]
        public static void Register()
        {
            CineOutputFactory.CreateCameraOutput = AdapterCameraOutput.CreateFromComponent;
        }
    }
}
