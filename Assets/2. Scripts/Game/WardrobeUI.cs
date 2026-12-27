using System.Collections.Generic;
using LineTacticsArt;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 옷장: 종족마다 스킨을 착용하거나 벗고, 유닛과 건물의 움직임을 미리 본다. 잠긴 스킨도 볼 수 있고 착용만 막는다.
public class WardrobeUI : MonoBehaviour
{
    public static int Stamp { get; private set; } // 고른 것이 바뀌면 로비가 다시 그린다
    private static int race;
    private static string look = Skins.Christmas; // 지금 미리 보는 것
    private static Anim motion = Anim.Walk;
    private static int lordMotion = -1; // 군주 전용 동작. -1이면 위에서 고른 동작을 따른다
    private Image lord;
    // 모형 1칸이 옷장에서 차지하는 길이. 그림 칸의 넓이가 유닛마다 달라, 칸에 맞춰 늘리면 크기가 제멋대로가 된다.
    private const float UNIT_PIXELS = 50f, ROW = 258f, FEET = 186f;
    private const float MONARCH_SCALE = 1.6f; // Protect 에서 군주를 키우는 배율
    private readonly List<Vector2> feet = new List<Vector2>(); // units 와 같은 순서의 발 자리

    private static readonly (string name, Anim anim)[] LordMotions =
        { ("겁먹음", Anim.Scared), ("도주", Anim.Flee), ("심심함", Anim.Idle2), ("기술", Anim.Special) };

    private readonly List<(Image image, UnitType type)> units = new List<(Image, UnitType)>();
    private readonly List<(Image image, bool outpost)> buildings = new List<(Image, bool)>();

    private static string SkinName(string skin) => skin == Skins.Christmas ? "크리스마스" : skin == Skins.NewYear ? "설날" : skin == Skins.Summer ? "바캉스" : "기본";

    private static bool Unlocked(int r, string skin) =>
        skin == "" || (skin == Skins.Christmas ? Modes.Cleared(r) : skin == Skins.Summer ? Achievements.SummerEarned : Protect.SkinEarned(r));

    private static string Condition(string skin) =>
        skin == Skins.Christmas ? "이 종족으로 원정 완료" : skin == Skins.Summer ? $"업적 모두 달성 ({Achievements.Count}/{Achievements.All.Length})" : "\"나를 지켜라!\"에서 이 종족으로 마지막 공세 막아내기";

    private static void Changed() => Stamp++;

    public static void Draw(RectTransform panel, UnityEngine.Events.UnityAction back)
    {
        Angelic.Install(); // 로비에서는 경기를 시작하기 전이라 엔젤릭 병사 목록이 아직 없을 수 있다
        var view = panel.gameObject.AddComponent<WardrobeUI>();
        Achievements.Sync();
        Ltk.Text(panel, 30f, 18f, 1540f, 52f, "옷장", 44f, Ltk.Ink, TextAlignmentOptions.Center);
        for (int i = 0; i < 3; i++)
        {
            int r = i;
            Ltk.Button(panel, 40f + i * 190f, 84f, 180f, 60f, Modes.RaceName(i), race == i ? Ltk.Gold : Ltk.Card, Ltk.Ink,
                       () => { race = r; Changed(); }, 28f);
        }
        var chosen = (UnitRace)race;
        string worn = Skins.On(chosen);
        string[] skins = { "", Skins.Christmas, Skins.NewYear, Skins.Summer };
        for (int i = 0; i < skins.Length; i++)
        {
            string skin = skins[i];
            string state = worn == skin ? "착용 중" : !Unlocked(race, skin) ? "잠김" : skin != "" && !Skins.Has(skin, chosen) ? "준비 중" : "보유";
            var tab = Ltk.Button(panel, 624f + i * 236f, 84f, 228f, 60f, $"{SkinName(skin)} · {state}", look == skin ? Ltk.Gold : Ltk.Card, Ltk.Ink,
                                 () => { look = skin; Changed(); }, 24f);
            // 긴 이름("크리스마스 · 착용 중")은 두 줄로 넘치지 않게 한 줄에 맞춰 글씨를 조금 줄인다.
            tab.GetComponentInChildren<TextMeshProUGUI>().textWrappingMode = TextWrappingModes.NoWrap;
        }

        // 유닛: 그 종족 전원을 두 줄로 세운다.
        bool drawn = look == "" || Skins.Has(look, chosen);
        var roster = SpawnManager.I != null ? SpawnManager.I.UnitsOf(chosen).FindAll(u => u != null) : new List<UnitData>();
        int perRow = Mathf.Max(7, (roster.Count + 1) / 2);
        float cell = 860f / perRow;
        Ltk.Box(panel, 40f, 160f, 880f, 520f, Ltk.Shade);
        if (!drawn) Ltk.Text(panel, 60f, 390f, 840f, 50f, $"{SkinName(look)} 스킨 그림은 준비 중입니다", 36f, Ltk.Ink, TextAlignmentOptions.Center);
        for (int i = 0; drawn && i < roster.Count; i++)
        {
            float x = 50f + i % perRow * cell, y = 175f + i / perRow * ROW;
            // 크기와 위치는 그림이 정해진 뒤 Update 에서 실제 게임의 비율대로 맞춘다.
            view.units.Add((Picture(panel, x, y, cell, ROW), roster[i].type));
            view.feet.Add(new Vector2(x + cell * 0.5f, y + FEET));
            Ltk.Text(panel, x, y + 212f, cell, 30f, roster[i].unitName, 20f, Ltk.Ink, TextAlignmentOptions.Center);
        }

        // 군주: 유닛 그림이 아직 없는 스킨도 군주는 볼 수 있다.
        Ltk.Box(panel, 932f, 160f, 256f, 520f, Ltk.Shade);
        view.lord = Picture(panel, 850f, 140f, 420f, 420f);
        Ltk.Text(panel, 932f, 510f, 256f, 40f, Protect.MonarchName(chosen), 24f, Ltk.Ink, TextAlignmentOptions.Center);
        Ltk.Button(panel, 952f, 590f, 216f, 64f, lordMotion < 0 ? "군주 동작 보기" : LordMotions[lordMotion].name, Ltk.Card, Ltk.Ink,
                   () => { lordMotion = lordMotion + 1 >= LordMotions.Length ? -1 : lordMotion + 1; Changed(); }, 24f);

        // 건물: 본진과 거점
        Ltk.Box(panel, 1200f, 160f, 360f, 520f, Ltk.Shade);
        if (drawn)
        {
            // 그림이 정사각이라 칸도 정사각이어야 가운데에 온다(그림은 칸의 왼쪽 위 기준으로 줄어든다).
            view.buildings.Add((Picture(panel, 1255f, 170f, 250f, 250f), false));
            view.buildings.Add((Picture(panel, 1280f, 430f, 200f, 200f), true));
            Ltk.Text(panel, 1200f, 636f, 360f, 30f, "본진과 거점", 20f, Ltk.Ink, TextAlignmentOptions.Center);
        }

        (string name, Anim anim)[] motions = { ("대기", Anim.Idle), ("걷기", Anim.Walk), ("공격", Anim.Attack), ("쓰러짐", Anim.Death) };
        for (int i = 0; i < motions.Length; i++)
        {
            var anim = motions[i].anim;
            Ltk.Button(panel, 40f + i * 170f, 700f, 160f, 56f, motions[i].name, motion == anim ? Ltk.Gold : Ltk.Card, Ltk.Ink,
                       () => { motion = anim; lordMotion = -1; Changed(); }, 24f);
        }

        bool can = Unlocked(race, look) && drawn && worn != look;
        string words = worn == look ? (look == "" ? "기본 모습 착용 중" : "착용 중 (기본을 고르면 벗습니다)")
                     : !Unlocked(race, look) ? "잠김: " + Condition(look) : !drawn ? "그림 준비 중" : look == "" ? "스킨 벗기" : "착용하기";
        var wear = look;
        Ltk.Button(panel, 760f, 700f, 560f, 70f, words, can ? Ltk.Gold : Ltk.Shade, Ltk.Ink,
                   can ? () => { Skins.Set((UnitRace)race, wear); Changed(); } : (UnityEngine.Events.UnityAction)null, 28f);
        Ltk.Button(panel, 1340f, 700f, 220f, 70f, "← 뒤로", Ltk.Card, Ltk.Ink, back, 26f);
        view.Update();
    }

