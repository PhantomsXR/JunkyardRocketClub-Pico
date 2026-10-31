using System.Threading.Tasks;
namespace JunkyardRocketClub.Multiplayer
{
    public static class HeightLanPlatform
    {
        public static async Task EnsurePermission(bool allowPrompt=true)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            using(var player=new UnityEngine.AndroidJavaClass("com.unity3d.player.UnityPlayer"))using(var activity=player.GetStatic<UnityEngine.AndroidJavaObject>("currentActivity"))using(var info=activity.Call<UnityEngine.AndroidJavaObject>("getApplicationInfo"))using(var version=new UnityEngine.AndroidJavaClass("android.os.Build$VERSION"))
            {
                // Android explicitly advises against requesting this on target SDK <=36.
                if(info.Get<int>("targetSdkVersion")>=37&&version.GetStatic<int>("SDK_INT")>=37)
                {
                    const string permission="android.permission.ACCESS_LOCAL_NETWORK";
                    if(!UnityEngine.Android.Permission.HasUserAuthorizedPermission(permission))
                    {
                        if(!allowPrompt)throw new System.InvalidOperationException("本地网络权限尚未开启，请允许后点击重新搜索");
                        var ready=new TaskCompletionSource<bool>();var callbacks=new UnityEngine.Android.PermissionCallbacks();
                        callbacks.PermissionGranted+=_=>ready.TrySetResult(true);callbacks.PermissionDenied+=_=>ready.TrySetResult(false);
                        UnityEngine.Android.Permission.RequestUserPermission(permission,callbacks);
                        if(!await ready.Task)throw new System.InvalidOperationException("请在系统设置中允许本地网络访问，再创建或加入房间");
                    }
                }
            }
#else
            await Task.CompletedTask;
#endif
        }
    }
}
