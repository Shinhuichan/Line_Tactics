using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// 업그레이드 창: 크게 펼치고 세 탭으로 나눠 글씨가 작아지지 않게 한다. 잠긴 칸도 읽을 수 있게 한다.
public class UpgradeTabs : MonoBehaviour
{
    private UpgradeUI ui;
    private RectTransform bar;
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
        UpgradeUI.Filter = null;
        SceneManager.MoveGameObjectToScene(new GameObject("[UpgradeTabs]", typeof(UpgradeTabs)), scene);
    }

    private void LateUpdate()
    {
        if (ui == null) ui = FindFirstObjectByType<UpgradeUI>();
        bool open = ui != null && ui.uiPanel != null && ui.uiPanel.activeInHierarchy;
        GameSettings.WindowOpen = open;
        if (!open || ui.contentParent == null || Ltk.Font == null) { drawn = -1; return; }

        if (bar == null) Setup();
        if (drawn != tab) Show();
        timer -= Time.unscaledDeltaTime;
        if (timer <= 0f) { timer = 0.2f; ReadableLocks(); }
    }

    private void Setup()
    {
        var content = (RectTransform)ui.contentParent;
        var window = (RectTransform)content.parent;
        window.sizeDelta = new Vector2(1600f, 920f);
        window.anchoredPosition = Vector2.zero;
        content.localScale = Vector3.one;
        var grid = content.GetComponent<GridLayoutGroup>();
        if (grid != null) grid.cellSize = new Vector2(310f, 280f);
        bar = Ltk.Area(window, 16f, 6f, 720f, 46f);
        UpgradeUI.Filter = d => RaceUpgrades.Tab(d) == tab;
    }

    private void Show()
    {
        drawn = tab;
        timer = 0f;
        Ltk.Clear(bar);
        bar.SetAsLastSibling();
        for (int i = 0; i < 3; i++)
        {
            int index = i;
            Ltk.Button(bar, i * 236f, 0f, 228f, 46f, RaceUpgrades.TabNames[i], tab == i ? Ltk.Gold : Ltk.Card, Ltk.Ink,
                       () => { tab = index; });
        }
        ui.Rebuild();
    }

    // 잠긴 칸의 덮개를 옅게 하고, 무엇이 먼저 필요한지 알려 준다.
    private void ReadableLocks()
    {
        foreach (var slot in ui.contentParent.GetComponentsInChildren<UpgradeSlot>())
        {
            var cover = slot.lockCover != null ? slot.lockCover.GetComponent<Image>() : null;
            if (cover == null || cover.sprite == Ltk.Flat) continue;
            cover.sprite = Ltk.Flat; // 이름이 다른 그림은 자동 꾸밈이 덧칠하지 않는다
            cover.type = Image.Type.Simple;
            cover.color = new Color(0.25f, 0.22f, 0.3f, 0.22f);
        }
    }
}
