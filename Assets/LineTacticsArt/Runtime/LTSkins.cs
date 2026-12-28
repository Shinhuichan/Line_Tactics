using UnityEngine;

namespace LineTacticsArt
{
    /// <summary>
    /// 스킨. 종족마다 하나를 고른다("" = 원래 모습, "xmas" = 크리스마스, "seol" = 설날, "summer" = 바캉스). 수치는 바뀌지 않는다.
    /// 고른 것은 PlayerPrefs "lt.skin.on.&lt;종족 번호&gt;" 에 있고 내 편(Player)에 적용된다.
    /// 해금 조건은 여기서 판단하지 않는다. 멀티에서 상대나 다른 자리의 선택은 Show 로 그 판에만 알린다.
    /// </summary>
    public static class Skins
    {
        public const string Christmas = "xmas", NewYear = "seol", Summer = "summer";
        public const float UnitMargin = 1.16f, BuildingMargin = 1.08f; // ArtSource/xmas.py, xmas_bld.py 와 같은 값

        /// <summary>스킨 이름 목록. 그림이 아직 없는 것도 있으니 Has 로 확인한다.</summary>
        public static readonly string[] All = { Christmas, NewYear, Summer };

        static readonly string[] chosen = new string[3];
        static float readAt = -1f;
        static readonly System.Collections.Generic.Dictionary<(string, UnitRace, bool), string> shown =
            new System.Collections.Generic.Dictionary<(string, UnitRace, bool), string>();

        public static string Key(UnitRace race) => "lt.skin.on." + (int)race;

        /// <summary>내가 그 종족에 고른 스킨.</summary>
        public static string On(UnitRace race)
        {
            // 유닛마다 매 프레임 묻는다. 다른 코드가 키를 직접 써도 곧 따라가게 잠깐만 기억한다.
            if (readAt < 0f || Time.unscaledTime - readAt > 0.5f)
            {
                readAt = Time.unscaledTime;
                for (int i = 0; i < chosen.Length; i++) chosen[i] = PlayerPrefs.GetString(Key((UnitRace)i), "");
            }
            return chosen[(int)race];
        }

        public static void Set(UnitRace race, string skin)
        {
            PlayerPrefs.SetString(Key(race), skin ?? "");
            PlayerPrefs.Save();
            readAt = -1f;
        }

        /// <summary>이 판에서 tag 편의 그 종족이 입을 스킨을 정한다. 저장하지 않는다.</summary>
        public static void Show(string tag, UnitRace race, string skin, bool mate = false) => shown[(tag, race, mate)] = skin ?? "";

        /// <summary>Show 로 알린 것을 모두 지운다. 다음 판을 시작하기 전에 부른다.</summary>
        public static void ClearShown() => shown.Clear();

        // 내가 배정한 BOT 은 내가 고른 스킨을 입는다(모든 모드). 멀티에서는 방장 화면의 BOT 자리가 그렇다.
        public static string Worn(string tag, UnitRace race, bool mate = false) =>
            shown.TryGetValue((tag, race, mate), out string skin) ? skin : MyBot(tag, mate) || tag == "Player" && !mate ? On(race) : "";

        static bool MyBot(string tag, bool mate)
        {
            if (Versus.Puppet) return false; // 손님·관전 화면은 방장의 선택을 모른다
            if (Versus.Hosting) return !Seats.Human[mate ? Seats.MateOf(tag) : Seats.Captain(tag)];
            return mate || tag == "Enemy";
        }

        /// <summary>그 스킨의 그림이 들어 있는지.</summary>
        public static bool Has(string skin, UnitRace race) => BuildingSprite(race, false, skin, 0) != null;

        /// <summary>미리보기용 유닛 그림. 방향 0 = 아래를 봄. 그림이 없으면 null.</summary>
        public static Sprite UnitSprite(UnitType type, string skin, Anim anim, int direction, int frame)
        {
            if (!Table.Find(type, out UnitSheet sheet)) return null;
            if (!string.IsNullOrEmpty(skin)) sheet = Dress(sheet, skin);
            return Library.Unit(sheet, anim, direction, frame);
        }

        /// <summary>미리보기용 군주 그림. 동작: 대기 Idle, 걷기 Walk, 공격 Attack, 기술 Special, 겁먹음 Scared, 달아남 Flee, 심심함 Idle2, 쓰러짐 Death.</summary>
        public static Sprite MonarchSprite(UnitRace race, string skin, Anim anim, int direction, int frame)
        {
            UnitSheet sheet = Table.Lord(race);
            if (!string.IsNullOrEmpty(skin)) sheet = Dress(sheet, skin);
            return Library.Unit(sheet, anim, direction, frame);
        }

        static readonly System.Collections.Generic.Dictionary<string, Sprite> portraits = new System.Collections.Generic.Dictionary<string, Sprite>();

