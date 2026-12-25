using System.Collections.Generic;
using LineTacticsArt;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 프로필 고르는 화면. 로비가 다시 그릴 때마다 새로 만든다.
public static class ProfileUI
{
    public static int Stamp { get; private set; }
    private static int race = -1;

    public static void Draw(RectTransform panel, UnityEngine.Events.UnityAction back)
    {
        Angelic.Install(); // 로비에서는 엔젤릭 병사 목록이 아직 없을 수 있다
        if (race < 0) race = Profile.ChosenRace;
        Ltk.Text(panel, 30f, 18f, 1540f, 52f, "프로필 아이콘", 44f, Ltk.Ink, TextAlignmentOptions.Center);
        for (int i = 0; i < 3; i++)
        {
            int r = i;
            Ltk.Button(panel, 450f + i * 190f, 84f, 180f, 60f, Modes.RaceName(i), race == i ? Ltk.Gold : Ltk.Card, Ltk.Ink,
                       () => { race = r; Stamp++; }, 28f);
        }

        Ltk.Box(panel, 40f, 170f, 360f, 510f, Ltk.Shade);
        Picture(panel, 70f, 200f, 300f, Profile.Current);
        Ltk.Text(panel, 40f, 520f, 360f, 40f, "지금 프로필", 28f, Ltk.Cream, TextAlignmentOptions.Center);
        Ltk.Text(panel, 60f, 570f, 320f, 90f, "옷장에서 스킨을 바꾸면\n그림도 바뀝니다", 22f, Ltk.Cream, TextAlignmentOptions.Center);

        var entries = new List<(string id, string name)> { (Profile.Lord((UnitRace)race), "군주 " + Protect.MonarchName((UnitRace)race)) };
        if (SpawnManager.I != null)
            foreach (var u in SpawnManager.I.UnitsOf((UnitRace)race))
                if (u != null && Table.Find(u.type, out var sheet)) entries.Add(("Unit_" + sheet.name, u.unitName));

        Ltk.Box(panel, 420f, 170f, 1140f, 510f, Ltk.Shade);
        int perRow = Mathf.Max(7, (entries.Count + 2) / 3);
        float cell = 1120f / perRow, size = Mathf.Min(cell - 12f, 124f);
        for (int i = 0; i < entries.Count; i++)
        {
            var (id, name) = entries[i];
            float x = 430f + i % perRow * cell, y = 180f + i / perRow * 166f;
            bool picked = Profile.Chosen == id;
            var button = Ltk.Button(panel, x + (cell - size - 8f) / 2f, y, size + 8f, size + 8f, "", picked ? Ltk.Gold : Ltk.Card, Ltk.Ink,
                                    () => { Profile.Choose(id, race); Stamp++; });
            Picture(button.transform, 4f, 4f, size, Profile.Dressed(id, race));
            Ltk.Text(panel, x, y + size + 10f, cell, 28f, name, 20f, Ltk.Cream, TextAlignmentOptions.Center);
        }
        Ltk.Button(panel, 1340f, 700f, 220f, 70f, "← 뒤로", Ltk.Card, Ltk.Ink, back, 26f);
    }

    public static void Picture(Transform parent, float x, float y, float size, string id)
    {
        var image = Ltk.Box(parent, x, y, size, size, Color.white, false);
        image.sprite = Profile.Face(id);
        image.preserveAspect = true;
        image.raycastTarget = false;
    }
}
