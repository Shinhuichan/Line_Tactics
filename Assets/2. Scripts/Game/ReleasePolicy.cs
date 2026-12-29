using System;
using System.Globalization;

public static class ReleasePolicy
{
    public const string Repository = "Shinhuichan/Line_Tactics";
    public const string Apk = "LineTactics.apk", Zip = "LineTactics-Windows-x64.zip";
    public const string AndroidTag = "apk-", WindowsTag = "win-";
    [Serializable] public class Page { public Release[] items; }
    [Serializable] public class Asset { public string name, browser_download_url, state; public long size; }
    [Serializable] public class Release
    {
        public string tag_name, body;
        public bool draft, prerelease;
        public Asset[] assets;
    }

    public static int Number(string tag)
    {
        if (tag == null || !(tag.StartsWith(AndroidTag, StringComparison.Ordinal) ||
                             tag.StartsWith(WindowsTag, StringComparison.Ordinal))) return 0;
        return int.TryParse(tag.Substring(AndroidTag.Length), NumberStyles.None,
            CultureInfo.InvariantCulture, out int n) && n > 0 ? n : 0;
    }

    public static int Next(int minutes, int previous, Release[] releases)
    {
        foreach (var r in releases) previous = Math.Max(previous, Number(r?.tag_name));
        int value = Math.Max(minutes, checked(previous + 1));
        if (value <= 0 || value > 2100000000) throw new OverflowException("배포 번호 범위 초과");
        return value;
    }

    public static void Select(Release[] releases, bool windows, ref int best, ref string url, ref string note)
    {
        if (releases == null) return;
        string filename = windows ? Zip : Apk;
        foreach (var r in releases)
        {
            int n = Number(r?.tag_name);
            if (n <= best || r.draft || r.prerelease || r.assets == null ||
                (!windows && !r.tag_name.StartsWith(AndroidTag, StringComparison.Ordinal))) continue;
            string expected = $"https://github.com/{Repository}/releases/download/{r.tag_name}/{filename}";
            foreach (var a in r.assets)
            {
                if (a?.name != filename || a.state != "uploaded" || a.size <= 0 ||
                    a.browser_download_url != expected) continue;
                best = n;
                url = expected;
                note = r.body;
                break;
            }
        }
    }
}
