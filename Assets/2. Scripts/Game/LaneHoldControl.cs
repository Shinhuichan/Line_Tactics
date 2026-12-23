using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

// 방향별 버티기의 입력(거점 누르기, Q/E)과 화면 표시, 두 갈래 길 그림.
public class LaneHoldControl : MonoBehaviour
{
    private float timer;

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
        var path = new[] { new Vector2(0, -36), new Vector2(x, -18), new Vector2(x, 18), new Vector2(0, 36) };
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
        source.enabled = false;
    }

    private void Update()
    {
        if (GameManager.I == null || GameManager.I.IsGameOver || GameSettings.MenuOpen) return;
        if (!Spectator.Locked)
        {
            if (Input.GetKeyDown(KeyCode.Q)) Press(LaneHold.Front(LaneMap.LEFT));
            if (Input.GetKeyDown(KeyCode.E)) Press(LaneHold.Front(LaneMap.RIGHT));
            if (Input.GetMouseButtonDown(0)) Click(false);
            if (Input.GetMouseButtonDown(1)) Click(true);
        }

        timer += Time.unscaledDeltaTime;
        if (timer < 0.25f) return;
        timer = 0f;
        Tag();
    }

    // 왼쪽: 버티기, 오른쪽: 생산 집결지
    private void Click(bool rally)
    {
        if (Camera.main == null) return;
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;

        Vector3 point = Camera.main.ScreenToWorldPoint(Input.mousePosition);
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
        foreach (var b in BaseController.activeBases)
        {
            if (b == null || !b.CompareTag("Player")) continue;
            if (Vector2.Distance(point, b.transform.position) > (b.isOutpost ? 2.5f : 4f)) continue;
            if (rally) Rally(b);
            else Press(b);
            return;
        }
    }

    private void Rally(BaseController b)
    {
        if (!b.isConstructed) return;
        bool on = ProductionRally.Toggle(b);
        if (on) Signals.Raise(Signals.Kind.Command, b.transform.position);
        if (FloatingTextManager.I != null)
            FloatingTextManager.I.ShowText(b.transform.position, on ? "병력과 일꾼 집결지" : "집결지 해제 (전체 명령 따름)", Color.white, 32);
        Tag();
    }

    private void Press(BaseController b)
    {
        if (b == null) return;
        bool done = LaneHold.Toggle(b);
        string text = "버티기는 갈래의 맨 앞 거점에서";
        if (done)
        {
            bool left = LaneHold.Front(LaneMap.LEFT) == b, right = LaneHold.Front(LaneMap.RIGHT) == b;
            bool on = left ? LaneHold.IsHeld(LaneMap.LEFT) : LaneHold.IsHeld(LaneMap.RIGHT);
            string where = left && right ? "양쪽" : left ? "위쪽" : "아래쪽";
            text = on ? where + " 버티기!" : where + " 버티기 해제";
        }
        if (FloatingTextManager.I != null) FloatingTextManager.I.ShowText(b.transform.position, text, Color.white, 36);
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

            bool left = LaneHold.Front(LaneMap.LEFT) == b, right = LaneHold.Front(LaneMap.RIGHT) == b;
            bool on = (left && LaneHold.IsHeld(LaneMap.LEFT)) || (right && LaneHold.IsHeld(LaneMap.RIGHT));
            string keys = left && right ? "Q/E" : left ? "Q" : "E";
            int inside = b.garrisonedUnits.Count, hidden = 0;
            foreach (var u in b.garrisonedUnits)
                if (u != null && UnitKinds.IsWorker(u.unitType)) hidden++;
            inside -= hidden;
            string workers = hidden > 0 ? $" · 일꾼 {hidden}" : "";
            tag.text = on && b.Sallying ? $"버티기: 이길 만해 나가서 싸우는 중{workers}" : on ? $"버티는 중(무적) · {inside}명{workers}" : left || right ? $"누르면 버티기 ({keys}){workers}" : inside > 0 ? $"{inside}명{workers}" : hidden > 0 ? $"일꾼 {hidden}" : "";
            if (ProductionRally.Target == b) tag.text = tag.text.Length > 0 ? "[집결지] " + tag.text : "[집결지]";
            if (Spectator.Active) tag.text = ""; // 관전 중에는 누를 수 없는 안내를 띄우지 않는다.
            tag.color = on ? new Color32(255, 190, 60, 255) : new Color32(235, 235, 235, 200);
        }
    }
}
