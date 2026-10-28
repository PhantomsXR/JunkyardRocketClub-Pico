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
    public sealed class HeightLakeStyleValidation:MonoBehaviour
    {
        [Serializable] sealed class ViewResult{public string view;public int foamPixels,disabledPixels;}
        [Serializable] sealed class Report{public bool passed;public string failure;public List<string> checks=new List<string>(),errors=new List<string>();public List<ViewResult> views=new List<ViewResult>();}
        readonly Report report=new Report();WorkshopLookDevelopment look;WorkshopSession session;HeightWorkshop club;WorkshopLakeSurface lake;Renderer rock,water;Material original,material;ClubProgress progress;Camera view;string folder;float oldTime,oldFov,oldSize;bool oldOrtho;Vector3 oldPosition;Quaternion oldRotation;
        void Check(bool okay,string message){if(!okay){Capture("failure");throw new Exception(message);}report.checks.Add(message);}
        void Log(string text,string stack,LogType type){if(type==LogType.Error||type==LogType.Exception)report.errors.Add(text);}
        public void Begin(){Application.logMessageReceived+=Log;StartCoroutine(Driver());}
        IEnumerator Settle(){for(int i=0;i<6;i++)yield return null;yield return new WaitForEndOfFrame();}
        void Capture(string name){if(folder==null)return;var image=ScreenCapture.CaptureScreenshotAsTexture();File.WriteAllBytes(Path.Combine(folder,name+".png"),image.EncodeToPNG());Destroy(image);}
        Rect Region()
        {
            var b=rock.bounds;b.Expand(new Vector3(.9f,.05f,.9f));var minimum=new Vector2(float.MaxValue,float.MaxValue);var maximum=new Vector2(float.MinValue,float.MinValue);
            for(int i=0;i<8;i++){var p=view.WorldToScreenPoint(b.center+Vector3.Scale(b.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1)));minimum=Vector2.Min(minimum,p);maximum=Vector2.Max(maximum,p);}
            return Rect.MinMaxRect(Mathf.Clamp(minimum.x,0,Screen.width-1),Mathf.Clamp(minimum.y,0,Screen.height-1),Mathf.Clamp(maximum.x,0,Screen.width-1),Mathf.Clamp(maximum.y,0,Screen.height-1));
        }
        int CountFoam(out Color32[] pixels)
        {
            var image=ScreenCapture.CaptureScreenshotAsTexture();pixels=image.GetPixels32();Destroy(image);var area=Region();int count=0;
            for(int y=(int)area.yMin;y<(int)area.yMax;y++)for(int x=(int)area.xMin;x<(int)area.xMax;x++){var p=pixels[y*Screen.width+x];if(p.r>70&&p.b>70&&p.g<12)count++;}return count;
        }
        IEnumerator Driver()
        {
            yield return new WaitForSecondsRealtime(.8f);session=FindAnyObjectByType<WorkshopSession>();club=session.heightWorkshop;lake=FindAnyObjectByType<WorkshopLakeSurface>();view=session.rig.view;progress=session.progress;oldTime=Time.timeScale;oldPosition=view.transform.position;oldRotation=view.transform.rotation;oldFov=view.fieldOfView;oldOrtho=view.orthographic;oldSize=view.orthographicSize;
            folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/StylizedLakeV15/"+(club.UI.Touch?"Phone":"PC")));Directory.CreateDirectory(folder);session.progress=new ClubProgress(Path.Combine(Path.GetTempPath(),"jrc-water-style-"+Guid.NewGuid().ToString("N")+".json"),true);session.progress.data.tutorialSkipped=true;club.Tutorial.enabled=false;club.GetComponent<HeightWorkshopInput>().enabled=false;club.UI.Document.rootVisualElement.style.visibility=Visibility.Hidden;
            look=FindAnyObjectByType<WorkshopLookDevelopment>();if(look)look.SetFlightFocus(true);water=lake.GetComponent<Renderer>();original=water.sharedMaterial;material=new Material(original);water.sharedMaterial=material;
            var stack=new Stack<IEnumerator>();stack.Push(Run());while(stack.Count>0){bool more=false;object next=null;try{more=stack.Peek().MoveNext();if(more)next=stack.Peek().Current;}catch(Exception e){report.failure=e.ToString();break;}if(!more){stack.Pop();continue;}if(next is IEnumerator nested){stack.Push(nested);continue;}yield return next;}
            if(look)look.SetFlightFocus(false);water.sharedMaterial=original;Destroy(material);view.transform.SetPositionAndRotation(oldPosition,oldRotation);view.fieldOfView=oldFov;view.orthographic=oldOrtho;view.orthographicSize=oldSize;Time.timeScale=oldTime;session.progress=progress;Application.logMessageReceived-=Log;report.passed=report.failure==null&&report.errors.Count==0;File.WriteAllText(Path.Combine(folder,"validation.json"),JsonUtility.ToJson(report,true));Debug.Log("STYLIZED LAKE "+(report.passed?"PASS":"FAIL")+" "+report.checks.Count+" / "+report.failure);UnityEditor.EditorApplication.isPlaying=false;
        }
        IEnumerator Run()
        {
            Check(material.GetTexture("_SurfaceNoise")!=null,"Seamless mipmapped flow/foam texture is assigned");Check(material.shader.isSupported&&!UnityEditor.ShaderUtil.GetShaderMessages(material.shader).Any(m=>m.severity==UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error),"Water shader compiles on the active graphics API");
            rock=FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).Where(r=>r.name=="Rounded shore stone"&&r.bounds.min.y<WorkshopLakeSurface.Level&&r.bounds.max.y>WorkshopLakeSurface.Level&&lake.Contains(r.bounds.center)).OrderBy(r=>Vector2.Distance(new Vector2(r.bounds.center.x,r.bounds.center.z),new Vector2(3,20))).FirstOrDefault();Check(rock!=null,"Use an actual intersecting scene rock rather than a test overlay");
            Time.timeScale=0;float distance=Mathf.Max(1,rock.bounds.size.magnitude*1.2f);var target=new Vector3(rock.bounds.center.x,WorkshopLakeSurface.Level,rock.bounds.center.z);
            string[] names={"stone-oblique","stone-top","stone-low","stone-orthographic"};Vector3[] angles={new Vector3(.7f,.8f,-1),new Vector3(.2f,2,-.2f),new Vector3(1,.27f,-1),new Vector3(.1f,2,-.1f)};
            for(int i=0;i<names.Length;i++)
            {
                view.orthographic=i==3;view.orthographicSize=rock.bounds.size.magnitude*.75f;view.fieldOfView=45;view.transform.position=target+angles[i].normalized*distance;view.transform.LookAt(target);material.SetFloat("_DebugFoam",1);material.SetFloat("_FoamStrength",1);yield return Settle();int count=CountFoam(out var pixels);Check(count>35,names[i]+" renders a visible contact band around the real rock");Capture(names[i]+"-mask");
                if(i==0){Time.timeScale=1;yield return new WaitForSeconds(.55f);yield return Settle();CountFoam(out var moving);int changed=0;for(int p=0;p<pixels.Length;p++)if(pixels[p].g<12&&moving[p].g<12&&Math.Abs(pixels[p].r-moving[p].r)>35)changed++;Check(changed>35,"Foam pattern moves and breaks up over time");Time.timeScale=0;}
                material.SetFloat("_FoamStrength",0);yield return Settle();int disabled=CountFoam(out _);Check(disabled==0,names[i]+" contact pixels disappear when foam is disabled");report.views.Add(new ViewResult{view=names[i],foamPixels=count,disabledPixels=disabled});material.SetFloat("_FoamStrength",1);material.SetFloat("_DebugFoam",0);yield return Settle();Capture(names[i]);
            }
            view.orthographic=false;view.transform.position=new Vector3(24,18,3);view.transform.LookAt(new Vector3(0,0,23));view.fieldOfView=55;yield return Settle();Capture("lake-wide");material.SetFloat("_DebugFoam",1);yield return Settle();Capture("lake-wide-mask");var image=ScreenCapture.CaptureScreenshotAsTexture();var pixel=view.WorldToScreenPoint(new Vector3(0,WorkshopLakeSurface.Level,23));Color centre=image.GetPixel(Mathf.Clamp((int)pixel.x,0,image.width-1),Mathf.Clamp((int)pixel.y,0,image.height-1));Destroy(image);Check(centre.r<.1f&&centre.b<.1f,"Deep open water does not receive intersection foam");material.SetFloat("_DebugFoam",0);Check(lake.SurfaceVertices==(club.UI.Touch?2425:5365),"Editor-compatible surface retains the mobile vertex budget");
        }
    }
}
#endif
