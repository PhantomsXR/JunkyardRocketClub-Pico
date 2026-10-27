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
    public sealed class HeightLandingContactProbe:MonoBehaviour
    {
        public WorkshopLaunchStand stand;public bool hitCradle;public float firstContact=-1;public string surface;
        void OnCollisionEnter(Collision contact)
        {if(!stand.Surfaces.Contains(contact.collider))return;hitCradle=true;if(firstContact<0){firstContact=Time.time;surface=contact.collider.name;}}
    }
    public sealed class HeightLandingValidation:MonoBehaviour
    {
        [Serializable] sealed class Case
        {public string name,surface;public float peak,ascentTilt,descentTilt,descentSpin,overlap;public bool armed,landed;}
        [Serializable] sealed class Outcome
        {public bool passed,mobile;public string error;public List<string> checks=new List<string>(),errors=new List<string>();public List<Case> cases=new List<Case>();}
        readonly Outcome result=new Outcome();WorkshopSession s;HeightWorkshop club;ClubProgress original;float oldTime;string folder;
        public void Begin(){Application.logMessageReceived+=Log;StartCoroutine(Driver());}
        void Log(string message,string stack,LogType type){if(type==LogType.Error||type==LogType.Exception)result.errors.Add(message);}
        void Check(bool value,string text){if(!value)throw new Exception(text);result.checks.Add(text);}
        IEnumerator Driver()
        {
            yield return null;yield return null;s=FindAnyObjectByType<WorkshopSession>();club=s.heightWorkshop;original=s.progress;oldTime=Time.timeScale;
            result.mobile=s.rig.touch;folder="Builds/Validation/HeightLanding/"+(result.mobile?"Mobile":"PC");Directory.CreateDirectory(folder);
            var save=Path.GetFullPath(folder+"/runs/"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(save);s.progress=new ClubProgress(save+"/save.json",true);
            s.progress.data.owned=s.shop.catalog.Select(d=>d.id).ToList();s.progress.data.tutorialSkipped=true;Time.timeScale=2;
            var stack=new Stack<IEnumerator>();stack.Push(Run());
            while(stack.Count>0)
            {bool more=false;object next=null;try{more=stack.Peek().MoveNext();if(more)next=stack.Peek().Current;}catch(Exception e){result.error=e.ToString();break;}if(!more){stack.Pop();continue;}if(next is IEnumerator nested){stack.Push(nested);continue;}yield return next;}
            s.progress=original;Time.timeScale=oldTime;Application.logMessageReceived-=Log;result.passed=result.error==null&&result.errors.Count==0;
            File.WriteAllText(folder+"/validation.json",JsonUtility.ToJson(result,true));Debug.Log("LANDING "+(result.mobile?"MOBILE":"PC")+" "+(result.passed?"PASS":"FAIL")+" "+result.error);UnityEditor.EditorApplication.isPlaying=false;
        }
        RocketPartDefinition D(string id)=>s.shop.catalog.First(d=>d.id==id);
        void Core(bool nose,string bottle="B02",string nozzle="P01",string fin="F01",string cone="N01")
        {s.ClearAssembly();s.ReloadFlightReports();s.phase=SessionPhase.Build;s.liquid=WorkshopAssets.Active.liquids.First(d=>d.id=="water");s.fill=s.pressure=0;club.Install(D(bottle),1);club.Install(D(nozzle),1);club.Install(D(fin),3);if(nose)club.Install(D(cone),1);club.UI.CancelSelection();}
        IEnumerator Transfer(){float until=Time.realtimeSinceStartup+5;while(s.IsTransferring&&Time.realtimeSinceStartup<until)yield return null;yield return null;Check(!s.IsTransferring,"Rocket transfer finishes");}
        void Capture(string name){var image=ScreenCapture.CaptureScreenshotAsTexture();File.WriteAllBytes(folder+"/"+name+".png",image.EncodeToPNG());Destroy(image);}
        float Overlap(Rigidbody body,WorkshopLaunchStand stand)
        {float maximum=0;foreach(var shape in body.GetComponentsInChildren<Collider>())if(shape.enabled&&shape.attachedRigidbody==body&&!shape.isTrigger)foreach(var surface in stand.Surfaces)if(Physics.ComputePenetration(shape,shape.transform.position,shape.transform.rotation,surface,surface.transform.position,surface.transform.rotation,out _,out float depth))maximum=Mathf.Max(maximum,depth);return maximum;}
        IEnumerator Fly(string name,float pressure=48,float fill=.3f,bool expectTurn=true)
        {
            var row=new Case{name=name};result.cases.Add(row);club.Advance();club.SetFill(fill);club.SetPressure(pressure);club.Advance();yield return Transfer();club.Advance();
            float until=Time.realtimeSinceStartup+35,contactAt=-1;bool descentShot=false,contactShot=false;
            while(s.phase!=SessionPhase.Result&&Time.realtimeSinceStartup<until)
            {
                yield return new WaitForEndOfFrame();if(s.phase!=SessionPhase.Flying)continue;
                var physics=s.bottle.GetComponent<RocketPhysics>();var body=s.bottle.body;row.armed|=physics.PadCollisionArmed;
                if(s.LiveVelocity.y< -2&&!s.IsSettling)
                {row.descentTilt=Mathf.Max(row.descentTilt,Vector3.Angle(body.rotation*Vector3.up,Vector3.up));row.descentSpin=Mathf.Max(row.descentSpin,body.angularVelocity.magnitude);if(!descentShot&&row.descentTilt>55){Capture(name+"-descent");descentShot=true;}}
                if(s.IsSettling){if(contactAt<0)contactAt=Time.time;if(Time.time-contactAt>.1f)row.overlap=Mathf.Max(row.overlap,Overlap(body,s.GetComponent<WorkshopLaunchStand>()));if(!contactShot){Capture(name+"-contact");contactShot=true;}}
            }
            row.landed=s.phase==SessionPhase.Result&&s.LastReport!=null&&s.LastReport.landed;row.peak=s.phase==SessionPhase.Result?s.lastHeight:s.LivePeak;row.ascentTilt=s.CurrentReport?.maximumAscentTilt??0;
            Check(s.phase==SessionPhase.Result&&row.landed,name+" produces a completed physical landing");Check(row.armed,name+" re-arms cradle collision after clearing the release stem");
            if(expectTurn)Check(row.descentTilt>45&&row.descentSpin>.15f,name+" rotates during descent instead of remaining axially locked");Check(row.overlap<.02f,name+" has no sustained deep overlap with the cradle");
            Capture(name+"-settled");until=Time.realtimeSinceStartup+5;while(!club.FlightCamera.ResultsReady&&Time.realtimeSinceStartup<until)yield return null;
        }
        IEnumerator Drop(string name,Quaternion rotation,Vector3 offset)
        {
            var originalBody=s.bottle.body;var stand=s.GetComponent<WorkshopLaunchStand>();var row=new Case{name=name};result.cases.Add(row);
            var go=new GameObject("Isolated actual-assembly collision drop");go.transform.SetPositionAndRotation(new Vector3(0,3.8f,5.5f)+offset,rotation);
            foreach(var source in originalBody.GetComponentsInChildren<Collider>())if(source.enabled&&!source.isTrigger&&source.attachedRigidbody==originalBody)
            {
                var proxy=new GameObject(source.name);proxy.transform.SetParent(go.transform,false);proxy.transform.localPosition=originalBody.transform.InverseTransformPoint(source.transform.position);proxy.transform.localRotation=Quaternion.Inverse(originalBody.rotation)*source.transform.rotation;proxy.transform.localScale=source.transform.lossyScale;
                Collider shape;
                if(source is CapsuleCollider cap){var c=proxy.AddComponent<CapsuleCollider>();c.center=cap.center;c.direction=cap.direction;c.height=cap.height;c.radius=cap.radius;shape=c;}
                else if(source is BoxCollider box){var c=proxy.AddComponent<BoxCollider>();c.center=box.center;c.size=box.size;shape=c;}else continue;
                shape.sharedMaterial=source.sharedMaterial;
            }
            foreach(var part in s.parts.Where(p=>p.attached&&!p.flightDetached)){var holder=new GameObject(part.name);holder.transform.SetParent(go.transform,false);holder.transform.localPosition=part==s.bottle?Vector3.zero:part.assemblyPosition;holder.transform.localRotation=part==s.bottle?Quaternion.identity:part.assemblyRotation;WorkshopArt.PartVisual(part.definition,holder.transform);}
            var body=go.AddComponent<Rigidbody>();body.mass=originalBody.mass;body.useGravity=true;body.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;body.solverIterations=12;body.solverVelocityIterations=8;body.linearVelocity=Vector3.down*40;
            var probe=go.AddComponent<HeightLandingContactProbe>();probe.stand=stand;originalBody.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;originalBody.isKinematic=true;originalBody.detectCollisions=false;originalBody.position=new Vector3(5,2,0);
            var view=s.rig.view;var position=view.transform.position;var cameraRotation=view.transform.rotation;float fov=view.fieldOfView;club.UI.Document.rootVisualElement.style.visibility=Visibility.Hidden;view.transform.position=new Vector3(1.3f,1.5f,3.7f);view.transform.LookAt(new Vector3(0,.8f,5.5f));view.fieldOfView=42;
            float until=Time.time+2.2f;bool captured=false;
            while(Time.time<until)
            {yield return new WaitForEndOfFrame();if(probe.hitCradle&&!captured){Capture(name+"-impact");captured=true;}if(probe.firstContact>=0&&Time.time-probe.firstContact>.1f)row.overlap=Mathf.Max(row.overlap,Overlap(body,stand));}
            row.surface=probe.surface;row.landed=probe.hitCradle;Capture(name+"-rest");view.transform.SetPositionAndRotation(position,cameraRotation);view.fieldOfView=fov;club.UI.Document.rootVisualElement.style.visibility=Visibility.Visible;
            Destroy(go);Check(row.landed,name+" at 40m/s hits a real cradle surface: "+row.surface);Check(row.overlap<.02f,name+" leaves less than 2cm sustained penetration");
        }
        IEnumerator Run()
        {
            var stand=s.GetComponent<WorkshopLaunchStand>();Check(stand&&stand.Surfaces.Length>=5,"Foot, stem, collar and both jaws have solid mesh colliders");
            Core(true);yield return Fly("single");yield return Drop("upright-drop",Quaternion.identity,Vector3.zero);yield return Drop("nose-first-drop",Quaternion.Euler(180,0,0),Vector3.zero);yield return Drop("oblique-drop",Quaternion.Euler(40,0,15),new Vector3(.08f,0,0));
            s.Retry();yield return Transfer();Core(false);Check(club.Build.Add(D("J01"),"root"),"Serial connector installs");string joint=club.Build.Nodes.Last().instanceId;Check(club.Build.Add(D("B02"),joint+"/upper"),"Second bottle installs");yield return Fly("serial");
            s.Retry();yield return Transfer();Core(true,"B06","P02","F04","N02");yield return Fly("high-capacity",179.4f,.45f);Check(s.lastHeight>=130,"Existing high-capacity recipe still reaches the 130m milestone");
            s.Retry();yield return Transfer();Core(false);yield return Fly("weak-launch",12,.85f,false);
        }
    }
}
#endif