        /// <summary>군주 초상(정보창, 옷장). 그림이 없으면 null.</summary>
        /// <summary>정보창에 띄울 스킨 초상. 스킨을 입지 않았거나 그림이 없으면 null(원래 초상을 쓴다).</summary>
        public static Sprite UnitPortrait(UnitController unit)
        {
            if (unit == null || unit.monarch) return null;
            string skin = Worn(unit.tag, unit.unitRace, LaneMap.Team && unit.mate);
            if (string.IsNullOrEmpty(skin) || !Table.Find(unit.unitType, out UnitSheet sheet)) return null;
            if (unit.unitType == UnitType.Skeleton && unit.isRangedUnit) sheet = Table.SkeletonArcher;
            string name = "LTArt/Icons/Unit_" + sheet.name + "_" + skin;
            if (!portraits.TryGetValue(name, out Sprite sprite) || sprite == null)
            {
                Texture2D tex = Resources.Load<Texture2D>(name);
                if (tex == null) return null;
                portraits[name] = sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            }
            return sprite;
        }

        public static Sprite MonarchPortrait(UnitRace race, string skin)
        {
            string name = "LTArt/Icons/Lord_" + Table.Lord(race).name + (string.IsNullOrEmpty(skin) ? "" : "_" + skin);
            if (!portraits.TryGetValue(name, out Sprite sprite) || sprite == null)
            {
                Texture2D tex = Resources.Load<Texture2D>(name);
                if (tex == null) return null;
                portraits[name] = sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            }
            return sprite;
        }

        /// <summary>미리보기용 왕성(outpost = false)과 거점 그림. 8장이 반복된다.</summary>
        public static Sprite BuildingSprite(UnitRace race, bool outpost, string skin, int frame)
        {
            PropSheet sheet = race == UnitRace.Demonic ? (outpost ? Table.HutDemonic : Table.CastleDemonic)
                : race == UnitRace.Angelic ? (outpost ? Table.HutAngelic : Table.CastleAngelic)
                : (outpost ? Table.HutHumanic : Table.CastleHumanic);
            if (!string.IsNullOrEmpty(skin)) sheet = Dress(sheet, skin);
            return Library.Building(sheet, frame);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { readAt = -1f; shown.Clear(); }

        /// <summary>잘라 둔 초상과 정면 그림을 놓는다(LTMemory).</summary>
        internal static void Release() { portraits.Clear(); fronts.Clear(); }

        // 옷장용 정면 그림(낮은 카메라). 동작 하나가 한 줄이고 ArtSource/front.py 가 굽는다.
        const float FrontElevation = 10f, FrontMargin = 1.16f;
        static readonly System.Collections.Generic.Dictionary<string, Sprite[]> fronts = new System.Collections.Generic.Dictionary<string, Sprite[]>();

        /// <summary>유닛의 정면 모습. 그림이 없으면 null.</summary>
        public static Sprite FrontSprite(UnitType type, string skin, Anim anim, int frame) =>
            Table.Find(type, out UnitSheet sheet) ? Front(sheet, skin, anim, frame) : null;

        /// <summary>군주의 정면 모습. 그림이 없으면 null.</summary>
        public static Sprite MonarchFront(UnitRace race, string skin, Anim anim, int frame) => Front(Table.Lord(race), skin, anim, frame);

        static Sprite Front(UnitSheet sheet, string skin, Anim anim, int frame)
        {
            string path = "LTArt/Front/" + (string.IsNullOrEmpty(skin) ? "" : Folder(skin)) + sheet.name + "_" + anim.ToString().ToLowerInvariant();
            if (!fronts.TryGetValue(path, out Sprite[] frames) || (frames != null && frames[0] == null))
            {
                Texture2D tex = Resources.Load<Texture2D>(path);
                frames = null;
                if (tex != null)
                {
                    int count = Library.Frames[(int)anim];
                    float w = (float)tex.width / count;
                    float ortho = sheet.ortho * FrontMargin;
                    var pivot = new Vector2(0.5f, 0.5f - sheet.centerZ * Mathf.Cos(FrontElevation * Mathf.Deg2Rad) / ortho);
                    frames = new Sprite[count];
                    for (int i = 0; i < count; i++)
                        frames[i] = Sprite.Create(tex, new Rect(i * w, 0, w, tex.height), pivot, w / ortho, 0, SpriteMeshType.FullRect);
                }
                fronts[path] = frames;
            }
            return frames == null ? null : frames[Mathf.Clamp(frame, 0, frames.Length - 1)];
        }

        public static string Folder(string skin) => skin == Christmas ? "Xmas/" : skin == NewYear ? "Seol/" : skin == Summer ? "Summer/" : "";

        internal static UnitSheet Dress(UnitSheet s, string skin) =>
            new UnitSheet(Folder(skin) + s.name, s.ortho * (Table.IsLord(s.name) ? 1f : UnitMargin), s.centerZ, s.prefabScale, s.worldScale);

        internal static PropSheet Dress(PropSheet s, string skin) => new PropSheet(Folder(skin) + s.name, s.ortho * BuildingMargin, s.centerZ);
    }
}
