using UnityEngine;
using UnityEngine.SceneManagement;

// 보기 도움: 가리킨 유닛과 배치하려는 건물의 사거리 원, F4로 다친 유닛만 체력 막대.
public class BattleAids : MonoBehaviour
{
    private const int DOTS = 48, RINGS = 90;
    private readonly LineRenderer[] rings = new LineRenderer[RINGS];
    private int used;
    private Material paint;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Hook()
    {
        SceneManager.sceneLoaded -= OnLoaded;
        SceneManager.sceneLoaded += OnLoaded;
    }

    private static void OnLoaded(Scene scene, LoadSceneMode mode)
    {
        UnitController.Hovered = null;
        GameSettings.HurtBarsOnly = PlayerPrefs.GetInt("lt.bars", 0) == 1;
        var go = new GameObject("[BattleAids]", typeof(BattleAids));
        SceneManager.MoveGameObjectToScene(go, scene);
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.F4) && !GameSettings.MenuOpen)
        {
            GameSettings.SetHurtBars(!GameSettings.HurtBarsOnly);
            if (UIManager.I != null) UIManager.I.ShowToast(GameSettings.HurtBarsOnly ? "체력 막대: 다친 유닛만" + Hotkeys.Key("F4") : "체력 막대: 모두" + Hotkeys.Key("F4"));
        }
    }

    private void LateUpdate()
    {
        used = 0;
        var game = GameManager.I;
        if (game != null && game.isGameStarted && !game.IsGameOver && Camera.main != null && !GameSettings.MenuOpen) Show();
        for (int i = used; i < RINGS; i++)
            if (rings[i] != null) rings[i].enabled = false;
    }

    private void Show()
    {
        var followed = Spectator.Following;
        if (followed != null && !followed.isDead) Ring(followed.transform.position, 1.1f, Color.white); // 관전에서 따라보는 유닛
        // 따라보는 분대의 구성원
        if (Spectator.Active)
            foreach (var u in UnitController.activeUnits)
                if (u != null && !u.isDead && u.isActiveAndEnabled && Spectator.InShownSquad(u))
                    Ring(u.transform.position, 0.7f, u.CompareTag("Enemy") ? new Color(1f, 0.55f, 0.4f, 0.9f) : new Color(0.45f, 0.75f, 1f, 0.9f));
        // "나를 지켜라!": 방금 온 원군
        if (Protect.Active && Time.time < Protect.ReinforcedUntil)
            foreach (var u in Protect.Reinforced)
                if (u != null && !u.isDead && u.isActiveAndEnabled)
                    Ring(u.transform.position, 0.8f + Mathf.PingPong(Time.time, 0.3f), new Color(1f, 0.82f, 0.2f, 0.95f));
        // 일꾼을 고르거나 끄는 동안 놓을 수 있는 거점에 고리
        if (SquadPanel.HoldingWorker)
            foreach (var b in BaseController.activeBases)
                if (b != null && b.isConstructed && b.CompareTag("Player"))
                    Ring(b.transform.position, 3.2f, new Color(1f, 0.82f, 0.2f, 0.95f));
        var hovered = UnitController.Hovered;
        if (hovered != null && !hovered.isDead && hovered.isActiveAndEnabled && hovered.roadWork == null && // 길목 건물은 늘 원이 보인다
            !UnitKinds.CannotAttack(hovered.unitType) && hovered.attackRange > 1f &&
            !(FogView.Active && hovered.CompareTag("Enemy") && !FogOfWar.Sees(0, hovered.transform.position)))
            Ring(hovered.transform.position, hovered.attackRange, new Color(1f, 0.95f, 0.6f, 0.75f));

        // 길목 건물을 지을 자리를 고를 때: 마우스 가까운 길목에 닿는 범위를 보여 준다.
        if (RoadWorks.Placing)
        {
            var race = GameManager.I.playerRace;
            float radius = race == UnitRace.Demonic ? RoadWorks.TURRET_RANGE : race == UnitRace.Angelic ? RoadWorks.SHRINE_RADIUS : 0f;
            if (radius <= 0f) return;
            Vector3 mouse = Camera.main.ScreenToWorldPoint(Input.mousePosition);
            foreach (var seg in RoadWorks.Segments)
                if (((Vector2)(seg.at - mouse)).sqrMagnitude < 36f && (seg.Occupied || RoadWorks.CanBuild("Player", seg)))
                    Ring(seg.at, radius, new Color(0.6f, 0.9f, 1f, 0.75f));
        }
        // 성채 유닛을 둘 건물을 고를 때: 건물마다 사거리
        else if (SpawnManager.I != null && SpawnManager.I.PlacingDefense)
        {
            var data = SpawnManager.I.GetBaseDefenseData("Player");
            if (data == null) return;
            foreach (var b in BaseController.activeBases)
                if (b != null && b.isConstructed && b.CompareTag("Player"))
                    Ring(b.transform.position, data.attackRange, new Color(0.6f, 0.9f, 1f, 0.6f));
        }
    }

    private void Ring(Vector3 at, float radius, Color color)
    {
        if (used >= RINGS) return;
        var line = rings[used];
        if (line == null)
        {
            line = rings[used] = new GameObject("RangeRing", typeof(LineRenderer)).GetComponent<LineRenderer>();
            line.transform.SetParent(transform, false);
            if (paint == null) paint = new Material(Shader.Find("Sprites/Default"));
            line.material = paint;
            LineTacticsArt.AreaFx.Dashed(line);
            line.sortingOrder = 60;
            line.loop = true;
            line.positionCount = DOTS;
        }
        used++;
        line.enabled = true;
        line.startWidth = line.endWidth = 0.14f;
        line.startColor = line.endColor = color;
        for (int i = 0; i < DOTS; i++)
        {
            float angle = i * Mathf.PI * 2f / DOTS;
            line.SetPosition(i, new Vector3(at.x + Mathf.Cos(angle) * radius, at.y + Mathf.Sin(angle) * radius, at.z));
        }
    }
}
