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
            importer.textureType = icon ? TextureImporterType.Sprite : TextureImporterType.Default;
            if (icon) importer.spriteImportMode = SpriteImportMode.Single;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.maxTextureSize = 8192;
            bool ground = assetPath.Contains("/Ground/");
            if (ground) importer.wrapMode = TextureWrapMode.Repeat;
            importer.textureCompression = assetPath.Contains("/UI/") || ground
                ? TextureImporterCompression.Uncompressed : TextureImporterCompression.CompressedHQ;
        }
    }

    /// <summary>
    /// 메뉴를 눌렀을 때만 유닛, 업그레이드 데이터의 아이콘 칸을 새 아이콘으로 바꾼다.
    /// 되돌리려면 git 으로 Assets/0. Dates 를 복원하면 된다.
    /// </summary>
    public static class IconApplier
    {
        static readonly Dictionary<string, string> upgradeFiles = new Dictionary<string, string>
        {
            { "Upgrade_GiantGrowth_1", "Upgrade_GiantGrowth" },
            { "Upgrade_SkirmisherFrenzy", "Upgrade_Frenzy" },
        };

        [MenuItem("LineTactics Art/새 아이콘 적용")]
        static void Apply()
        {
            int changed = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:UnitData"))
            {
                var data = AssetDatabase.LoadAssetAtPath<UnitData>(AssetDatabase.GUIDToAssetPath(guid));
                if (data == null || !Table.Units.TryGetValue(data.type, out UnitSheet sheet)) continue;
                if (data.hp >= 5000f && data.type != UnitType.BaseArcher && data.type != UnitType.BaseCorpse) continue; // 건물 데이터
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
            AssetDatabase.SaveAssets();
            Debug.Log($"LineTactics Art: 아이콘 {changed}개 적용");
        }
    }
}
