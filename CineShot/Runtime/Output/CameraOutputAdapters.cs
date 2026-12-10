using CineShot.Core;
using UnityEngine;
using UnityEngine.Scripting;

namespace CineShot.Output
{
    [Preserve]
    public sealed class AdapterCameraOutput : ICameraOutput
    {
        const int k_PlayingPriority = 100;

        readonly ILensWriter m_Writer;
        readonly int m_IdlePriority;

        public AdapterCameraOutput(ILensWriter writer)
        {
            m_Writer = writer;
            m_IdlePriority = writer.Priority;
        }

        public void Apply(in CameraPose pose)
        {
            if (!m_Writer.IsValid)
                return;
            m_Writer.SetPose(pose.Position, pose.Rotation);
            var lens = new LensDTO
            {
                FieldOfView = pose.Fov,
                NearClipPlane = pose.NearClip,
                FarClipPlane = pose.FarClip,
                Dutch = pose.Dutch
            };
            m_Writer.SetLens(in lens);
        }

        public void SetControlling(bool controlling)
        {
            m_Writer.SetEnabled(controlling);
            m_Writer.Priority = controlling ? k_PlayingPriority : m_IdlePriority;
        }

        [Preserve]
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void RegisterOnReload()
        {
            OutputBootstrap.Register();
        }

        [Preserve]
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        public static void RegisterAfterAssemblies()
        {
            OutputBootstrap.Register();
        }

        [Preserve]
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        public static void RegisterBeforeScene()
        {
            OutputBootstrap.Register();
        }

        [Preserve]
        public static ICameraOutput CreateFromComponent(Component vcam)
        {
            if (vcam == null)
                return NullCameraOutput.Instance;

            // 检查器 Component 字段拖物体时 Unity 存的是 Transform，不能只 as 虚拟相机类型
#if CM_V3_OR_NEWER
            var cm3 = vcam as Unity.Cinemachine.CinemachineCamera;
            if (cm3 == null)
                cm3 = vcam.GetComponent<Unity.Cinemachine.CinemachineCamera>();
            if (cm3 != null)
                return new AdapterCameraOutput(new CM3LensWriter(cm3));
#elif CM_2_8_OR_NEWER
            var cm2 = vcam as Cinemachine.CinemachineVirtualCamera;
            if (cm2 == null)
                cm2 = vcam.GetComponent<Cinemachine.CinemachineVirtualCamera>();
            if (cm2 != null)
                return new AdapterCameraOutput(new CM2LensWriter(cm2));
#endif
            return NullCameraOutput.Instance;
        }
    }
}
