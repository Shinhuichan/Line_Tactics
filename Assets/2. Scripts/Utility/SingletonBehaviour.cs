using UnityEngine;

// 씬을 다시 불러오는 동안에는 파괴 중인 오브젝트(OnDisable 등)가 싱글톤을 새로 만들지 못하게 막는다.
// 그러지 않으면 빈 매니저가 새 씬에 남아 진짜 매니저를 밀어낸다.
public static class SingletonReload
{
    public static bool IsReloading = false;
}

public abstract class SingletonBehaviour<T> : MonoBehaviour where T : MonoBehaviour
{
    private static T _instance;
    private static bool _isQuitting = false;
    private static object _lock = new object();

    public static T I
    {
        get
        {
            if (_isQuitting) return null;

            lock (_lock)
            {
                // 1. 인스턴스가 있는데, 유니티 상에서 파괴된 객체라면 null 처리 (좀비 방지)
                if (_instance != null && _instance as MonoBehaviour == null)
                {
                    _instance = null;
                }

                if (_instance != null)
                    return _instance;

                _instance = FindFirstObjectByType<T>();

                if (_instance != null)
                    return _instance;

                if (SingletonReload.IsReloading) return null;

                GameObject singletonObject = new GameObject(typeof(T).Name);
                _instance = singletonObject.AddComponent<T>();
                return _instance;
            }
        }
    }

    protected abstract bool IsDontDestroy();

    protected virtual void Awake()
    {
        if (_instance == null)
        {
            _instance = this as T;
            if (IsDontDestroy())
            {
                DontDestroyOnLoad(this.gameObject);
            }
        }
        else if (_instance != this)
        {
            Destroy(gameObject);
        }
    }

    // 🌟 [핵심 수정] 파괴될 때 static 변수 초기화
    protected virtual void OnDestroy()
    {
        if (_instance == this)
        {
            _instance = null;
        }
    }

    protected virtual void OnApplicationQuit()
    {
        _isQuitting = true;
    }
}