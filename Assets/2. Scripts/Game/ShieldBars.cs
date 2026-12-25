using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// 보호막이 있는 유닛과 거점의 체력바 바로 위에 파란 보호막 게이지를 붙인다.
[DefaultExecutionOrder(100)] // 가로 화면이 체력바 자리를 잡은 뒤에 따라간다.
public class ShieldBars : MonoBehaviour
{
    private static readonly Color FILL = new Color(0.35f, 0.75f, 1f, 1f);

    private class Gauge { public Slider bar; public float peak; }
    private readonly Dictionary<Slider, Gauge> gauges = new Dictionary<Slider, Gauge>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Hook()
    {
        SceneManager.sceneLoaded -= OnLoaded;
        SceneManager.sceneLoaded += OnLoaded;
    }

    private static void OnLoaded(Scene scene, LoadSceneMode mode)
    {
        var go = new GameObject("[ShieldBars]", typeof(ShieldBars));
        SceneManager.MoveGameObjectToScene(go, scene);
    }

    private void LateUpdate()
    {
        foreach (var u in UnitController.activeUnits)
            if (u != null) Follow(u.hpSlider, u.currentShield, u.maxShield, !u.isDead);
        foreach (var b in BaseController.activeBases)
            if (b != null) Follow(b.hpSlider, b.currentShield, b.MaxShield, true);
    }

    private void Follow(Slider hp, float shield, float max, bool alive)
    {
        if (hp == null) return;
        gauges.TryGetValue(hp, out var gauge);
        // 최대치가 따로 없는 임시 보호막은 가장 컸던 값을 가득 찬 것으로 본다.
        if (max <= 0f && shield <= 0f)
        {
            if (gauge != null) { gauge.peak = 0f; gauge.bar.gameObject.SetActive(false); }
            return;
        }
        if (gauge == null) gauges[hp] = gauge = Make(hp);

        gauge.peak = max > 0f ? max : Mathf.Max(gauge.peak, shield);
        bool show = alive && hp.gameObject.activeSelf;
        if (gauge.bar.gameObject.activeSelf != show) gauge.bar.gameObject.SetActive(show);
        if (!show) return;

        gauge.bar.maxValue = gauge.peak;
        gauge.bar.value = shield;

        var rect = (RectTransform)hp.transform;
        var mine = gauge.bar.transform;
        float height = rect.rect.height * Mathf.Abs(rect.lossyScale.y);
        mine.SetPositionAndRotation(rect.position + rect.up * (height * 1.15f), rect.rotation);
    }

    private static Gauge Make(Slider hp)
    {
        var bar = Instantiate(hp, hp.transform.parent);
        bar.name = "ShieldBar";
        bar.minValue = 0f;
        var fill = bar.fillRect != null ? bar.fillRect.GetComponent<Image>() : null;
        if (fill != null) fill.color = FILL;
        return new Gauge { bar = bar };
    }
}
