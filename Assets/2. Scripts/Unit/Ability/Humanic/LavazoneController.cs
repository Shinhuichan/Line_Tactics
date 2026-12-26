using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;

public class LavaZoneController : MonoBehaviour
{
    private static int made;
    [System.NonSerialized] public int id = ++made; // 멀티 대전에서 상대 화면에 그릴 때 쓰는 번호
    [System.NonSerialized] public UnitController by; // 유닛 실험실 피해 기록용
    private float damagePerTick;
    private float tickInterval;
    private string targetTag;
    private string targetBaseTag;

    private HashSet<UnitController> victims = new HashSet<UnitController>();
    private HashSet<BaseController> baseVictims = new HashSet<BaseController>();

    // 상대 화면(멀티, 다시 보기)은 이 구성 요소를 지우지만 그 전에 Awake 가 돌아 같은 그림이 붙는다.
    void Awake() => LineTacticsArt.AreaFx.Lava(gameObject);

    public void Initialize(float damage, float interval, float duration, string enemyTag, string baseTag)
    {
        this.damagePerTick = damage;
        this.tickInterval = interval;
        this.targetTag = enemyTag;
        this.targetBaseTag = baseTag;

        // 🌟 [수정] CreateVisuals() 삭제됨. 프리팹의 모습 그대로 사용.
        
        // 충돌체(Trigger)가 없으면 추가 (프리팹에 있으면 통과)
        if (GetComponent<Collider2D>() == null)
        {
            BoxCollider2D col = gameObject.AddComponent<BoxCollider2D>();
            col.isTrigger = true;
            col.size = Vector2.one; // 크기는 부르는 쪽의 배율로 정한다
        }

        // ⏳ 3. 지속시간 후 사라짐 (요청사항 3번 반영)
        Destroy(gameObject, duration);
        StartCoroutine(DoTRoutine());
    }

    IEnumerator DoTRoutine()
    {
        while (true)
        {
            yield return new WaitForSeconds(tickInterval);

            foreach (var victim in new List<UnitController>(victims))
            {
                if (victim != null && victim.gameObject.activeInHierarchy)
                {
                    if (UnitController.Researched("SMOKE", victim.enemyTag)) victim.Smoke();
                    Lab.Actor = by;
                    victim.TakeDamage(damagePerTick, false); 
                    if (FloatingTextManager.I != null) 
                        FloatingTextManager.I.ShowText(victim.transform.position, "Hot!", new Color(1f, 0.5f, 0f), 20);
                    UnityEngine.Debug.Log("용암 지옥!");
                }
            }
            FindBases();
            foreach (var baseCtrl in new List<BaseController>(baseVictims))
            {
                Lab.Actor = by;
                if (baseCtrl != null) baseCtrl.TakeDamage(damagePerTick);
            }
        }
    }

    // 본진과 거점은 Rigidbody2D 가 없어 장판(역시 없음)과는 충돌 알림이 오지 않는다. 그래서 직접 찾는다.
    private void FindBases()
    {
        baseVictims.Clear();
        foreach (var hit in Physics2D.OverlapBoxAll(transform.position, transform.localScale, transform.eulerAngles.z))
        {
            if (!hit.CompareTag(targetBaseTag) && !hit.CompareTag(targetTag)) continue;
            var baseCtrl = hit.GetComponent<BaseController>();
            if (baseCtrl != null) baseVictims.Add(baseCtrl);
        }
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (other.CompareTag(targetTag) || other.CompareTag(targetBaseTag))
        {
            UnitController unit = other.GetComponent<UnitController>();
            if (unit != null) victims.Add(unit);
        }
    }

    void OnTriggerExit2D(Collider2D other)
    {
        if (other.CompareTag(targetTag) || other.CompareTag(targetBaseTag))
        {
            UnitController unit = other.GetComponent<UnitController>();
            if (unit != null && victims.Contains(unit))
            {
                victims.Remove(unit);
                if (unit.currentHP > 0) unit.ApplyBurn(); // 나갈 때 화상
            }
        }
    }

    void OnDestroy()
    {
        foreach (var unit in victims)
        {
            if (unit != null && unit.gameObject.activeInHierarchy && unit.currentHP > 0)
            {
                unit.ApplyBurn();
            }
        }
        foreach (var baseCtrl in baseVictims)
            if (baseCtrl != null) baseCtrl.ApplyBurn();
    }
}