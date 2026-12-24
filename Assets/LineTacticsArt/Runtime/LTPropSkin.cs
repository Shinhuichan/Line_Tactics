using UnityEngine;

namespace LineTacticsArt
{
    /// <summary>성채, 움막, 자원의 그림을 바꿔 끼운다.</summary>
    public sealed class PropSkin : MonoBehaviour
    {
        SpriteRenderer original, body, team;
        BaseController building;
        PropSheet sheet;
        float worldPerModel, offset, startScale;
        ResourceNode node;
        float lastHP = -1f, hurtAt = -10f, smokeAt;

        /// <summary>성채 유닛을 세울 때 쓰는, 그림의 바닥 중심과 모형 1 유닛의 월드 크기.</summary>
        public Vector3 Ground { get; private set; }
        public float ModelScale { get; private set; }
        public PropSheet Sheet => sheet;

        void Start()
        {
            building = GetComponent<BaseController>();
            node = GetComponent<ResourceNode>();
            startScale = Mathf.Max(0.001f, transform.lossyScale.x);
            original = GetComponentInChildren<SpriteRenderer>();
            if (original == null) { enabled = false; return; }

            // 원래 그림의 가로 폭을 기준으로 크기를 정한다.
            float width = original.bounds.size.x;
            var child = new GameObject("LTSkin");
            child.transform.SetParent(transform, false);
            body = child.AddComponent<SpriteRenderer>();
            worldPerModel = width * 1.5f;

            // 건물 발밑의 고리로 아군(파랑)과 적(빨강)을 구분한다.
            if (building != null)
            {
                var ringObject = new GameObject("LTTeamRing");
                ringObject.transform.SetParent(transform, false);
                team = ringObject.AddComponent<SpriteRenderer>();
                team.sharedMaterial = original.sharedMaterial;
                team.sprite = UnitSkin.Ring();
            }
            offset = -original.bounds.extents.y;
        }

        internal static bool IsBig(ResourceNode node) => Mathf.Abs(node.transform.position.y) < 3f;

        void LateUpdate()
        {
            if (building != null)
            {
                switch (building.buildingRace)
                {
                    case UnitRace.Demonic: sheet = building.isOutpost ? Table.HutDemonic : Table.CastleDemonic; break;
                    case UnitRace.Angelic: sheet = building.isOutpost ? Table.HutAngelic : Table.CastleAngelic; break;
                    default: sheet = building.isOutpost ? Table.HutHumanic : Table.CastleHumanic; break;
                }
            }

            float grown = 1f;
            if (node != null)
            {
                // 가운데 거점의 대형 자원지(LaneMap 이 매장량과 크기를 키운다)는 전용 그림을 쓴다.
                bool big = IsBig(node);
                if (node.resourceType == ResourceType.Iron) sheet = big ? Table.IronBig : Table.Iron;
                else sheet = big ? Table.OilBig : Table.Oil;
                grown = transform.lossyScale.x / startScale; // 그림을 붙인 뒤에 커진 만큼
            }

            Sprite sprite = Library.Building(sheet, Mathf.FloorToInt(Time.time * 8f));
            original.enabled = sprite == null;
            body.enabled = sprite != null;
            if (team != null) team.enabled = sprite != null;
            if (sprite == null) return;
            body.sprite = sprite;

            // 그림의 바닥 원반은 칸 너비의 약 85% 를 차지한다.
            float world = worldPerModel * grown / (sheet.ortho * 0.85f);
            Vector3 parent = transform.lossyScale;
            Transform t = body.transform;
            Vector3 ground = transform.position + View.Up * (offset * 0.4f * grown);
            ground.z += View.Depth(ground);
            Vector3 drawn = ground;
            if (building != null && LTMotion.Enabled) drawn += View.Right * Damage(ground, world);
            t.SetPositionAndRotation(drawn, View.Rotation);
            Ground = ground;
            ModelScale = world;
            t.localScale = new Vector3(world / Mathf.Max(0.001f, parent.x), world / Mathf.Max(0.001f, parent.y), 1f);
            body.sortingOrder = 1;

            if (team != null)
            {
                float ringScale = worldPerModel * 1.12f / Mathf.Max(0.001f, team.sprite.bounds.size.x);
                Transform r = team.transform;
                r.SetPositionAndRotation(ground + Vector3.forward * 0.5f, View.Rotation);
                r.localScale = new Vector3(ringScale / Mathf.Max(0.001f, parent.x), ringScale * 0.6f / Mathf.Max(0.001f, parent.y), 1f);
                team.sortingOrder = 1;
                team.color = CompareTag("Player") ? new Color(0.15f, 0.55f, 1f, 0.9f) : new Color(1f, 0.2f, 0.15f, 0.9f);
            }

            bool unfinished = building != null && !building.isConstructed;
            body.color = unfinished ? new Color(1f, 1f, 1f, 0.35f + 0.5f * building.currentProgress)
                       : Time.time - hurtAt < 0.1f ? new Color(1f, 0.78f, 0.74f) : Color.white;
        }

        /// <summary>맞으면 흔들리고, 체력이 절반 아래면 연기, 4분의 1 아래면 불이 난다. 흔들림 폭을 돌려준다.</summary>
        float Damage(Vector3 ground, float world)
        {
            float hp = building.currentHP, now = Time.time;
            if (lastHP >= 0f && hp < lastHP - 1f && now - hurtAt > 0.25f)
            {
                hurtAt = now;
                Vector3 hit = ground + View.Right * (Random.Range(-1.2f, 1.2f) * world) + View.Up * (Random.Range(0.6f, 1.8f) * world);
                LTMotion.Chips(hit, 0.5f, 4, new Color(0.8f, 0.75f, 0.65f));
            }
            lastHP = hp;

            float health = building.maxHP > 0f ? hp / building.maxHP : 1f;
            if (building.isConstructed && health < 0.5f && hp > 0f && now >= smokeAt)
            {
                smokeAt = now + (health < 0.25f ? 0.09f : 0.3f);
                Vector3 from = ground + View.Right * ((Random.value < 0.5f ? -0.9f : 0.8f) * world) + View.Up * (1.5f * world);
                LTMotion.Smoke(from, 0.55f * world, false);
                if (health < 0.25f) LTMotion.Smoke(from, 0.5f * world, true);
            }

            float shake = (now - hurtAt) / 0.15f;
            return shake >= 0f && shake < 1f ? Mathf.Sin(shake * 20f) * 0.05f * world * (1f - shake) : 0f;
        }
    }
}
