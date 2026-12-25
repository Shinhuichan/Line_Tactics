using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

// 방향별 버티기의 입력(거점 누르기, Q/E)과 화면 표시, 두 갈래 길 그림.
public class LaneHoldControl : MonoBehaviour
{
    private float timer;
    private static SpriteRenderer link; // 감시탑으로 가는 연결 길

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Hook()
    {
        SceneManager.sceneLoaded -= OnLoaded;
        SceneManager.sceneLoaded += OnLoaded;
    }

    private static void OnLoaded(Scene scene, LoadSceneMode mode)
    {
        var go = new GameObject("[LaneHold]", typeof(LaneHoldControl));
        SceneManager.MoveGameObjectToScene(go, scene);
    }

    private void Start() => SplitRoad();

    // 그래픽의 가운데 길 하나를 복제해 본진에서 갈라졌다 만나는 두 갈래로 놓는다.
    private static void SplitRoad()
    {
        var ground = GameObject.Find("[LineTacticsGround]");
        var road = ground != null ? ground.transform.Find("road") : null;
        var source = road != null ? road.GetComponent<SpriteRenderer>() : null;
        if (source == null) return;

        float x = LaneMap.LANE_X, z = road.position.z;
        var path = new[] { new Vector2(0, -LaneMap.END), new Vector2(x, -LaneMap.BEND), new Vector2(x, LaneMap.BEND), new Vector2(0, LaneMap.END) };
        if (LaneMap.Team) // 팀전: 갈래는 곧게, 같은 편의 두 왕성 사이에는 뒷길
        {
            path = new[] { new Vector2(x, -LaneMap.END), new Vector2(x, LaneMap.END) };
            for (int end = -1; end <= 1; end += 2)
            {
                var back = Instantiate(road.gameObject, ground.transform).GetComponent<SpriteRenderer>();
                back.transform.position = new Vector3(0f, end * LaneMap.END, z - 0.0002f);
                back.transform.rotation = Quaternion.Euler(0f, 0f, 90f);
                back.transform.localScale = new Vector3(0.55f, 1f, 1f);
                back.size = new Vector2(source.size.x, 2f * x);
            }
        }
        for (int side = -1; side <= 1; side += 2)
            for (int i = 0; i + 1 < path.Length; i++)
            {
                Vector2 a = new Vector2(path[i].x * side, path[i].y), b = new Vector2(path[i + 1].x * side, path[i + 1].y);
                Vector2 d = b - a;
                var piece = Instantiate(road.gameObject, ground.transform).GetComponent<SpriteRenderer>();
                piece.transform.position = new Vector3((a.x + b.x) / 2f, (a.y + b.y) / 2f, z - 0.0005f * (i + 1));
                piece.transform.rotation = Quaternion.Euler(0f, 0f, -Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg);
                piece.transform.localScale = new Vector3(0.55f, 1f, 1f);
                piece.size = new Vector2(source.size.x, d.magnitude + 4f);
            }
        // 위아래 중앙 거점을 잇는 연결 길. 갈래 길보다 아래에 깐다.
        link = Instantiate(road.gameObject, ground.transform).GetComponent<SpriteRenderer>();
        link.transform.position = new Vector3(0f, 0f, z - 0.0002f);
        link.transform.rotation = Quaternion.Euler(0f, 0f, 90f);
        link.transform.localScale = new Vector3(0.55f, 1f, 1f);
        link.size = new Vector2(source.size.x, 2f * x);
        source.enabled = false;
    }

    private void Update()
    {
        if (GameManager.I == null || GameManager.I.IsGameOver || GameSettings.MenuOpen) return;
        bool pinged = PingClick();
        if (!Spectator.Locked && !pinged)
        {
            if (Hotkeys.Down(Hotkeys.Act.HoldTop)) Press(LaneHold.Front(LaneMap.LEFT));
            if (Hotkeys.Down(Hotkeys.Act.HoldBottom)) Press(LaneHold.Front(LaneMap.RIGHT));
            if (TouchInput.Clicked) Click(false);
            if (TouchInput.AltClicked) Click(true); // 손가락은 길게 누르기
        }

        timer += Time.unscaledDeltaTime;
        if (timer < 0.25f) return;
        timer = 0f;
        Tag();
        // 연결 길은 열리기 전에는 흐리게 보인다.
        if (link != null) link.color = Spectator.Active || RoadPath.CrossOpen("Player") ? Color.white : new Color(0.72f, 0.72f, 0.72f, 0.7f);
    }

