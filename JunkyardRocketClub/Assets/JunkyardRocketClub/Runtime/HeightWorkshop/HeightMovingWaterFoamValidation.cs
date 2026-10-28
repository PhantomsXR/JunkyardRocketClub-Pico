#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
namespace JunkyardRocketClub
{
    public sealed class HeightMovingWaterFoamValidation:MonoBehaviour
    {
        [Serializable] sealed class Row {public string pose;public int parts,draws,pixels,maskPixels,bandPixels;}
        [Serializable] sealed class Report {public bool passed;public string failure;public List<string> checks=new List<string>(),errors=new List<string>();public List<Row> cases=new List<Row>();}
        readonly Report report=new Report();WorkshopSession s;HeightWorkshop club;WorkshopLakeSurface lake;WorkshopLakeContactFoam contact;ClubProgress original;Renderer surface;Material originalMaterial,material;Camera view;WorkshopLookDevelopment look;Vector3 oldPosition;Quaternion oldRotation;float oldFov,oldTime;string folder;
        RocketPartDefinition D(string id)=>s.shop.catalog.First(d=>d.id==id);
        public void Begin(){Application.logMessageReceived+=Log;StartCoroutine(Driver());}
        void Log(string message,string stack,LogType type){if(type==LogType.Error||type==LogType.Exception)report.errors.Add(message);}
        void Check(bool valid,string message){if(!valid){Capture("failure");throw new Exception(message);}report.checks.Add(message);}
        IEnumerator Settle(){for(int i=0;i<8;i++)yield return null;yield return new WaitForEndOfFrame();}
        void Capture(string name){if(folder==null)return;var image=ScreenCapture.CaptureScreenshotAsTexture();File.WriteAllBytes(Path.Combine(folder,name+".png"),image.EncodeToPNG());Destroy(image);}
        Color32[] Pixels(RenderTexture target)
        {var previous=RenderTexture.active;RenderTexture.active=target;var image=new Texture2D(target.width,target.height,TextureFormat.RGBA32,false,true);image.ReadPixels(new Rect(0,0,target.width,target.height),0,0);image.Apply();var pixels=image.GetPixels32();Destroy(image);RenderTexture.active=previous;return pixels;}
        int ScreenFoam()
        {var image=ScreenCapture.CaptureScreenshotAsTexture();var pixels=image.GetPixels32();Destroy(image);return pixels.Count(p=>p.r>55&&p.b>55&&p.g<12);}
        void Core(bool nose=true)
        {s.ClearAssembly();s.phase=SessionPhase.Build;Check(club.Install(D("B02"),1),"Install real PET bottle");Check(club.Install(D("P01"),1),"Install actual nozzle");Check(club.Install(D("F01"),3),"Install actual fin group");if(nose)Check(club.Install(D("N01"),1),"Install actual nose cone");club.UI.CancelSelection();s.phase=SessionPhase.Mounted;}
        void Pose(Vector3 position,Quaternion rotation)
        {s.bottle.body.position=position;s.bottle.body.rotation=rotation;s.bottle.transform.SetPositionAndRotation(position,rotation);foreach(var p in s.parts)if(p.attached)p.SyncAssemblyPose();Physics.SyncTransforms();}
        void CameraAt(Vector3 target,bool top=false)
        {float size=club.Build.LocalBounds().size.magnitude;view.fieldOfView=45;view.transform.position=target+(top?new Vector3(.2f,2,-.3f):new Vector3(.7f,.8f,-1)).normalized*Mathf.Max(.9f,size*1.7f);view.transform.LookAt(target);}
        IEnumerator Driver()
        {
            yield return new WaitForSecondsRealtime(.8f);s=FindAnyObjectByType<WorkshopSession>();club=s.heightWorkshop;lake=FindAnyObjectByType<WorkshopLakeSurface>();contact=lake.GetComponent<WorkshopLakeContactFoam>();original=s.progress;view=s.rig.view;oldPosition=view.transform.position;oldRotation=view.transform.rotation;oldFov=view.fieldOfView;oldTime=Time.timeScale;
            folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/MovingWaterFoamV16/"+(club.UI.Touch?"Phone":"PC")));Directory.CreateDirectory(folder);s.progress=new ClubProgress(Path.Combine(Path.GetTempPath(),"jrc-moving-water-"+Guid.NewGuid().ToString("N")+".json"),true);s.progress.data.owned=s.shop.catalog.Select(d=>d.id).ToList();s.progress.data.tutorialSkipped=true;club.Tutorial.enabled=false;club.GetComponent<HeightWorkshopInput>().enabled=false;club.UI.Document.rootVisualElement.style.visibility=Visibility.Hidden;
            look=FindAnyObjectByType<WorkshopLookDevelopment>();if(look)look.SetFlightFocus(true);surface=lake.GetComponent<Renderer>();originalMaterial=surface.sharedMaterial;material=new Material(originalMaterial);surface.sharedMaterial=material;Time.timeScale=0;
            var stack=new Stack<IEnumerator>();stack.Push(Run());while(stack.Count>0){bool more=false;object next=null;try{more=stack.Peek().MoveNext();if(more)next=stack.Peek().Current;}catch(Exception e){report.failure=e.ToString();break;}if(!more){stack.Pop();continue;}if(next is IEnumerator nested){stack.Push(nested);continue;}yield return next;}
            surface.sharedMaterial=originalMaterial;Destroy(material);if(look)look.SetFlightFocus(false);view.transform.SetPositionAndRotation(oldPosition,oldRotation);view.fieldOfView=oldFov;Time.timeScale=oldTime;s.ClearAssembly();s.phase=SessionPhase.Build;s.progress=original;Application.logMessageReceived-=Log;report.passed=report.failure==null&&report.errors.Count==0;File.WriteAllText(Path.Combine(folder,"validation.json"),JsonUtility.ToJson(report,true));Debug.Log("MOVING WATER FOAM "+(report.passed?"PASS":"FAIL")+" "+report.checks.Count+" / "+report.failure);UnityEditor.EditorApplication.isPlaying=false;
        }
        IEnumerator Case(string name,Vector3 position,Quaternion rotation,bool top=false)
        {
            Pose(position,rotation);CameraAt(position,top);yield return Settle();Check(contact.ContributorCount>0,name+" finds wet mesh contributors");Check(contact.DrawCount>0,name+" draws actual rocket meshes");
            var raw=Pixels(contact.SilhouetteTexture);var band=Pixels(contact.ContactTexture);int maskCount=raw.Count(p=>p.r>64),bandCount=band.Count(p=>p.r>30||p.g>30);Check(maskCount>20&&bandCount>20,name+" has both a submerged silhouette and an exterior band");
            int interior=0,filled=0;for(int i=0;i<raw.Length;i++)if(raw[i].r>250){interior++;if(band[i].r>20||band[i].g>20)filled++;}Check(interior>0&&filled<interior*.01f,name+" does not paint the transparent bottle interior white");
            material.SetFloat("_DebugFoam",2);yield return Settle();int pixels=ScreenFoam();Check(pixels>40,name+" displays dynamic foam on the rendered lake");Capture(name+"-mask");material.SetFloat("_DebugFoam",0);yield return Settle();Capture(name);report.cases.Add(new Row{pose=name,parts=contact.ContributorCount,draws=contact.DrawCount,pixels=pixels,maskPixels=maskCount,bandPixels=bandCount});
        }
        IEnumerator Run()
        {
            Check(contact&&contact.CaptureMaterial,"Runtime mask uses a retained material resource");Check(contact.CaptureMaterial.shader.isSupported&&!UnityEditor.ShaderUtil.GetShaderMessages(contact.CaptureMaterial.shader).Any(m=>m.severity==UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error),"Contact shader compiles on the active graphics API");Core();
            Check(s.bottle.Visual.GetComponentsInChildren<Renderer>().Any(r=>r.sharedMaterials.Any(m=>m&&m.shader.name=="JunkyardRocketClub/Polished PET")),"Validate the actual transparent PET material");
            var point=new Vector3(2,WorkshopLakeSurface.Level,23);yield return Case("horizontal",point,Quaternion.Euler(90,0,25));yield return Case("top-view",point,Quaternion.Euler(90,0,25),true);yield return Case("tilted",point,Quaternion.Euler(40,25,10));yield return Case("upright",point,Quaternion.identity);
            var next=point+new Vector3(1.4f,0,1.1f);yield return Case("translated",next,Quaternion.Euler(90,70,0));var rect=contact.ContactRect;Check(next.x>=rect.x&&next.x<=rect.x+rect.z&&next.z>=rect.y&&next.z<=rect.y+rect.w,"Contact region follows translation in both world axes");
            material.SetFloat("_DebugFoam",2);Pose(next+Vector3.up*1.2f,Quaternion.Euler(90,70,0));CameraAt(next);yield return Settle();Check(contact.ContributorCount==0&&ScreenFoam()==0,"Lifting the rocket clears contact foam without a ghost at its old location");Check(Pixels(contact.ContactTexture).All(p=>p.r==0&&p.g==0),"Inactive contact render target is cleared");
            Pose(next-Vector3.up*1.2f,Quaternion.Euler(90,70,0));yield return Settle();Check(contact.ContributorCount==0&&ScreenFoam()==0,"Fully submerged rocket has no false surface outline");
            Pose(new Vector3(40,WorkshopLakeSurface.Level,23),Quaternion.Euler(90,70,0));yield return Settle();Check(contact.ContributorCount==0,"Objects outside the lake are excluded");material.SetFloat("_DebugFoam",0);
            s.phase=SessionPhase.Build;s.ClearAssembly();Check(club.Install(D("B02"),1)&&club.Install(D("P01"),1),"Prepare parallel rocket");Check(club.Build.Add(D("J03"),"root"),"Install parallel frame");string joint=club.Build.Nodes.Last().instanceId;
            foreach(string socket in new[]{"left","right"}){Check(club.Build.Add(D("B01"),joint+"/"+socket),"Install independent bottle "+socket);string bottle=club.Build.Nodes.Last().instanceId;Check(club.Build.Add(D("P01"),bottle+"/bottom"),"Install branch nozzle");}s.phase=SessionPhase.Mounted;
            yield return Case("parallel-bottles",point,Quaternion.Euler(90,0,0),true);Check(contact.ContributorCount>=3,"Parallel bottle contours contribute together");
            Check(contact.ContactTexture.width==256&&contact.ContactTexture.height==256,"Contact target stays at 256 square pixels on both platforms");
        }
    }
}
#endif
