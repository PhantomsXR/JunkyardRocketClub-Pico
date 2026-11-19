#if UNITY_EDITOR && UNITY_IOS
using System.IO;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.iOS.Xcode;
namespace JunkyardRocketClub.Editor
{
    public static class HeightFriendIOSPermissions
    {
        [PostProcessBuild(125)]public static void Configure(BuildTarget target,string path)
        {
            if(target!=BuildTarget.iOS)return;
            var file=Path.Combine(path,"Info.plist");var plist=new PlistDocument();plist.ReadFromFile(file);
            // System DNS-SD uses Bonjour; no raw multicast entitlement is needed.
            if(!plist.root.values.ContainsKey("NSLocalNetworkUsageDescription"))plist.root.SetString("NSLocalNetworkUsageDescription","Connect with friends on the same Wi-Fi to play a local rocket match. 用于与同一 Wi-Fi 下的朋友进行局域网火箭比赛。");
            var services=plist.root.values.TryGetValue("NSBonjourServices",out var existing)?existing.AsArray():plist.root.CreateArray("NSBonjourServices");
            if(!services.values.Exists(v=>v.AsString()=="_jrcparty._tcp"))services.AddString("_jrcparty._tcp");
            services.values.RemoveAll(v=>v.AsString()=="_jrcview._tcp");
            plist.WriteToFile(file);
            XRObserver.Editor.ObserverIOSNetworking.ConfigureExport(path);
        }
    }
}
#endif
