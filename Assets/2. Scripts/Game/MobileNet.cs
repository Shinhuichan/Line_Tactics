using UnityEngine;

// Android 17(SDK 37)을 겨냥해 빌드하면, 같은 공유기의 기기와 통신하기 전에 허락을 받아야 한다.
// 그보다 낮게 빌드한 앱은 인터넷 권한만으로 되고, 요청하지 않는다.
public static class MobileNet
{
    public static void AskPermission()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        using var version = new AndroidJavaClass("android.os.Build$VERSION");
        if (version.GetStatic<int>("SDK_INT") < 37) return;
        using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
        using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
        using var info = activity.Call<AndroidJavaObject>("getApplicationInfo");
        if (info.Get<int>("targetSdkVersion") < 37) return;
        const string LOCAL = "android.permission.ACCESS_LOCAL_NETWORK";
        if (!UnityEngine.Android.Permission.HasUserAuthorizedPermission(LOCAL))
            UnityEngine.Android.Permission.RequestUserPermission(LOCAL);
#endif
    }
}
