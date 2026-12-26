using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace LineTacticsArt.EditorTools
{
    /// <summary>시트가 줄어들거나 압축되지 않도록 가져오기 설정을 맞춘다.</summary>
    public sealed class ImportSettings : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.Contains("/LineTacticsArt/Resources/")) return;
            var importer = (TextureImporter)assetImporter;
            bool icon = assetPath.Contains("/Icons/");
            bool symbol = assetPath.Contains("/Symbols/");
            importer.textureType = icon ? TextureImporterType.Sprite : TextureImporterType.Default;
            if (icon) importer.spriteImportMode = SpriteImportMode.Single;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.maxTextureSize = 8192;
            bool ground = assetPath.Contains("/Ground/") || assetPath.EndsWith("/Area/dash.png");
            if (ground) importer.wrapMode = TextureWrapMode.Repeat;
            bool raw = assetPath.Contains("/UI/") || assetPath.Contains("/Fx/") || symbol || ground;
            importer.textureCompression = raw ? TextureImporterCompression.Uncompressed : TextureImporterCompression.CompressedHQ;

            // 휴대폰: 원본 크기 그대로면 그림만 10GB가 넘어 빌드가 메모리 부족으로 죽는다. 크기는 2048까지 줄인다.
            // 유닛 시트는 수가 많아 압축 칸을 크게(8x8) 잡는다. 1024·6x6 은 화면에서 흐렸다.
            if (raw) return;
            var phone = importer.GetPlatformTextureSettings("Android");
            phone.overridden = true;
            phone.maxTextureSize = 2048;
            phone.format = assetPath.Contains("/Units/") ? TextureImporterFormat.ASTC_8x8 : TextureImporterFormat.ASTC_6x6;
            importer.SetPlatformTextureSettings(phone);
        }
    }

    /// <summary>
    /// 메뉴를 눌렀을 때만 유닛, 업그레이드, 건물 데이터의 아이콘 칸을 새 아이콘으로 바꾼다.
    /// 되돌리려면 git 으로 Assets/0. Dates 를 복원하면 된다.
    /// </summary>
    public static class IconApplier
    {
        static readonly Dictionary<string, string> upgradeFiles = new Dictionary<string, string>
        {
            { "Upgrade_GiantGrowth_1", "Upgrade_GiantGrowth" },
            { "Upgrade_SkirmisherFrenzy", "Upgrade_Frenzy" },
        };

        [MenuItem("LineTactics Art/크리스마스 스킨 켜기 (시험용)")]
        static void XmasOn() => Xmas(true);

        [MenuItem("LineTactics Art/크리스마스 스킨 끄기 (시험용)")]
        static void XmasOff() => Xmas(false);

        [MenuItem("LineTactics Art/설날 스킨 켜기 (시험용)")]
        static void SeolOn()
        {
            foreach (UnitRace race in System.Enum.GetValues(typeof(UnitRace))) Skins.Set(race, Skins.NewYear);
            Debug.Log("설날 스킨을 켰습니다. 내 편에 적용됩니다. 끄기는 '크리스마스 스킨 끄기'입니다.");
        }

        static void Xmas(bool on)
        {
            foreach (UnitRace race in System.Enum.GetValues(typeof(UnitRace))) Skins.Set(race, on ? Skins.Christmas : "");
            Debug.Log(on ? "크리스마스 스킨을 켰습니다. 내 편에 적용됩니다." : "크리스마스 스킨을 껐습니다.");
        }

        [MenuItem("LineTactics Art/새 아이콘 적용")]
        static void Apply()
        {
            int changed = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:UnitData"))
            {
                var data = AssetDatabase.LoadAssetAtPath<UnitData>(AssetDatabase.GUIDToAssetPath(guid));
                if (AssetDatabase.GUIDToAssetPath(guid).Contains("/Constructions/")) continue; // 건물은 아래에서
                if (data == null || !Table.Units.TryGetValue(data.type, out UnitSheet sheet)) continue;
                var icon = Resources.Load<Sprite>($"LTArt/Icons/Unit_{sheet.name}");
                if (icon == null) continue;
                data.icon = icon;
                EditorUtility.SetDirty(data);
                changed++;
            }
            foreach (string guid in AssetDatabase.FindAssets("t:UpgradeData"))
            {
                var data = AssetDatabase.LoadAssetAtPath<UpgradeData>(AssetDatabase.GUIDToAssetPath(guid));
                if (data == null) continue;
                string file = upgradeFiles.TryGetValue(data.name, out string mapped) ? mapped : data.name;
                var icon = Resources.Load<Sprite>($"LTArt/Icons/{file}");
                if (icon == null) { Debug.LogWarning($"아이콘 없음: {data.name}"); continue; }
                data.icon = icon;
                EditorUtility.SetDirty(data);
                changed++;
            }
            // 건물도 UnitData 라서 Constructions 폴더로 가려낸다.
            foreach (string guid in AssetDatabase.FindAssets("t:UnitData"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.Contains("/Constructions/")) continue;
                var data = AssetDatabase.LoadAssetAtPath<UnitData>(path);
                if (data == null) continue;
                string kind = data.name.StartsWith("Outpost") ? "Hut" : "Castle";
                var icon = Resources.Load<Sprite>($"LTArt/Icons/Building_{kind}_{data.race}");
                if (icon == null) continue;
                data.icon = icon;
                EditorUtility.SetDirty(data);
                changed++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"LineTactics Art: 아이콘 {changed}개 적용");
        }
    }
}
