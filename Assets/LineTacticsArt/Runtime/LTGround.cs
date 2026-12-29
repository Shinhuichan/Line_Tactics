using UnityEngine;
using UnityEngine.SceneManagement;

namespace LineTacticsArt
{
    /// <summary>씬의 단색 바닥(Field)을 풀밭과 길 그림으로 바꿔 보여 준다. 씬 파일은 고치지 않는다.</summary>
    public static class LTGround
    {
        const float GrassTile = 8f;                 // 무늬 한 장의 월드 크기
        const float RoadWidth = 12f;
        const float RoadLength = 150f;
        static readonly Vector2 Area = new Vector2(160f, 260f); // 카메라를 돌린 가로 화면까지 덮는다

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Hook()
        {
            SceneManager.sceneLoaded -= OnLoaded;
            SceneManager.sceneLoaded += OnLoaded; // 다시 시작해도 깔린다.
        }

        static void OnLoaded(Scene scene, LoadSceneMode mode)
        {
            if (!Art.Enabled) return;
            var field = GameObject.Find("Field");
            var old = field != null ? field.GetComponent<SpriteRenderer>() : null;
            if (old == null) return;

            var root = new GameObject("[LineTacticsGround]");
            SceneManager.MoveGameObjectToScene(root, scene);
            float z = field.transform.position.z;
            bool grass = Lay(root.transform, "grass", GrassTile, Area, z, old);
            if (!grass) return;
            Lay(root.transform, "road", RoadWidth, new Vector2(RoadWidth, RoadLength), z - 0.01f, old);
            old.enabled = false;
        }

        static bool Lay(Transform parent, string name, float tile, Vector2 size, float z, SpriteRenderer like)
        {
            var texture = Resources.Load<Texture2D>("LTArt/Ground/" + name);
            if (texture == null) return false;
            texture.wrapMode = TextureWrapMode.Repeat;
            var sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f),
                texture.width / tile, 0, SpriteMeshType.FullRect);

            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(0f, 0f, z);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.drawMode = SpriteDrawMode.Tiled;
            // 길이만 바뀌어도 자갈과 풀 무늬의 크기는 그대로 유지한다.
            renderer.tileMode = SpriteTileMode.Continuous;
            renderer.size = size;
            renderer.sharedMaterial = like.sharedMaterial;
            renderer.sortingOrder = like.sortingOrder;
            return true;
        }
    }
}
