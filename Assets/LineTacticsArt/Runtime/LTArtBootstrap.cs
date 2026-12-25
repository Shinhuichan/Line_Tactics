using UnityEngine;

namespace LineTacticsArt
{
    /// <summary>
    /// 기존 씬, 프리팹, 코드를 수정하지 않고 새 그래픽을 덧입힌다.
    /// 끄려면 Art.Enabled 를 false 로 두거나 LineTacticsArt 폴더를 지우면 된다.
    /// </summary>
    public static class Art
    {
        public static bool Enabled = true;
        public const float WorldPerModelUnit = 0.8f;   // 유닛 크기를 바꾸려면 이 값을 조절

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Start()
        {
            if (!Enabled) return;
            var go = new GameObject("[LineTacticsArt]");
            Object.DontDestroyOnLoad(go);
            go.AddComponent<Attacher>();
        }

        sealed class Attacher : MonoBehaviour
        {
            float nextProps;
            UpgradeManager upgrades;

            // 연구가 끝나면 그 편 병력에게서 빛이 올라온다.
            static void Researched(UpgradeData data, string team)
            {
                if (!LTMotion.Enabled) return;
                int shown = 0;
                var units = UnitController.activeUnits;
                for (int i = 0; i < units.Count && shown < 60; i++)
                {
                    UnitController u = units[i];
                    if (u == null || u.isDead || !u.CompareTag(team) || View.Fogged(u.transform.position)) continue;
                    LTMotion.Sparkle(u.transform.position, 0.6f, 4, new Color(1f, 0.85f, 0.35f));
                    shown++;
                }
            }

            void LateUpdate()
            {
                if (LTMotion.Enabled) LTMotion.Ambient();
                if (upgrades != UpgradeManager.I)
                {
                    upgrades = UpgradeManager.I;
                    if (upgrades != null) upgrades.OnResearched += Researched;
                }

                var units = UnitController.activeUnits;
                for (int i = 0; i < units.Count; i++)
                {
                    UnitController u = units[i];
                    if (u != null && !u.TryGetComponent<UnitSkin>(out _)) u.gameObject.AddComponent<UnitSkin>();
                }

                if (Time.unscaledTime < nextProps) return;
                nextProps = Time.unscaledTime + 0.25f;

                foreach (BaseController b in BaseController.activeBases)
                    if (b != null && !b.TryGetComponent<PropSkin>(out _)) b.gameObject.AddComponent<PropSkin>();

                foreach (ResourceNode r in FindObjectsByType<ResourceNode>(FindObjectsSortMode.None))
                    if (!r.TryGetComponent<PropSkin>(out _)) r.gameObject.AddComponent<PropSkin>();
            }
        }
    }
}
