// 휴대폰 빌드에 같은 공유기 통신에 필요한 항목을 넣는다.
#if UNITY_ANDROID
using System.IO;
using UnityEditor.Android;

public class MobileBuildAndroid : IPostGenerateGradleAndroidProject
{
    public int callbackOrder => 0;

    public void OnPostGenerateGradleAndroidProject(string path)
    {
        string manifest = Path.Combine(path, "src/main/AndroidManifest.xml");
        if (!File.Exists(manifest)) return;
        string text = File.ReadAllText(manifest);
        if (text.Contains("android.permission.ACCESS_LOCAL_NETWORK")) return;
        int end = text.LastIndexOf("</manifest>", System.StringComparison.Ordinal);
        if (end < 0) return;
        File.WriteAllText(manifest, text.Insert(end, "  <uses-permission android:name=\"android.permission.ACCESS_LOCAL_NETWORK\" />\n"));
    }
}
#endif

#if UNITY_IOS
public static class MobileBuildIos
{
    [UnityEditor.Callbacks.PostProcessBuild]
    public static void AddLocalNetworkText(UnityEditor.BuildTarget target, string path)
    {
        if (target != UnityEditor.BuildTarget.iOS) return;
        string file = System.IO.Path.Combine(path, "Info.plist");
        var plist = new UnityEditor.iOS.Xcode.PlistDocument();
        plist.ReadFromFile(file);
        plist.root.SetString("NSLocalNetworkUsageDescription", "같은 Wi-Fi의 친구와 대전하기 위해 필요합니다.");
        plist.WriteToFile(file);
    }
}
#endif
