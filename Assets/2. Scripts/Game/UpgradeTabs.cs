using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// 업그레이드 창: 씬의 창은 열림 상태만 쓰고 보이지 않게 하며, 코드로 만든 정돈된 창을 그 위에 그린다.
public class UpgradeTabs : MonoBehaviour
{
    private const float WIDTH = 1600f, HEIGHT = 920f, HEADER = 96f, PAD = 24f, GAP = 16f;

    private class Cell
    {
        public UpgradeData data;
        public Image back, state, fill;
        public TextMeshProUGUI label;
        public Button button;
    }

    private UpgradeUI ui;
    private Canvas canvas;
    private readonly List<Cell> cells = new List<Cell>();
    private int tab, drawn = -1;
    private float timer;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Hook()
    {
        SceneManager.sceneLoaded -= OnLoaded;
        SceneManager.sceneLoaded += OnLoaded;
    }

    private static void OnLoaded(Scene scene, LoadSceneMode mode)
    {
        GameSettings.WindowOpen = false;
        SceneManager.MoveGameObjectToScene(new GameObject("[UpgradeTabs]", typeof(UpgradeTabs)), scene);
    }

    private void LateUpdate()
    {
        if (ui == null) ui = FindFirstObjectByType<UpgradeUI>();
        bool open = ui != null && ui.uiPanel != null && ui.uiPanel.activeInHierarchy && Ltk.Font != null &&
                    GameManager.I != null && UpgradeManager.I != null;
        GameSettings.WindowOpen = open;
        if (!open)
        {
            drawn = -1;
            if (canvas != null) canvas.gameObject.SetActive(false);
            return;
        }
        Hide(ui.uiPanel);
        if (canvas == null) canvas = Ltk.Canvas(transform, "LtkUpgrade", 360);
        canvas.gameObject.SetActive(!GameSettings.MenuOpen);
        if (drawn != tab) Draw();
        timer -= Time.unscaledDeltaTime;
        if (timer <= 0f) { timer = 0.2f; Refresh(); }
    }

    private static void Hide(GameObject panel)
    {
        var group = panel.GetComponent<CanvasGroup>();
        if (group == null) group = panel.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.interactable = group.blocksRaycasts = false;
    }

    private void Draw()
    {
        drawn = tab;
        timer = 0f;
        cells.Clear();
        Ltk.Clear(canvas.transform);

        var window = Ltk.Box(canvas.transform, 0f, 0f, WIDTH, HEIGHT, Ltk.Paper);
        var rect = window.rectTransform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        var panel = window.transform;

        Ltk.Text(panel, PAD + 8f, 22f, 300f, 56f, "업그레이드", 36f, Ltk.Ink);
        for (int i = 0; i < RaceUpgrades.TabNames.Length; i++)
        {
            int index = i;
            Ltk.Button(panel, 360f + i * 252f, 22f, 240f, 56f, RaceUpgrades.TabNames[i], tab == i ? Ltk.Gold : Ltk.Card, Ltk.Ink,
                       () => { tab = index; }, 24f);
        }
        Ltk.Button(panel, WIDTH - PAD - 150f, 22f, 150f, 56f, "닫기", Ltk.Card, Ltk.Ink, () => ui.CloseUI(), 24f);
        if (Practice.Active) Ltk.Text(panel, 1130f, 30f, 290f, 40f, "연구를 하나 골라 보렴", 24f, Ltk.Purple, TextAlignmentOptions.Center);

        var list = UpgradeManager.I.allUpgrades
            .Where(d => d != null && (d.isCommonUpgrade || d.raceRequirement == GameManager.I.playerRace) && RaceUpgrades.Tab(d) == tab).ToList();
        int columns = list.Count > 15 ? 6 : 5;
        int rows = Mathf.Max(3, (list.Count + columns - 1) / columns);
        float width = (WIDTH - PAD * 2f - GAP * (columns - 1)) / columns;
        float height = (HEIGHT - HEADER - PAD - GAP * (rows - 1)) / rows;
        for (int i = 0; i < list.Count; i++)
            cells.Add(Make(panel, list[i], PAD + i % columns * (width + GAP), HEADER + i / columns * (height + GAP), width, height));
    }

