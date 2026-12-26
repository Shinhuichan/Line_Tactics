using UnityEngine;

namespace LineTacticsArt
{
    /// <summary>성채, 움막, 자원의 그림을 바꿔 끼운다.</summary>
    public sealed class PropSkin : MonoBehaviour
    {
        SpriteRenderer original, body, team;
        Material plain;
        BaseController building;
        PropSheet sheet;
        float worldPerModel, offset, startScale;
        ResourceNode node;
        Wear wear;
        int lastAmount = -1;
        float dugAt = -10f;
        float dustAt;
        bool wasUnfinished, quitting;
        float careAt, crackAt, lastMissing;
        int lastInside;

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
            plain = body.sharedMaterial;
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

            bool unfinished = building != null && !building.isConstructed;
            // 짓는 중에는 움직임 그림을 돌리지 않는다. 연기나 후광이 오르내리면 건물이 커졌다 작아지는 것처럼 보인다.
            int tick = unfinished ? 0 : Mathf.FloorToInt(Time.time * 8f);
            Sprite sprite = null;
            string skin = building != null && !TeamMate.Owns(building) ? Skins.Worn(gameObject.tag, building.buildingRace) : "";
            // 짓는 중에는 진행률에 맞는 공사 그림을 쓴다. 크기 계산은 원래 시트 값을 그대로 쓰므로 바닥이 흔들리지 않는다.
            bool staged = false;
            if (unfinished && skin.Length > 0)
            {
                PropSheet worn = Skins.Dress(sheet, skin);
                sprite = Library.Construction(worn.name, worn.ortho, worn.centerZ, building.currentProgress);
            }
            if (unfinished && sprite == null) sprite = Library.Construction(sheet.name, sheet.ortho, sheet.centerZ, building.currentProgress);
            staged = sprite != null;
            if (sprite == null && skin.Length > 0) sprite = Library.Building(Skins.Dress(sheet, skin), tick);
            if (sprite == null) sprite = Library.Building(sheet, tick);
            original.enabled = sprite == null;
            body.enabled = sprite != null;
            if (team != null) team.enabled = sprite != null;
            if (sprite == null) return;
            body.sprite = sprite;
            if (building != null)
            {
                Material paint = TeamLook.For(building.buildingRace, false, gameObject.CompareTag("Enemy"));
                body.sharedMaterial = paint != null ? TeamLook.With(paint, sprite) : plain;
            }

            // 그림의 바닥 원반은 칸 너비의 약 85% 를 차지한다.
            float world = worldPerModel * grown / (sheet.ortho * 0.85f);
            Vector3 parent = transform.lossyScale;
            Transform t = body.transform;
            Vector3 ground = transform.position + View.Up * (offset * 0.4f * grown);
            ground.z += View.Depth(ground);
            Vector3 drawn = ground;
            if (building != null && LTMotion.Enabled)
                drawn += View.Right * wear.Update(ground, world, building.currentHP, building.maxHP, !unfinished);
            if (node != null && LTMotion.Enabled) drawn += View.Right * Dig(ground, world);
            t.SetPositionAndRotation(drawn, View.Rotation);
            Ground = ground;
            ModelScale = world;
            t.localScale = new Vector3(world / Mathf.Max(0.001f, parent.x), world / Mathf.Max(0.001f, parent.y), 1f);
            body.sortingOrder = 1;
            if (building != null && LTMotion.Enabled) { Raise(ground, world, unfinished); Shelter(ground, world); }

            if (team != null)
            {
                float ringScale = worldPerModel * 1.12f / Mathf.Max(0.001f, team.sprite.bounds.size.x);
                Transform r = team.transform;
                r.SetPositionAndRotation(ground + Vector3.forward * 0.5f, View.Rotation);
                r.localScale = new Vector3(ringScale / Mathf.Max(0.001f, parent.x), ringScale * 0.6f / Mathf.Max(0.001f, parent.y), 1f);
                team.sortingOrder = 1;
                team.color = CompareTag("Player") ? (TeamMate.Owns(building, "Player") ? UnitSkin.MateColor : new Color(0.15f, 0.55f, 1f, 0.9f)) : TeamColors.Enemy(new Color(1f, 0.2f, 0.15f, 0.9f));
            }

            body.color = unfinished && !staged ? new Color(1f, 1f, 1f, 0.35f + 0.5f * building.currentProgress)
                       : wear.Hurting ? new Color(1f, 0.78f, 0.74f) : Color.white;
        }

        /// <summary>안의 병력이 차오르면 십자 표시가 피어오르고, 균열이 난 동안에는 성벽에서 돌이 떨어진다.</summary>
        void Shelter(Vector3 ground, float world)
        {
            float now = Time.time;
            if (building.Cracked && now >= crackAt)
            {
                crackAt = now + 0.45f;
                Vector3 at = ground + View.Up * (world * Random.Range(0.5f, 1.2f)) + View.Right * (world * Random.Range(-0.8f, 0.8f));
                LTMotion.Chips(at, 0.3f, 3, new Color(0.55f, 0.4f, 0.7f));
            }
            if (now < careAt) return;
            careAt = now + 0.9f;
            float missing = 0f;
            int inside = 0;
            foreach (var u in building.garrisonedUnits)
            {
                if (u == null || u.isDead) continue;
                inside++;
                missing += Mathf.Max(0f, u.maxHP - u.currentHP) + Mathf.Max(0f, u.maxShield - u.currentShield);
            }
            // 드나든 직후에는 합계가 바뀌므로 인원이 그대로일 때만 회복으로 본다.
            if (inside > 0 && inside == lastInside && missing < lastMissing - 0.5f) LTMotion.Mend(ground, new Color(0.45f, 1f, 0.5f));
            lastInside = inside;
            lastMissing = missing;
        }

        /// <summary>캘 때마다 자원 더미가 살짝 흔들리고 조각이 튄다. 흔들릴 폭을 돌려준다.</summary>
        float Dig(Vector3 ground, float world)
        {
            int amount = node.currentAmount;
            float now = Time.time;
            if (lastAmount >= 0 && amount < lastAmount && now - dugAt > 0.3f)
            {
                dugAt = now;
                Color color = node.resourceType == ResourceType.Iron ? new Color(0.7f, 0.82f, 0.95f) : new Color(0.16f, 0.13f, 0.2f);
                LTMotion.Chips(ground + View.Up * world, 0.35f, 4, color);
            }
            lastAmount = amount;
            float shake = (now - dugAt) / 0.18f;
            return shake >= 0f && shake < 1f ? Mathf.Sin(shake * 18f) * 0.04f * world * (1f - shake) : 0f;
        }

        /// <summary>짓는 동안 먼지가 일고, 다 지으면 반짝인다. 그림의 크기는 바꾸지 않는다(공사 단계 그림으로 진행을 보인다).</summary>
        void Raise(Vector3 ground, float world, bool unfinished)
        {
            float now = Time.time;
            if (unfinished)
            {
                if (now >= dustAt)
                {
                    dustAt = now + 0.35f;
                    LTMotion.Dust(ground + View.Right * (Random.Range(-1.8f, 1.8f) * world), 0.7f * world, 2);
                }
            }
            else if (wasUnfinished)
            {
                LTMotion.Sparkle(ground + View.Up * (1.2f * world), 2f * world, 18, new Color(1f, 0.9f, 0.45f));
            }
            wasUnfinished = unfinished;
        }

        void OnApplicationQuit() { quitting = true; }

        void OnDisable()
        {
            if (quitting || building == null || building.currentHP > 0f || !gameObject.scene.isLoaded) return;
            Ruin.Leave(body, ModelScale);
        }
    }
}
