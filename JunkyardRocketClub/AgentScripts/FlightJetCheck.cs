using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Collections;
using JunkyardRocketClub;
using UnityEngine;

public static class FlightJetCheck
{
    [Serializable] public class Report { public bool passed; public string error;public int frames;public List<string> checks=new List<string>();public List<string> observations=new List<string>(); }
    public static Task<string> RunBefore()=>Run(true);
    public static Task<string> RunAfter()=>Run(false);
    static async Task<string> Run(bool before)
    {
        if(!Application.isPlaying)throw new Exception("Start Editor Play Mode.");
        var s=UnityEngine.Object.FindAnyObjectByType<WorkshopSession>();var original=s.progress;float oldTime=Time.timeScale;int start=Time.frameCount;
        var report=new Report();string folder="Builds/Validation/FlightJet";Directory.CreateDirectory(folder);
        void Check(bool ok,string message){if(!ok)throw new Exception(message);report.checks.Add(message);}
        async Task Wait(Func<bool> done,float seconds=12){float until=Time.realtimeSinceStartup+seconds;while(!done()&&Time.realtimeSinceStartup<until)await Task.Delay(10);Check(done(),"Reached expected flight stage");}
        async Task Capture(string name){ScreenCapture.CaptureScreenshot(folder+"/"+(before?"before-":"after-")+name+".png");await Task.Delay(70);}
        async Task CaptureNozzle(string name)
        {
            var completed=new TaskCompletionSource<bool>();s.StartCoroutine(AtEndOfFrame());await completed.Task;
            IEnumerator AtEndOfFrame()
            {
            yield return new WaitForEndOfFrame();
            // Auxiliary camera records the actual live PhysX rocket and world-space spray.
            // The normal flight camera is still transitioning when liquid first ejects.
            var go=new GameObject("Flight jet validation camera");var camera=go.AddComponent<Camera>();camera.CopyFrom(s.rig.view);camera.enabled=false;
            var target=new RenderTexture(960,960,24);var old=RenderTexture.active;Texture2D texture=null;
            try
            {
                camera.targetTexture=target;camera.fieldOfView=50;camera.nearClipPlane=.01f;
                var nozzle=s.bottle.transform.position-s.bottle.transform.up*(s.bottle.definition.height*.5f+.045f);
                var focus=nozzle-s.bottle.transform.up*.20f;camera.transform.position=focus+new Vector3(.65f,.12f,-1.4f);camera.transform.LookAt(focus);
                camera.Render();RenderTexture.active=target;texture=new Texture2D(960,960,TextureFormat.RGB24,false);texture.ReadPixels(new Rect(0,0,960,960),0,0);texture.Apply();
                File.WriteAllBytes(folder+"/"+(before?"before-":"after-")+name+"-nozzle.png",texture.EncodeToPNG());
            }
            catch(Exception e){completed.TrySetException(e);}
            finally{RenderTexture.active=old;if(texture)UnityEngine.Object.Destroy(texture);UnityEngine.Object.Destroy(target);UnityEngine.Object.Destroy(go);completed.TrySetResult(true);}
            }
        }
        try
        {
            string path=Path.GetFullPath(folder+"/isolated-"+(before?"before":"after")+".json");
            foreach(var suffix in new[]{"",".bak",".tmp"})if(File.Exists(path+suffix))File.Delete(path+suffix);
            s.progress=new ClubProgress(path);s.progress.data.goals=8;s.progress.data.coins=10000;foreach(var d in s.shop.catalog)s.progress.data.owned.Add(d.id);
            s.ClearAssembly();s.phase=SessionPhase.Build;s.pressure=0;Time.timeScale=2;
            WorkshopPart Add(string prefix){var d=s.shop.catalog.First(x=>x.id.StartsWith(prefix));var p=WorkshopPart.Spawn(d,s,new Vector3(-.5f,1.3f,0));Check(s.TryInstall(p,true),"Install "+d.id);return p;}
            Add("01");Add("03");Add("06");Add("04");Add("04");Add("04");
            foreach(string liquid in before?new[]{"cola"}:new[]{"cola","water","soda"})
            {
                s.liquid=WorkshopAssets.Active.liquids.First(x=>x.id==liquid);s.fill=.3f;s.launchPower=.55f;s.launchAngle=0;s.QuickLaunch();
                await Wait(()=>s.phase==SessionPhase.Flying);await Task.Delay(35);
                var trail=s.bottle.GetComponent<TrailRenderer>();
                if(before){Check(trail&&trail.emitting,"Reproduced continuous flight ribbon");report.observations.Add("Ribbon shader="+trail.sharedMaterial.shader.name+", surface="+trail.sharedMaterial.GetFloat("_Surface")+", color="+trail.sharedMaterial.color);}
                else Check(!trail,"No continuous ribbon on "+liquid+" launch");
                var mist=s.feedback.GetComponentsInChildren<ParticleSystem>().First(x=>x.name=="Water jet droplets");
                if(!before)
                {
                    Check(mist.particleCount>0,"Visible nozzle droplets during "+liquid+" propulsion");
                    Check(mist.main.startColor.color.a<.8f,"Spray uses translucent tint");
                    Check(mist.GetComponent<ParticleSystemRenderer>().sharedMaterial.renderQueue>=3000,"Spray uses transparent material");
                }
                await CaptureNozzle(liquid);await Capture(liquid+"-powered");
                await Wait(()=>s.VisibleWaterFraction<.0001f||s.phase==SessionPhase.Result);
                await Task.Delay(350);
                if(!before)Check(mist.particleCount==0,"Droplets expire after "+liquid+" fuel is exhausted");
                await Wait(()=>s.phase==SessionPhase.Flying&&s.LiveVelocity.y<-.3f||s.phase==SessionPhase.Result);
                await Capture(liquid+"-descent");
                if(before)Check(trail&&trail.emitting,"Reproduced ribbon still emitting on descent");
                else{Check(!s.bottle.GetComponent<TrailRenderer>(),"No ribbon on "+liquid+" descent");Check(mist.particleCount==0,"No spray on unpowered "+liquid+" descent");}
                await Wait(()=>s.phase==SessionPhase.Result);
                Check(s.LastReport!=null&&s.LastReport.landed,liquid+" flight landed normally");s.Retry(null,false);await Wait(()=>!s.IsTransferring);await Task.Delay(100);
                if(!before)Check(mist.particleCount==0,"Retry clears spray for "+liquid);
            }
            Check(Time.frameCount-start>100,"Actual Editor player frames advanced");report.passed=true;
        }
        catch(Exception e){report.error=e.ToString();}
        finally
        {
            // Keep settlement isolated even when a check fails during an active flight.
            if(s.phase==SessionPhase.Flying){s.ClearAssembly();s.phase=SessionPhase.Build;}
            s.progress=original;Time.timeScale=oldTime;report.frames=Time.frameCount-start;
        }
        string json=JsonUtility.ToJson(report,true);File.WriteAllText(folder+"/"+(before?"before":"after")+".json",json);return json;
    }
}
