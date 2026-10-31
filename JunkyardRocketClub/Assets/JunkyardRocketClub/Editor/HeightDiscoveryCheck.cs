#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using JunkyardRocketClub.Multiplayer;
using JunkyardRocketClub.Verification;
using UnityEditor;
using UnityEngine;
namespace JunkyardRocketClub.Editor
{
    public static class HeightDiscoveryCheck
    {
        [Serializable]sealed class Report{public bool passed;public string failure,scope="Actual system DNS-SD publish/resolve/remove and bounded metadata validation; does not simulate a connected player";public List<string> checks=new List<string>();}
        static Report report;
        static void Check(bool ok,string text){if(!ok)throw new InvalidOperationException(text);report.checks.Add(text);}
        static async Task Wait(Func<bool> done,HeightLanDiscovery host,HeightLanDiscovery browser,string name)
        {double end=EditorApplication.timeSinceStartup+25;while(!done()){host.Tick();browser.Tick();if(EditorApplication.timeSinceStartup>end)throw new TimeoutException(name+" host="+host.Error+" browser="+browser.Error);await Task.Yield();}}
        [MenuItem("Junkyard Rocket Club/Validation/Multiplayer - native discovery (no build)")]
        public static async void Run()
        {
            report=new Report();HeightLanDiscovery host=null,browser=null;
            try
            {
                string pin=new string('a',64),sig=new string('b',64),id=Guid.NewGuid().ToString("N");var values=new Dictionary<string,string>{{"v","1"},{"pin",pin},{"sig",sig},{"room",id},{"name","房主 <JRC>"}};
                Check(HeightLanDiscovery.TryOffer("192.168.1.20",33888,values,sig,out var parsed)&&parsed.compatible&&parsed.name=="房主 <JRC>","Unicode authored name and pinned private endpoint accepted");
                Check(!HeightLanDiscovery.TryOffer("8.8.8.8",33888,values,sig,out _),"Public endpoint rejected");Check(!HeightLanDiscovery.TryOffer("::1",33888,values,sig,out _),"Unsupported IPv6 endpoint rejected");Check(!HeightLanDiscovery.TryOffer("192.168.1.20",65536,values,sig,out _),"Invalid port rejected");
                Check(HeightLanDiscovery.TryOffer("192.168.1.20",33888,values,new string('c',64),out var incompatible)&&!incompatible.compatible,"Incompatible versions remain visible but not joinable");
                foreach(string key in new[]{"room","pin","sig"}){var bad=new Dictionary<string,string>(values);bad[key]="invalid";Check(!HeightLanDiscovery.TryOffer("192.168.1.20",33888,bad,sig,out _),"Invalid "+key+" rejected");}
                var nameBad=new Dictionary<string,string>(values);nameBad["name"]="hidden\nname";Check(!HeightLanDiscovery.TryOffer("192.168.1.20",33888,nameBad,sig,out _),"Control characters rejected");
                var pack=typeof(HeightLanDiscovery).GetMethod("Txt",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic);var unpack=typeof(HeightLanDiscovery).GetMethod("ReadTxt",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic);
                var txt=(byte[])pack.Invoke(null,new object[]{values});var read=(Dictionary<string,string>)unpack.Invoke(null,new object[]{txt});Check(values.All(v=>read[v.Key]==v.Value),"Bounded TXT preserves all public metadata");
                Check(((Dictionary<string,string>)unpack.Invoke(null,new object[]{new byte[]{255,1,2}})).Count==0,"Truncated TXT rejected");Check(!read.Keys.Any(k=>k.Contains("token")||k.Contains("ownerKey")),"No resume or host credential advertised");
                var parts=AssetDatabase.LoadAssetAtPath<WorkshopAssets>("Assets/JunkyardRocketClub/Data/WorkshopAssets.asset").parts;
                double now=0;var lobby=new HeightMatchRoom(parts,()=>now);lobby.Join("host","房主",out _);lobby.Join("guest","朋友",out _);lobby.Disconnect("guest");now=10;Check(lobby.Resume("guest")&&lobby.State.members.Count==2,"Lobby disconnect resumes original identity and slot");
                lobby.Disconnect("guest");now+=31;lobby.Heartbeat("host");lobby.Tick();Check(lobby.State.members.Count==1,"Expired lobby guest slot is released");
                lobby.Disconnect("host");now+=29;Check(lobby.Resume("host"),"Lobby host can resume within grace period");lobby.Disconnect("host",true);Check(lobby.State.phase==HeightMatchPhase.Closed,"Voluntary lobby host exit closes room");
                host=new HeightLanDiscovery(sig);browser=new HeightLanDiscovery(sig);browser.Browse();host.Publish(values["name"],id,33888,pin);
                await Wait(()=>browser.Rooms.Any(r=>r.roomId==id),host,browser,"Native browse");var room=browser.Rooms.First(r=>r.roomId==id);
                Check(room.port==33888&&room.pin==pin&&room.version==sig&&room.name==values["name"],"Actual native Bonjour/DNS-SD preserves port, pin, version and name");
                Check(browser.Rooms.Count(r=>r.roomId==id)==1,"Multiple interfaces do not duplicate a room");
                host.StopPublish();await Wait(()=>browser.Rooms.All(r=>r.roomId!=id),host,browser,"Native withdrawal");Check(true,"Native withdrawal removes stale listing");
            }
            catch(Exception e){report.failure=e.ToString();}
            finally{host?.Dispose();browser?.Dispose();report.passed=report.failure==null;Directory.CreateDirectory(HeightCrossEditorCheck.Root);File.WriteAllText(Path.Combine(HeightCrossEditorCheck.Root,"native-discovery.json"),JsonUtility.ToJson(report,true));Debug.Log("NATIVE DISCOVERY passed="+report.passed+" "+report.failure);}
        }
    }
}
#endif
