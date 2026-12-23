using UnityEngine;

namespace LineTacticsArt
{
    /// <summary>성채, 움막, 자원의 그림을 바꿔 끼운다.</summary>
    public sealed class PropSkin : MonoBehaviour
    {
        SpriteRenderer original, body;
        BaseController building;
        PropSheet sheet;
        float worldPerModel, offset;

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
            offset = -original.bounds.extents.y;
        }

        void LateUpdate()
        {
            if (building != null)
            {
                bool demon = building.buildingRace == UnitRace.Demonic;
                sheet = building.isOutpost ? (demon ? Table.HutDemonic : Table.HutHumanic)
                                           : (demon ? Table.CastleDemonic : Table.CastleHumanic);
            }

            Sprite sprite = Library.Building(sheet, Mathf.FloorToInt(Time.time * 8f));
            original.enabled = sprite == null;
            body.enabled = sprite != null;
            if (sprite == null) return;
            body.sprite = sprite;

            // 그림의 바닥 원반은 칸 너비의 약 85% 를 차지한다.
            float world = worldPerModel / (sheet.ortho * 0.85f);
            Vector3 parent = transform.lossyScale;
            Transform t = body.transform;
            Vector3 ground = transform.position + Vector3.up * (offset * 0.4f);
            ground.z += ground.y * 0.002f;
            t.SetPositionAndRotation(ground, Quaternion.identity);
            t.localScale = new Vector3(world / Mathf.Max(0.001f, parent.x), world / Mathf.Max(0.001f, parent.y), 1f);
            body.sortingOrder = 1;

            bool unfinished = building != null && !building.isConstructed;
            body.color = unfinished ? new Color(1f, 1f, 1f, 0.35f + 0.5f * building.currentProgress) : Color.white;
        }
    }
}
