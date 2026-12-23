using UnityEngine;

namespace LineTacticsArt
{
    /// <summary>성채, 움막, 자원의 그림을 바꿔 끼운다.</summary>
    public sealed class PropSkin : MonoBehaviour
    {
        SpriteRenderer original, body, team;
        BaseController building;
        PropSheet sheet;
        float worldPerModel, offset;

        /// <summary>성채 유닛을 세울 때 쓰는, 그림의 바닥 중심과 모형 1 유닛의 월드 크기.</summary>
        public Vector3 Ground { get; private set; }
        public float ModelScale { get; private set; }
        public PropSheet Sheet => sheet;

        void Start()
        {
            building = GetComponent<BaseController>();
            var node = GetComponent<ResourceNode>();
            original = GetComponentInChildren<SpriteRenderer>();
            if (original == null) { enabled = false; return; }

            if (node != null) sheet = node.resourceType == ResourceType.Iron ? Table.Iron : Table.Oil;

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

            Sprite sprite = Library.Building(sheet, Mathf.FloorToInt(Time.time * 8f));
            original.enabled = sprite == null;
            body.enabled = sprite != null;
            if (team != null) team.enabled = sprite != null;
            if (sprite == null) return;
            body.sprite = sprite;

            // 그림의 바닥 원반은 칸 너비의 약 85% 를 차지한다.
            float world = worldPerModel / (sheet.ortho * 0.85f);
            Vector3 parent = transform.lossyScale;
            Transform t = body.transform;
            Vector3 ground = transform.position + Vector3.up * (offset * 0.4f);
            ground.z += ground.y * 0.002f;
            t.SetPositionAndRotation(ground, Quaternion.identity);
            Ground = ground;
            ModelScale = world;
            t.localScale = new Vector3(world / Mathf.Max(0.001f, parent.x), world / Mathf.Max(0.001f, parent.y), 1f);
            body.sortingOrder = 1;

            if (team != null)
            {
                float ringScale = worldPerModel * 1.12f / Mathf.Max(0.001f, team.sprite.bounds.size.x);
                Transform r = team.transform;
                r.SetPositionAndRotation(ground + Vector3.forward * 0.5f, Quaternion.identity);
                r.localScale = new Vector3(ringScale / Mathf.Max(0.001f, parent.x), ringScale * 0.6f / Mathf.Max(0.001f, parent.y), 1f);
                team.sortingOrder = 1;
                team.color = CompareTag("Player") ? new Color(0.15f, 0.55f, 1f, 0.9f) : new Color(1f, 0.2f, 0.15f, 0.9f);
            }

            bool unfinished = building != null && !building.isConstructed;
            body.color = unfinished ? new Color(1f, 1f, 1f, 0.35f + 0.5f * building.currentProgress) : Color.white;
        }
    }
}
