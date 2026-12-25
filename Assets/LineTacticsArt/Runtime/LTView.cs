using UnityEngine;

namespace LineTacticsArt
{
    /// <summary>
    /// 카메라를 z 축으로 돌려도(가로 맵) 그림이 화면에 똑바로 서도록 화면의 방향을 알려 준다.
    /// 각도가 0 이면 월드 방향과 같다.
    /// </summary>
    static class View
    {
        static Camera camera_;

        public static float Roll
        {
            get
            {
                if (camera_ == null || !camera_.isActiveAndEnabled) camera_ = Camera.main;
                return camera_ != null ? camera_.transform.eulerAngles.z : 0f;
            }
        }

        public static Quaternion Rotation => Quaternion.Euler(0f, 0f, Roll);
        public static Vector3 Up => Rotation * Vector3.up;
        public static Vector3 Right => Rotation * Vector3.right;

        /// <summary>전장의 안개에 가려 지금 보는 편에게 안 보이는 자리인지.</summary>
        public static bool Fogged(Vector3 position)
        {
            int viewer = FogView.Active ? 0 : Spectator.Active ? FogView.Watching : -1;
            return viewer >= 0 && FogOfWar.Enabled && !FogOfWar.Sees(viewer, position);
        }

        /// <summary>화면에서 아래쪽일수록 앞에 오게 하는 깊이 값.</summary>
        public static float Depth(Vector3 position) => Vector3.Dot(position, Up) * 0.002f;
    }
}
