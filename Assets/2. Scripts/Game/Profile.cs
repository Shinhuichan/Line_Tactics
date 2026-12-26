using System.Collections.Generic;
using LineTacticsArt;
using UnityEngine;

// 프로필 아이콘: 유닛이나 군주 그림 하나를 고른다. 그 종족에 착용한 스킨에 맞춰 그림이 바뀐다.
// id는 그림 파일 이름(Unit_Swordman, Lord_King_xmas)이라 그대로 상대에게 보낼 수 있다.
public static class Profile
{
    private const string KEY = "lt.profile", RACE = "lt.profile.race", DEFAULT = "Lord_King";

    public static string Chosen => PlayerPrefs.GetString(KEY, DEFAULT);
    public static int ChosenRace => PlayerPrefs.GetInt(RACE, 0);

    public static void Choose(string plain, int race)
    {
        PlayerPrefs.SetString(KEY, plain);
        PlayerPrefs.SetInt(RACE, race);
        PlayerPrefs.Save();
    }

    public static string Dressed(string plain, int race)
    {
        string skin = Skins.On((UnitRace)race);
        return skin.Length == 0 ? plain : plain + "_" + skin;
    }

    public static string Current => Dressed(Chosen, ChosenRace);
    public static string Lord(UnitRace race) => "Lord_" + Table.Lord(race).name;

    private static readonly Dictionary<string, Texture2D> pictures = new Dictionary<string, Texture2D>();

    private static Texture2D Load(string id)
    {
        if (pictures.TryGetValue(id, out var found) && found != null) return found;
        var texture = Resources.Load<Texture2D>("LTArt/Icons/" + id);
        if (texture != null) pictures[id] = texture;
        return texture;
    }

    // 모르는 id면 기본 그림. 스킨 그림이 아직 없으면 원래 모습.
    public static Texture2D Picture(string id)
    {
        if (string.IsNullOrEmpty(id) || id.Length > 40 || !(id.StartsWith("Unit_") || id.StartsWith("Lord_"))) return Load(DEFAULT);
        var texture = Load(id);
        if (texture == null && (id.EndsWith("_xmas") || id.EndsWith("_seol") || id.EndsWith("_summer"))) texture = Load(id.Substring(0, id.LastIndexOf('_')));
        return texture != null ? texture : Load(DEFAULT);
    }

    private static readonly Dictionary<Texture2D, Sprite> faces = new Dictionary<Texture2D, Sprite>();

    public static Sprite Face(string id)
    {
        var texture = Picture(id);
        if (texture == null) return null;
        if (!faces.TryGetValue(texture, out var sprite) || sprite == null)
            faces[texture] = sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f), 100f);
        return sprite;
    }
}
