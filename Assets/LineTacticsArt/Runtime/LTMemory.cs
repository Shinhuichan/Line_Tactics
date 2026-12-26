using UnityEngine;
using UnityEngine.SceneManagement;

namespace LineTacticsArt
{
    /// <summary>
    /// 장면을 새로 부를 때마다 잘라 둔 그림 목록을 비우고 안 쓰는 그림을 메모리에서 내린다.
    /// 비우지 않으면 지난 판들의 종족과 스킨 시트가 계속 쌓여 메모리가 모자란다.
    /// </summary>
    static class Memory
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Hook()
        {
            SceneManager.sceneLoaded -= OnLoaded;
            SceneManager.sceneLoaded += OnLoaded;
        }

        static void OnLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Single) return;
            Library.Reset();
            AreaFx.Reset();
            Stage.Reset();
            Skins.Release();
            Resources.UnloadUnusedAssets(); // 지금 화면에서 쓰는 그림은 남는다
        }
    }
}