    private static Image Picture(Transform panel, float x, float y, float width, float height)
    {
        var image = Ltk.Box(panel, x, y, width, height, Color.white, false);
        image.preserveAspect = true;
        image.raycastTarget = false;
        return image;
    }

    // 게임 안과 같은 비율로 세우고 발을 같은 줄에 맞춘다.
    private static void Stand(RectTransform rect, Sprite sprite, float world, Vector2 foot)
    {
        float size = UNIT_PIXELS * world * sprite.bounds.size.x;
        rect.pivot = new Vector2(sprite.pivot.x / sprite.rect.width, sprite.pivot.y / sprite.rect.height);
        rect.sizeDelta = new Vector2(size, size);
        rect.anchoredPosition = new Vector2(foot.x, -foot.y);
    }

    private void Update()
    {
        float time = Time.unscaledTime;
        for (int i = 0; i < units.Count; i++)
        {
            var (image, type) = units[i];
            if (image == null) continue;
            var anim = motion;
            int frame = (int)(time * Library.Fps[(int)anim]) % Library.Frames[(int)anim];
            // 옷장에서는 얼굴이 보이는 정면 그림을 쓰고, 없으면 게임 그림의 아래 방향을 쓴다.
            var sprite = Skins.FrontSprite(type, look, anim, frame) ?? Skins.UnitSprite(type, look, anim, 0, frame);
            // 그 동작이 없는 유닛은 대기 모습으로 둔다.
            if (sprite == null) sprite = Skins.UnitSprite(type, look, Anim.Idle, 0, (int)(time * Library.Fps[0]) % Library.Frames[0]);
            image.sprite = sprite;
            image.enabled = sprite != null;
            if (sprite != null) Stand(image.rectTransform, sprite, Table.Find(type, out UnitSheet sheet) ? sheet.worldScale : 1f, feet[i]);
        }
        if (lord != null)
        {
            var anim = lordMotion < 0 ? motion : LordMotions[lordMotion].anim;
            int step = (int)(time * Library.Fps[(int)anim]) % Library.Frames[(int)anim];
            var sprite = Skins.MonarchFront((UnitRace)race, look, anim, step) ?? Skins.MonarchSprite((UnitRace)race, look, anim, 0, step);
            lord.sprite = sprite;
            lord.enabled = sprite != null;
            if (sprite != null) Stand(lord.rectTransform, sprite, MONARCH_SCALE, new Vector2(1060f, 465f));
        }
        foreach (var (image, outpost) in buildings)
        {
            if (image == null) continue;
            var sprite = Skins.BuildingSprite((UnitRace)race, outpost, look, (int)(time * 8f) % 8);
            image.sprite = sprite;
            image.enabled = sprite != null;
        }
    }
}