    private Cell Make(Transform panel, UpgradeData data, float x, float y, float width, float height)
    {
        var cell = new Cell { data = data };
        cell.back = Ltk.Box(panel, x, y, width, height, Ltk.Card);
        var card = cell.back.transform;
        cell.button = cell.back.gameObject.AddComponent<Button>();
        cell.button.onClick.AddListener(() =>
        {
            var upgrades = UpgradeManager.I;
            if (upgrades == null || upgrades.IsUnlocked(data, "Player") || upgrades.IsResearching(data, "Player") || !upgrades.IsResearchable(data, "Player")) return;
            upgrades.PurchaseUpgrade(data, "Player");
            timer = 0f;
        });

        // 그림을 크게: 세 줄이면 100, 줄이 더 많으면 76
        float size = height >= 230f ? 100f : 76f;
        if (data.icon != null)
        {
            var icon = Ltk.Box(card, 12f, 10f, size, size, Color.white, false);
            icon.sprite = data.icon;
            icon.preserveAspect = true;
            icon.raycastTarget = false;
        }
        var name = Ltk.Text(card, size + 22f, 10f, width - size - 30f, size, data.upgradeName, 24f, Ltk.Ink);
        name.textWrappingMode = TextWrappingModes.Normal;
        var about = Ltk.Text(card, 12f, size + 14f, width - 24f, height - size - 76f, data.description, 20f, Ltk.Ink, TextAlignmentOptions.Center);
        about.enableAutoSizing = true;
        about.fontSizeMin = 14f;
        about.fontSizeMax = 20f;
        about.textWrappingMode = TextWrappingModes.Normal;

        cell.state = Ltk.Box(card, 12f, height - 58f, width - 24f, 46f, Ltk.Gold);
        cell.state.raycastTarget = false;
        cell.fill = Ltk.Box(cell.state.transform, 4f, 4f, 0f, 38f, Ltk.Green, false);
        cell.fill.raycastTarget = false;
        cell.label = Ltk.Text(cell.state.transform, 6f, 2f, width - 36f, 42f, "", 20f, Ltk.Ink, TextAlignmentOptions.Center);
        return cell;
    }

    // 칸마다 상태: 연구 완료, 연구 중(남은 시간 막대), 연구 가능(값), 잠김(먼저 필요한 것)
    private void Refresh()
    {
        var upgrades = UpgradeManager.I;
        var money = ResourceManager.I;
        if (upgrades == null || money == null) return;
        foreach (var cell in cells)
        {
            var d = cell.data;
            float fill = 0f;
            Color back = Ltk.Card, state = Ltk.Gold, ink = Ltk.Ink;
            string text;
            if (upgrades.IsUnlocked(d, "Player")) { text = "연구 완료"; state = Ltk.Green; ink = Color.white; }
            else if (upgrades.IsResearching(d, "Player"))
            {
                float left = upgrades.ResearchRemaining(d, "Player"), total = Mathf.Max(0.1f, GameRules.ResearchSeconds(d));
                fill = Mathf.Clamp01(1f - left / total);
                text = $"연구 중 {Mathf.CeilToInt(left)}초";
                state = Ltk.Card;
            }
            else if (upgrades.IsResearchable(d, "Player"))
            {
                string iron = money.currentIron >= d.ironCost ? $"철 {d.ironCost}" : $"<color=#C0392B>철 {d.ironCost}</color>";
                string oil = d.oilCost <= 0 ? "" : money.currentOil >= d.oilCost ? $"  기름 {d.oilCost}" : $"  <color=#C0392B>기름 {d.oilCost}</color>";
                text = iron + oil;
                if (!money.CheckCost(d.ironCost, d.oilCost)) state = Ltk.Shade;
            }
            else
            {
                text = upgrades.LockReason(d, "Player");
                back = Ltk.Shade;
                state = Ltk.Paper;
                ink = new Color32(110, 100, 95, 255);
            }
            cell.back.color = back;
            cell.state.color = state;
            cell.label.color = ink;
            cell.label.text = text;
            cell.fill.rectTransform.sizeDelta = new Vector2((cell.state.rectTransform.sizeDelta.x - 8f) * fill, 38f);
        }
    }
}
