#if UNITY_EDITOR && UNITY_ANDROID
using System.IO;
using System.Xml;
using UnityEditor.Android;
using UnityEngine;

// APK를 만들 때 시작 화면(Activity)을 작은 창을 지원하는 PipActivity로 바꾼다.
public class PipManifest : IPostGenerateGradleAndroidProject
{
    private const string FROM = "com.unity3d.player.UnityPlayerGameActivity", TO = "com.linetactics.PipActivity";
    private const string ANDROID = "http://schemas.android.com/apk/res/android";

    public int callbackOrder => 100;

    public void OnPostGenerateGradleAndroidProject(string path)
    {
        string file = Path.Combine(path, "src/main/AndroidManifest.xml");
        if (!File.Exists(file)) return;
        var xml = new XmlDocument();
        xml.Load(file);
        bool found = false;
        foreach (XmlElement activity in xml.GetElementsByTagName("activity"))
        {
            string name = activity.GetAttribute("name", ANDROID);
            if (name != FROM && name != TO) continue;
            activity.SetAttribute("name", ANDROID, TO);
            activity.SetAttribute("supportsPictureInPicture", ANDROID, "true");
            found = true;
        }
        if (found) xml.Save(file);
        else Debug.LogWarning("작은 창: 시작 Activity를 찾지 못해 넣지 않았습니다");
    }
}
#endif
