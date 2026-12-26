using System.Collections.Generic;
using UnityEngine;

// 휴머닉과 데모닉의 종족 특성 업그레이드와 교리 (설계 문서 8장)
public partial class UnitController
{
    private float phalanxUntil, comradeUntil, feastReady;
    private int comrades;

    private struct Rising { public Vector3 where; public string team; public float at; }
    private static readonly List<Rising> rising = new List<Rising>();

    public static void ResetRising() { rising.Clear(); zones.Clear(); }

    public static bool Researched(string key, string team) => UpgradeManager.I != null && UpgradeManager.I.IsAbilityActive(key, team);

    // 버티기에서 막 나온 병력
    // 방진: 거점 안에 3초 넘게 머물렀다가 나온 유닛만 받는다.
    private const float PHALANX_STAY = 3f;
    private float shelteredAt = float.MaxValue;
    public void MarkShelter() => shelteredAt = Time.time;
    public void MarkSortie()
    {
        if (Time.time - shelteredAt >= PHALANX_STAY) phalanxUntil = Time.time + 30f;
        shelteredAt = float.MaxValue;
    }

    private void ResetDoctrine() { shelteredAt = float.MaxValue; phalanxUntil = comradeUntil = feastReady = 0f; comrades = 0; ResetSecond(); }

    private float DoctrineSpeed() =>
        (unitRace == UnitRace.Humanic && Has("DOCTRINE_MARCH") && Advancing ? 1.15f : 1f) * (Time.time < speedBuffUntil ? 1f + speedBuff : 1f) *
        (unitRace == UnitRace.Angelic && Has("RETURN_LIGHT") && RetreatOrdered ? 1.2f : 1f); // 귀환의 빛: 명령이 바뀌는 즉시 걸리게 여기서 본다

    private float DoctrineCooldown()
    {
        float cooldown = attackCooldown;
        if (unitRace == UnitRace.Demonic && currentHP < maxHP * 0.4f && Has("DOCTRINE_RAMPAGE")) cooldown /= 1.25f;
        if (Dazzled) cooldown /= 0.85f;
        return cooldown;
    }

    private float DoctrineGuard(float damage) =>
        unitRace == UnitRace.Humanic && Time.time < phalanxUntil && Has("DOCTRINE_PHALANX") ? damage * 0.8f : damage;

    // 누군가 쓰러질 때 주변에 일어나는 일
    private void OnFallen()
    {
        if (isDecoy) return;
        SecondOnFallen();
        foreach (var u in activeUnits)
        {
            if (u == null || u == this || u.isDead || Vector3.Distance(u.transform.position, transform.position) > 3f) continue;
            if (u.CompareTag(tag))
            {
                if (u.unitRace != UnitRace.Humanic || !u.Has("COMRADES")) continue;
                u.comrades = Time.time < u.comradeUntil ? Mathf.Min(3, u.comrades + 1) : 1;
                u.comradeUntil = Time.time + 6f;
                u.ApplyTemporaryAttackSpeedBuff(0.1f * u.comrades, 6f);
            }
            else if (u.unitRace == UnitRace.Demonic && Time.time >= u.feastReady && u.Has("CORPSE_FEAST") &&
                     Vector3.Distance(u.transform.position, transform.position) <= 2.5f)
            {
                u.feastReady = Time.time + 1f;
                u.Heal(u.maxHP * 0.05f, false);
            }
        }
        if (unitRace == UnitRace.Demonic && !IsStaticUnit && unitType != UnitType.Skeleton && !UnitKinds.IsWorker(unitType) &&
            Has("DOCTRINE_UNDYING") && Random.Range(0f, 1f) < 0.2f)
            rising.Add(new Rising { where = transform.position, team = tag, at = Time.time + 15f });
    }

    public static void TickRising()
    {
        TickZones();
        for (int i = rising.Count - 1; i >= 0; i--)
        {
            if (Time.time < rising[i].at) continue;
            var r = rising[i];
            rising.RemoveAt(i);
            RaiseSkeleton(r.where, r.team);
        }
    }

    // 주인 없이 스스로 싸우는 해골병
    public static void RaiseSkeleton(Vector3 where, string team)
    {
        if (SpawnManager.I == null || PoolManager.I == null) return;
        var data = SpawnManager.I.GetUnitDataByType(UnitType.Skeleton);
        if (data == null) return;
        var go = PoolManager.I.Get(UnitType.Skeleton);
        if (go == null) return;
        go.transform.position = where;
        var unit = go.GetComponent<UnitController>();
        unit.Initialize(data, team);
        unit.raised = true;
        var ability = go.GetComponent<SkeletonAbility>();
        if (ability != null) ability.independent = true;
    }
}
