using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace LineTacticsArt
{
    /// <summary>
    /// 앱 아이콘(AppIcon 폴더, ArtSource/appicon.py)을 Player Settings 에 넣는다.
    /// 기본 아이콘이 비어 있을 때 한 번 저절로 넣고, 메뉴로 다시 넣을 수 있다.
    /// </summary>
    static class LTAppIcon
    {
        const string Folder = "Assets/LineTacticsArt/AppIcon/";

        [InitializeOnLoadMethod]
        static void Auto() => EditorApplication.delayCall += () =>
        {
            foreach (Texture2D t in PlayerSettings.GetIcons(NamedBuildTarget.Unknown, IconKind.Any))
                if (t != null) return; // 이미 정한 아이콘은 덮지 않는다
            Apply();
        };

        [MenuItem("LineTactics Art/앱 아이콘 적용")]
        static void Apply()
        {
            Texture2D icon = Load("icon"), round = Load("round"), back = Load("background"), front = Load("foreground");
            if (icon == null || round == null || back == null || front == null) return;

            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);

            // Android 빌드 모듈이 없으면 종류 목록이 비어 있고, 기본 아이콘만 들어간다.
            foreach (PlatformIconKind kind in PlayerSettings.GetSupportedIconKinds(NamedBuildTarget.Android))
            {
                PlatformIcon[] slots = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, kind);
                foreach (PlatformIcon slot in slots)
                {
                    if (slot.maxLayerCount >= 2) slot.SetTextures(back, front); // 적응형: 배경, 앞 그림
                    else slot.SetTextures(kind.ToString().Contains("Round") ? round : icon);
                }
                PlayerSettings.SetPlatformIcons(NamedBuildTarget.Android, kind, slots);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[LineTacticsArt] 앱 아이콘을 넣었습니다.");
        }

        static Texture2D Load(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + name + ".png");
    }
}
