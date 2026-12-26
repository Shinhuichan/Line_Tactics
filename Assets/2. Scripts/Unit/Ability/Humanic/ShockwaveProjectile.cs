using UnityEngine;
using System.Collections.Generic;

public class ShockwaveProjectile : MonoBehaviour
{
    private static int made;
    [System.NonSerialized] public int id = ++made; // 멀티 대전에서 상대 화면에 그릴 때 쓰는 번호
    [System.NonSerialized] public UnitController by; // 유닛 실험실 피해 기록용
    private float damage;
    private float speed;
    private float maxDistance;
    private float knockbackForce;
    private string targetTag;
    private string targetBaseTag;

    private Vector3 startPos;
    private HashSet<EntityId> hitTargets = new HashSet<EntityId>();

    void Awake() => LineTacticsArt.AreaFx.Wave(gameObject);

    public void Initialize(float dmg, float spd, float dist, float knockback, string enemyTag, string baseTag)
    {
        this.damage = dmg;
        this.speed = spd;
        this.maxDistance = dist;
        this.knockbackForce = knockback;
        this.targetTag = enemyTag;
        this.targetBaseTag = baseTag;
        this.startPos = transform.position;

        // 🌟 [수정] CreateVisuals() 삭제. 프리팹 그대로 사용.
        
        // 물리 설정은 필수
        if (GetComponent<Rigidbody2D>() == null)
        {
            Rigidbody2D rb = gameObject.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Kinematic;
        }
        if (GetComponent<Collider2D>() == null)
        {
            BoxCollider2D col = gameObject.AddComponent<BoxCollider2D>();
            col.isTrigger = true;
            col.size = new Vector2(0.8f, 0.8f);
        }
    }

    void Update()
    {
        // 앞으로 이동
        float moveStep = speed * Time.deltaTime;
        transform.Translate(Vector3.up * moveStep); 

        // 사거리 도달 체크
        if (Vector3.Distance(startPos, transform.position) >= maxDistance)
        {
            Destroy(gameObject);
        }
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (other.CompareTag(targetTag) || other.CompareTag(targetBaseTag))
        {
            if (hitTargets.Contains(other.gameObject.GetEntityId())) return;
            hitTargets.Add(other.gameObject.GetEntityId());

            UnitController enemyUnit = other.GetComponent<UnitController>();
            if (enemyUnit != null && enemyUnit.isFlyingUnit) return; // 충격파는 땅을 훑는다
            if (enemyUnit != null)
            {
                Lab.Actor = by;
                enemyUnit.TakeDamage(damage);
                enemyUnit.ApplyKnockback(transform.up, knockbackForce);
                if (FloatingTextManager.I != null) 
                    FloatingTextManager.I.ShowText(other.transform.position, "Shock!", Color.white, 25);
            }
            else
            {
                BaseController baseCtrl = other.GetComponent<BaseController>();
                Lab.Actor = by;
                if (baseCtrl != null) baseCtrl.TakeDamage(damage);
            }
        }
    }
}