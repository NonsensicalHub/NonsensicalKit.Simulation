using System;
using CineShot.Core;
using UnityEditor;
using UnityEngine;

namespace CineShot.Editor
{
    static class ShotPositionClipboard
    {
        const string k_Key = "CineShot.PoseClipboard";

        [Serializable]
        public class Data
        {
            public bool valid;
            public Vector3 position;
            public Quaternion rotation;
        }

        public static Data Get()
        {
            string json = SessionState.GetString(k_Key, string.Empty);
            if (string.IsNullOrEmpty(json))
                return new Data();
            var data = JsonUtility.FromJson<Data>(json);
            if (data == null)
                return new Data();
            return data;
        }

        public static void Set(in CameraPose pose)
        {
            Quaternion rot = pose.Rotation;
            if (rot.x == 0f && rot.y == 0f && rot.z == 0f && rot.w == 0f)
                rot = Quaternion.identity;
            var data = new Data
            {
                valid = true,
                position = pose.Position,
                rotation = rot
            };
            SessionState.SetString(k_Key, JsonUtility.ToJson(data));
        }

        public static string Format(Data data)
        {
            if (data == null || !data.valid)
                return "未复制镜头位置";
            return string.Format("已复制  {0:0.00}, {1:0.00}, {2:0.00}", data.position.x, data.position.y, data.position.z);
        }
    }
}
