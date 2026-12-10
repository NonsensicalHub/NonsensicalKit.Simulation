using CineShot.Compat;
using CineShot.Core;
using UnityEngine;
using UnityEngine.Scripting;

[assembly: AlwaysLinkAssembly]

namespace CineShot.Output
{
    [Preserve]
    public static class UrpBootstrap
    {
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
            CineOutputFactory.CreateFocusOutput = host =>
                DofChannelProbe.HasWritableDofChannel() ? new UrpFocusOutput(host) : (IFocusOutput)NullFocusOutput.Instance;
        }
    }
}