    // 핑: "핑" 단추를 누른 뒤, 또는 Alt를 누른 채 전장을 누른다. 그 누름은 다른 조작에 쓰지 않는다.
    private bool PingClick()
    {
        if (!Pings.Usable) return false;
        bool left = TouchInput.Clicked, right = TouchInput.AltClicked;
        if (!left && !right) return false;
        bool alt = Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);
        bool busy = Pings.Armed || Pings.Choosing.HasValue;
        if (!busy && !(alt && left)) return false;
        // 단추와 작은 지도는 저마다 처리한다.
        if (MiniMap.Blocks(Input.mousePosition) || HudBlock.Over(Input.mousePosition) || Camera.main == null) return true;
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return true;
        if (right || Pings.Choosing.HasValue && !alt) Pings.Cancel();
        else Pings.Open(Camera.main.ScreenToWorldPoint(Input.mousePosition));
        return true;
    }

    // 왼쪽: 버티기, 오른쪽: 생산 집결지
    private void Click(bool rally)
    {
        if (MiniMap.Blocks(Input.mousePosition) || HudBlock.Over(Input.mousePosition)) return;
        if (Camera.main == null) return;
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;

        Vector3 point = Camera.main.ScreenToWorldPoint(Input.mousePosition);
        if (RoadWorks.Placing)
        {
            if (rally) RoadWorks.CancelPlacing();
            else RoadWorks.PlaceAt(point, Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift));
            return;
        }
        var spawn = SpawnManager.I;
        if (spawn != null && spawn.PlacingDefense)
        {
            if (rally) { spawn.CancelDefensePlacement(); return; }
            foreach (var b in BaseController.activeBases)
            {
                if (b == null || !b.CompareTag("Player") || Vector2.Distance(point, b.transform.position) > (b.isOutpost ? 2.5f : 4f)) continue;
                if (spawn.PlaceDefense(b, Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift))) return;
            }
            return;
        }
        // 감시탑을 누르면 대기 병력을 보낸다(다시 누르면 복귀).
        // 오른쪽 클릭: 다른 거점처럼 새로 생산한 병력의 집결지로 삼는다.
        if (Vector2.Distance(point, Watchtower.At(0)) <= 2f && TacticalCommandManager.I != null)
        {
            if (!rally) { TacticalCommandManager.I.ToggleTower(); return; }
            bool on = ProductionRally.ToggleTower();
            if (on && !Versus.Puppet) Signals.Raise(Signals.Kind.Command, Watchtower.At(0));
            if (UIManager.I != null)
                UIManager.I.ShowToast(on ? "감시탑을 병력 집결지로 정했습니다" : RoadPath.CrossOpen("Player") ? "감시탑 집결지를 해제했습니다" : "중앙 거점을 지어야 감시탑에 모일 수 있습니다");
            return;
        }
        foreach (var b in BaseController.activeBases)
        {
            if (b == null || !b.CompareTag("Player")) continue;
            if (Vector2.Distance(point, b.transform.position) > (b.isOutpost ? 2.5f : 4f)) continue;
            if (rally) Rally(b); // 버티기는 거점 위의 버튼이나 Q/E로
            return;
        }
    }

    private void Rally(BaseController b)
    {
        if (!b.isConstructed) return;
        bool on = ProductionRally.Toggle(b);
        if (on && !Versus.Puppet) Signals.Raise(Signals.Kind.Command, b.transform.position);
        if (FloatingTextManager.I != null)
            FloatingTextManager.I.ShowText(b.transform.position, on ? "병력과 일꾼 집결지" : "집결지 해제 (전체 명령 따름)", Color.white, 32);
        Tag();
    }

    private void Press(BaseController b)
    {
        if (!LaneHold.Toggle(b)) return;
        if (FloatingTextManager.I != null)
            FloatingTextManager.I.ShowText(b.transform.position, LaneHold.IsHeld(b) ? "버티기!" : "버티기 해제", Color.white, 36);
        Tag();
    }

    private void Tag()
    {
        foreach (var b in BaseController.activeBases)
        {
            if (b == null || !b.CompareTag("Player")) continue;
            var existing = b.transform.Find("HoldTag");
            var tag = existing != null ? existing.GetComponent<TextMeshPro>() : null;
            if (tag == null)
            {
                tag = new GameObject("HoldTag").AddComponent<TextMeshPro>();
                tag.transform.SetParent(b.transform, false);
                var scale = b.transform.lossyScale;
                tag.transform.localScale = new Vector3(1f / Mathf.Max(0.01f, scale.x), 1f / Mathf.Max(0.01f, scale.y), 1f);
                tag.transform.position = b.transform.position + Vector3.up * (b.isOutpost ? 2.4f : 4f);
                tag.transform.rotation = Quaternion.identity;
                if (UILayout.TmpFont != null) tag.font = UILayout.TmpFont;
                tag.fontSize = 12f;
                tag.alignment = TextAlignmentOptions.Center;
                tag.textWrappingMode = TextWrappingModes.NoWrap;
                tag.GetComponent<MeshRenderer>().sortingOrder = 100;
            }

            bool on = LaneHold.IsHeld(b);
            int inside = b.garrisonedUnits.Count, hidden = 0;
            foreach (var u in b.garrisonedUnits)
                if (u != null && UnitKinds.IsWorker(u.unitType)) hidden++;
            inside -= hidden;
            string workers = hidden > 0 ? $" · 일꾼 {hidden}" : "";
            tag.text = on && b.Struck && b.Sallying ? $"본진을 지키러 나가 싸우는 중{workers}" : on && b.Sallying ? $"이길 만해 나가서 싸우는 중{workers}" : on ? $"버티는 중(무적) · {inside}명{workers}" : inside > 0 ? $"{inside}명{workers}" : hidden > 0 ? $"일꾼 {hidden}" : "";
            if (tag.text.Length > 0)
            {
                float cure = b.CureLeft, health = b.ShelterHealth;
                if (cure > 0f) tag.text += $"\n상태 회복까지 {Mathf.CeilToInt(cure)}초";
                else if (health < 0.995f) tag.text += $"\n회복 중 {Mathf.FloorToInt(health * 100f)}%";
            }
            if (ProductionRally.Target == b) tag.text = tag.text.Length > 0 ? "[집결지] " + tag.text : "[집결지]";
            if (Spectator.Active) tag.text = ""; // 관전 중에는 누를 수 없는 안내를 띄우지 않는다.
            tag.color = on ? new Color32(255, 190, 60, 255) : new Color32(235, 235, 235, 200);
        }
    }
}
