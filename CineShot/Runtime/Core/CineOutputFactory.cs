using System;
using System.Reflection;
using UnityEngine;

namespace CineShot.Core
{
    public static class CineOutputFactory
    {
        const string CameraBootstrapType = "CineShot.Output.OutputBootstrap";
        const string CameraBootstrapAssembly = "NonsensicalKit.CineShot.Output";
        const string FocusBootstrapType = "CineShot.Output.UrpBootstrap";
        const string FocusBootstrapAssembly = "NonsensicalKit.CineShot.Output.URP";

        public static Func<Component, ICameraOutput> CreateCameraOutput;
        public static Func<Transform, IFocusOutput> CreateFocusOutput;

        static bool s_LoggedMissingCameraFactory;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        static void BindBackends()
        {
            TryInvoke(CameraBootstrapAssembly, CameraBootstrapType, "Register");
            TryInvoke(FocusBootstrapAssembly, FocusBootstrapType, "Register");
        }

        public static ICameraOutput GetCameraOutput(Component vcam)
        {
            if (CreateCameraOutput == null)
                TryInvoke(CameraBootstrapAssembly, CameraBootstrapType, "Register");
            if (CreateCameraOutput != null)
            {
                var output = CreateCameraOutput(vcam);
                if (output != null)
                    return output;
            }
            if (!s_LoggedMissingCameraFactory)
            {
                s_LoggedMissingCameraFactory = true;
                Debug.LogWarning(
                    "CineShot: 相机输出工厂未注册，运镜不会写虚拟相机。WebGL/IL2CPP 上常见原因是 Output 程序集被裁掉。");
            }
            return NullCameraOutput.Instance;
        }

        public static IFocusOutput GetFocusOutput(Transform host)
        {
            if (CreateFocusOutput == null)
                TryInvoke(FocusBootstrapAssembly, FocusBootstrapType, "Register");
            if (CreateFocusOutput != null)
            {
                var output = CreateFocusOutput(host);
                if (output != null)
                    return output;
            }
            return NullFocusOutput.Instance;
        }

        static void TryInvoke(string assemblyName, string typeName, string methodName)
        {
            Type type = FindType(assemblyName, typeName);
            if (type == null)
                return;
            MethodInfo method = type.GetMethod(methodName, BindingFlags.Public | BindingFlags.Static);
            if (method == null)
                return;
            try
            {
                method.Invoke(null, null);
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
            }
        }

        static Type FindType(string assemblyName, string typeName)
        {
            Type type = Type.GetType(typeName + ", " + assemblyName);
            if (type != null)
                return type;
            type = Type.GetType(typeName + ", " + assemblyName + ", Version=0.0.0.0, Culture=neutral, PublicKeyToken=null");
            if (type != null)
                return type;
            Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < assemblies.Length; i++)
            {
                if (assemblies[i].GetName().Name != assemblyName)
                    continue;
                return assemblies[i].GetType(typeName);
            }
            return null;
        }
    }
}
