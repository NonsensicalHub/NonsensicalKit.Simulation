using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace NonsensicalKit.ScriptAnimation.Editor
{
    /// <summary>轨道绑定说明：Inspector 长文案，以及轨道头上的短错误。</summary>
    static class ScriptAnimBindingCopy
    {
        public static bool IsMovementActor(Object binding) =>
            binding is ScriptMovementActor;

        public static bool IsDedicatedActor(Object binding) =>
            binding is ScriptDedicatedActor;

        public static bool FitsTrack(ScriptAnimTrackBase track, Object binding)
        {
            if (track == null || binding == null)
                return false;
            if (track is ScriptMovementTrack)
                return IsMovementActor(binding);
            if (track is ScriptDedicatedTrack)
                return IsDedicatedActor(binding);
            return binding is ScriptAnimActor;
        }

        public static string TrackError(ScriptAnimTrackBase track, Object binding)
        {
            if (track == null || FitsTrack(track, binding))
                return null;

            if (binding == null)
            {
                return track is ScriptMovementTrack
                    ? "未绑定。请绑定路径车、叉车、潜伏车、CTU、穿梭车或堆垛机。"
                    : "未绑定。请绑定机械臂、显隐、开箱、缠膜或世界旋转锁定。车体移动用移动轨。";
            }

            string name = DisplayName(binding);
            if (track is ScriptMovementTrack)
                return $"当前绑定的是{name}。移动轨请改绑路径车或堆垛机。";
            if (IsMovementActor(binding))
                return $"当前绑定的是{name}。这是移动组件，请改绑到移动轨。";
            return $"当前绑定的是{name}。专用轨请改绑机械臂、显隐、开箱、缠膜或世界旋转锁定。";
        }

        public static string InspectorMessage(ScriptAnimTrackBase track, Object binding)
        {
            if (track is ScriptMovementTrack)
                return MovementMessage(binding);
            if (track is ScriptDedicatedTrack)
                return DedicatedMessage(binding);
            return "脚本动画轨道。请先绑定对应组件，再右键轨道添加片段。";
        }

        public static MessageType InspectorKind(ScriptAnimTrackBase track, Object binding)
        {
            if (binding == null || !FitsTrack(track, binding))
                return MessageType.Warning;
            return MessageType.Info;
        }

        static string MovementMessage(Object binding)
        {
            if (binding == null)
            {
                return "还没有绑定组件。把路径车、叉车、潜伏车、CTU、穿梭车或堆垛机拖到轨道左侧。" +
                       "没绑定时，「添加」菜单里的片段是灰的。";
            }

            if (!IsMovementActor(binding))
            {
                return $"当前绑定的是{DisplayName(binding)}。移动轨只接受路径车或堆垛机。" +
                       "机械臂、透明度、开箱、缠膜、世界旋转锁定请用专用轨。";
            }

            if (binding is StackerAnim)
            {
                return "已绑定堆垛机。右键轨道，在「添加 → 设备」里加堆垛机移动或货叉。" +
                       "路径移动需要改绑路径车。";
            }

            string extra = binding switch
            {
                ForkliftAnim => "设备里可以加叉车取放。",
                LatentAgvAnim => "设备里可以加潜伏车取放。",
                CtuAnim => "设备里可以加 CTU 取放。",
                ShuttleAnim => "设备里可以加穿梭车取放。",
                _ => "取放货需要换成叉车、潜伏车、CTU 或穿梭车组件。"
            };
            return $"已绑定{DisplayName(binding)}。右键轨道：添加 → 移动 / 机动。{extra}";
        }

        static string DedicatedMessage(Object binding)
        {
            if (binding == null)
            {
                return "还没有绑定组件。请绑定机械臂、透明度、开箱、缠膜或世界旋转锁定。" +
                       "车体和堆垛机请用移动轨。没绑定时，「添加」菜单里的片段是灰的。";
            }

            if (IsMovementActor(binding))
            {
                return $"当前绑定的是{DisplayName(binding)}，这是移动组件。请改绑到移动轨，" +
                       "或把本轨换成机械臂、显隐、开箱等专用组件。";
            }

            if (!IsDedicatedActor(binding))
            {
                return $"当前绑定的是{DisplayName(binding)}。专用轨只接受机械臂、显隐、开箱、缠膜或世界旋转锁定。";
            }

            return $"已绑定{DisplayName(binding)}。右键轨道，在「添加」里选对应片段。一条专用轨建议只放一种片段。";
        }

        public static string DisplayName(Object binding)
        {
            if (binding == null)
                return "空";
            return binding switch
            {
                ForkliftAnim => "叉车",
                LatentAgvAnim => "潜伏车",
                CtuAnim => "CTU",
                ShuttleAnim => "穿梭车",
                StackerAnim => "堆垛机",
                RobotArmAnim => "六轴机械臂",
                RobotArm5Anim => "五轴机械臂",
                FadeAnim => "透明度",
                BlinkAnim => "间隔显隐",
                ObjectSwitchAnim => "对象切换",
                SwingFlipAnim => "摇摆翻转",
                SequentialPositionAnim => "依次换位",
                PoseChangeAnimMax => "姿态改变",
                PoseChangeAnim => "姿态改变",
                OpenBoxAnim => "开箱",
                FilmWrapAnim => "缠膜",
                WorldRotationLockAnim => "世界旋转锁定",
                PathMoveActor => "路径移动",
                _ => binding.GetType().Name
            };
        }
    }
}
