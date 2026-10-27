#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;
namespace JunkyardRocketClub.Editor
{
    // Read-only scene evidence: no player save, scene assets or gameplay state are modified.
    public static class WorkshopWorldReview
    {
        [Serializable] sealed class Review
        {public bool passed,mobile;public int width,height,terrainTriangles;public string folder;public List<string> checks=new List<string>();public List<string> anchors=new List<string>();}
        [MenuItem("Junkyard Rocket Club/Polish/Capture world and interface review (Play mode)")]
        public static void Capture()
        {
            var session=UnityEngine.Object.FindAnyObjectByType<WorkshopSession>();
            if(!Application.isPlaying||!session)throw new InvalidOperationException("Open Height Workshop in Play mode first.");
            var world=UnityEngine.Object.FindAnyObjectByType<WorkshopWorldEnvironment>();
            var report=new Review{mobile=session.rig.touch,width=Screen.width,height=Screen.height,terrainTriangles=world?world.TerrainTriangles:0};
            report.folder=Path.GetFullPath("../Design/WorldAndUIV4/world-"+(report.mobile?"mobile":"pc"));Directory.CreateDirectory(report.folder);
            void Check(bool value,string text){if(!value)throw new InvalidOperationException(text);report.checks.Add(text);}
            Check(world&&world.AtmosphereReady,"Both linear HDR sky lookups are loaded");
            Check(RenderSettings.skybox&&RenderSettings.skybox.shader.name=="JunkyardRocketClub/Club Sky","The active sky material uses the same atmospheric lookup as the terrain");
            Check(session.rig.view.farClipPlane==12000&&WorkshopWorldEnvironment.HalfExtent>session.rig.view.farClipPlane,"Terrain edge lies beyond the camera's far plane");
            foreach(string name in new[]{"Club Sky","Lakeside Terrain","Soft Cartoon","Workshop Timber","Lakeside Water","Polished PET","Contained Liquid PBR"})
            {
                var shader=Shader.Find("JunkyardRocketClub/"+name);
                Check(shader&&shader.isSupported&&!ShaderUtil.GetShaderMessages(shader).Any(m=>m.severity==UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error),"Shader supported without compiler errors: "+name);
            }
            var filters=world.GetComponentsInChildren<MeshFilter>().Where(f=>f.name.StartsWith("Lake valley · ")).ToArray();Check(filters.Length==2,"Dense centre and coarser distant rings are present");
            foreach(var filter in filters)
            {
                var mesh=filter.sharedMesh;Check(mesh.vertices.All(p=>float.IsFinite(p.x)&&float.IsFinite(p.y)&&float.IsFinite(p.z))&&mesh.normals.All(n=>Mathf.Abs(n.magnitude-1)<.001f),"Finite geometry and unit normals: "+filter.name);
                var collision=filter.GetComponent<MeshCollider>().sharedMesh;var vertices=collision.vertices;var indices=collision.triangles;float largest=0;
                for(int i=0;i<indices.Length;i+=3)for(int e=0;e<3;e++)largest=Mathf.Max(largest,Vector3.Distance(vertices[indices[i+e]],vertices[indices[i+(e+1)%3]]));
                Check(largest<500,"All physical triangle edges stay below 500m: "+filter.name);
            }
            var central=filters.First(f=>f.name.Contains("centre")).sharedMesh;var rings=filters.First(f=>f.name.Contains("distant")).sharedMesh;
            var boundary=central.vertices.Where(p=>Mathf.Abs(Mathf.Abs(p.x)-96)<.001f||Mathf.Abs(Mathf.Abs(p.z)-96)<.001f).ToArray();
            Check(boundary.All(p=>rings.vertices.Any(q=>(p-q).sqrMagnitude<1e-7f)),"Every central boundary vertex is shared by the first distant ring");
            foreach(var p in new[]{Vector2.zero,new Vector2(80,0),new Vector2(250,0),new Vector2(-250,0),new Vector2(0,600),new Vector2(1200,0)})
            {
                var ray=new Ray(new Vector3(p.x,4000,p.y),Vector3.down);bool hit=false;
                foreach(var filter in filters)if(filter.GetComponent<MeshCollider>().Raycast(ray,out var contact,8000))hit|=Mathf.Abs(contact.point.y-WorkshopWorldEnvironment.GroundHeight(p.x,p.y))<6;
                Check(hit,"Ground collision exists at valley point "+p);
            }
            var old=world.GetComponentsInChildren<Transform>(true).First(t=>t.name=="Garden lawn");Check(!old.GetComponent<Renderer>().enabled&&!old.GetComponent<Collider>().enabled,"Old finite lawn rendering and collision are disabled");
            var trees=world.GetComponentsInChildren<Transform>(true).Where(t=>t.name.StartsWith("LayeredPine")||t.name.StartsWith("Kenney nature/tree_")).ToArray();
            Check(trees.Length>0&&trees.All(t=>t.gameObject.activeInHierarchy),"Original authored trees remain active");
            Check(trees.All(t=>{var p=t.position;return p.x*p.x/(26*26)+(p.z-23)*(p.z-23)/(12.5f*12.5f)>=1;}),"Original tree roots remain outside the lake footprint");
            var ui=session.heightWorkshop.UI;foreach(string name in new[]{"selection-panel","workshop-tools","primary","goal-note","object-name","part-context","power-panel","result-panel"})
            {var e=ui.Document.rootVisualElement.Q(name);report.anchors.Add(name+" "+e.worldBound+" visible="+HeightWorkshopUI.Visible(e));}
            var gameObject=new GameObject("Temporary world review camera");var camera=gameObject.AddComponent<Camera>();var prior=RenderTexture.active;var target=RenderTexture.GetTemporary(1280,720,24,RenderTextureFormat.ARGBHalf);
            var lookDevelopment=world.GetComponent<WorkshopLookDevelopment>();bool wasFlightFocus=lookDevelopment.FlightFocus;lookDevelopment.SetFlightFocus(true);
            try
            {
                camera.CopyFrom(session.rig.view);camera.enabled=false;camera.targetTexture=target;camera.aspect=1280f/720;camera.fieldOfView=48;camera.GetUniversalAdditionalCameraData().renderPostProcessing=true;
                void Frame(string name,Vector3 position,Vector3 look)
                {camera.transform.SetPositionAndRotation(position,Quaternion.LookRotation(look-position));camera.Render();RenderTexture.active=target;var image=new Texture2D(1280,720,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1280,720),0,0);image.Apply();File.WriteAllBytes(report.folder+"/"+name+".png",image.EncodeToPNG());UnityEngine.Object.DestroyImmediate(image);}
                foreach(float height in new[]{25f,130f,500f,1000f})foreach(float yaw in new[]{0f,120f,240f})
                {var point=new Vector3(0,height,5.5f);var offset=Quaternion.Euler(0,yaw,0)*new Vector3(1.7f,-.35f,-4);Frame("follow-"+height+"-yaw-"+yaw,point+offset,point+Vector3.up*.06f);}
                Frame("overhead",new Vector3(120,300,-180),new Vector3(0,0,15));Frame("sky-zenith",new Vector3(0,130,0),new Vector3(.01f,131,.01f));
                report.checks.Add("Rendered 12 altitude / azimuth views, overhead and sky zenith");
            }
            finally{lookDevelopment.SetFlightFocus(wasFlightFocus);camera.targetTexture=null;RenderTexture.active=prior;RenderTexture.ReleaseTemporary(target);UnityEngine.Object.DestroyImmediate(gameObject);}
            report.passed=true;File.WriteAllText(report.folder+"/review.json",JsonUtility.ToJson(report,true));Debug.Log("WORLD REVIEW PASS: "+report.folder);
        }
    }
}
#endif
