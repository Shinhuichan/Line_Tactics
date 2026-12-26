using System.Collections.Generic;
using UnityEngine;

namespace LineTacticsArt
{
    /// <summary>
    /// 대전 준비(VS) 화면 그림. 군주가 한 번 등장한 뒤 자세를 잡고 계속 움직인다.
    /// 시간은 호출하는 쪽에서 "이 군주를 고른 뒤 지난 초(unscaled)"를 넘긴다.
    /// </summary>
    public static class Stage
    {
        public const int PoseFrames = 12, IntroFrames = 10;
        public const float PoseFps = 9f, IntroFps = 16f;
        /// <summary>그림 안에서 발밑의 높이(아래에서부터 비율).</summary>
        public const float Foot = 0.186f;

        static readonly Dictionary<string, Sprite[]> sheets = new Dictionary<string, Sprite[]>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void Reset() => sheets.Clear();

        /// <summary>배경(1920x1080). 왼쪽 파랑, 오른쪽 빨강, 경계는 x=740 부근이라 오른쪽에 설정 창을 둘 수 있다.</summary>
        public static Texture2D Backdrop => Resources.Load<Texture2D>("LTArt/Stage/backdrop");
        public static Texture2D Vs => Resources.Load<Texture2D>("LTArt/Stage/vs");
        /// <summary>발밑에 깔 타원 그림자(4:1).</summary>
        public static Texture2D Shadow => Resources.Load<Texture2D>("LTArt/Stage/shadow");

        /// <summary>등장 뒤 자세 반복. 그림이 없으면 null.</summary>
        public static Sprite Monarch(UnitRace race, string skin, float since)
        {
            float intro = IntroFrames / IntroFps;
            if (since < intro) return Frame(race, skin, "intro", 5, 2, Mathf.Clamp((int)(since * IntroFps), 0, IntroFrames - 1));
            return Frame(race, skin, "pose", 4, 3, (int)((since - intro) * PoseFps) % PoseFrames);
        }

        /// <summary>OnGUI 화면용. box 는 정사각형을 권장. 오른쪽 편은 mirror 로 마주 보게 한다.</summary>
        public static void Draw(Rect box, UnitRace race, string skin, float since, bool mirror)
        {
            Sprite s = Monarch(race, skin, since);
            if (s == null) return;
            Texture2D shadow = Shadow;
            float footY = box.yMax - box.height * Foot;
            if (shadow != null) GUI.DrawTexture(new Rect(box.center.x - box.width * 0.24f, footY - box.width * 0.06f, box.width * 0.48f, box.width * 0.12f), shadow);
            Rect r = s.textureRect, uv = new Rect(r.x / s.texture.width, r.y / s.texture.height, r.width / s.texture.width, r.height / s.texture.height);
            if (mirror) uv = new Rect(uv.xMax, uv.y, -uv.width, uv.height);
            GUI.DrawTextureWithTexCoords(box, s.texture, uv);
        }

        static Sprite Frame(UnitRace race, string skin, string kind, int columns, int rows, int frame)
        {
            string path = "LTArt/Stage/" + Table.Lord(race).name + (string.IsNullOrEmpty(skin) ? "" : "_" + skin) + "_" + kind;
            if (!sheets.TryGetValue(path, out Sprite[] frames) || (frames != null && frames[0] == null))
            {
                Texture2D tex = Resources.Load<Texture2D>(path);
                frames = null;
                if (tex != null)
                {
                    float w = (float)tex.width / columns, h = (float)tex.height / rows;
                    frames = new Sprite[columns * rows];
                    for (int i = 0; i < frames.Length; i++)
                        frames[i] = Sprite.Create(tex, new Rect(i % columns * w, tex.height - (i / columns + 1) * h, w, h),
                            new Vector2(0.5f, Foot), 100f, 0, SpriteMeshType.FullRect);
                }
                sheets[path] = frames;
            }
            return frames == null ? null : frames[frame];
        }
    }
}
