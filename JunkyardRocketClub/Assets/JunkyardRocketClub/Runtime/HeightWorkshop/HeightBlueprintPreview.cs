using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace JunkyardRocketClub
{
    // Disposable presentation-only models. Never create WorkshopPart instances or physics bodies.
    public sealed class HeightBlueprintPreview:MonoBehaviour
    {
        WorkshopSession session;Camera camera;readonly Dictionary<string,Texture2D> cache=new Dictionary<string,Texture2D>();
        const int PreviewLayer=31;
        public void Setup(WorkshopSession owner){session=owner;}
        string Key(SavedDesign d)=>string.Join(";",d.pieces.Select(p=>p.id+p.position.ToString("F4")+p.rotation.ToString("F4")+p.freePose))+"|"+string.Join(";",(d.nodes??new List<BuildNode>()).Select(n=>n.instanceId+n.definitionId+n.parentId+n.socket+n.offset.ToString("F4")+n.radialAngle))+"|"+d.tape;
        public Texture2D Get(SavedDesign design)
        {
            if(design?.pieces==null||!design.saved)return null;string key=Key(design);if(cache.TryGetValue(key,out var old))return old;
            var model=new GameObject("Blueprint preview · isolated render");model.transform.position=new Vector3(900,900,900);Texture2D texture=null;
            try
            {
                RocketPartDefinition D(string id)=>session.shop.catalog.FirstOrDefault(d=>d.id==id);
                var bottle=design.pieces.Select(p=>D(p.id)).FirstOrDefault(d=>d&&d.kind==PartKind.Bottle);if(!bottle)return null;
                void Add(RocketPartDefinition d,Vector3 p,Quaternion q)
                {if(!d)return;var visual=WorkshopArt.PartVisual(d,model.transform);visual.transform.localPosition=p;visual.transform.localRotation=q;}
                int finCount=design.pieces.Count(p=>D(p.id)&&D(p.id).kind==PartKind.Fin),finIndex=0;
                foreach(var p in design.pieces)
                {
                    var d=D(p.id);if(!d)continue;Vector3 at=p.position;Quaternion q=p.freePose?p.rotation:Quaternion.identity;
                    if(d.kind==PartKind.Bottle)at=Vector3.zero;
                    else if(!p.freePose)
                    {
                        if(d.kind==PartKind.Nose)at=Vector3.up*bottle.height*.5f;
                        else if(d.kind==PartKind.Nozzle)at=Vector3.down*(bottle.height*.5f+.03f);
                        else if(d.kind==PartKind.Fin){float a=finIndex++*360f/Mathf.Max(1,finCount);at=new Vector3(Mathf.Cos(a*Mathf.Deg2Rad)*.067f,-bottle.height*.25f,Mathf.Sin(a*Mathf.Deg2Rad)*.067f);q=Quaternion.Euler(0,-a,0);}
                    }
                    Add(d,at,q);
                }
                var nodes=BuildNode.CopyAll(design.nodes);HeightBuildGraph.SpreadLegacyFinAngles(nodes,session.shop.catalog);var poses=new Dictionary<string,Vector3>();
                Vector3 Position(BuildNode n,int depth=0)
                {
                    if(depth>HeightBuildGraph.MaxDepth)return Vector3.zero;if(poses.TryGetValue(n.instanceId,out var existing))return existing;
                    var parent=nodes.FirstOrDefault(p=>p.instanceId==n.parentId);var d=D(n.definitionId);var pd=parent==null?bottle:D(parent.definitionId);if(!d||!pd)return Vector3.zero;
                    Vector3 at=parent==null?Vector3.zero:Position(parent,depth+1);
                    at+=HeightBuildGraph.SocketOffset(pd,d,n.socket,n.radialAngle);
                    poses[n.instanceId]=at+n.offset;return poses[n.instanceId];
                }
                foreach(var n in nodes)
                {
                    var d=D(n.definitionId);if(!d)continue;
                    if(d.kind==PartKind.Tape){var pd=nodes.FirstOrDefault(p=>p.instanceId==n.parentId);var visual=WorkshopPolishedArt.Reinforcement(pd==null?bottle:D(pd.definitionId),model.transform);visual.transform.localPosition=Position(n);}
                    else Add(d,Position(n),HeightBuildGraph.SocketRotation(n,d));
                }
                if(!string.IsNullOrEmpty(design.tape))WorkshopArt.Shape("Blueprint reinforcement",PrimitiveType.Cylinder,model.transform,new Vector3(0,-.08f,0),new Vector3(.152f,.018f,.152f),WorkshopArt.OrangeMat);
                foreach(var t in model.GetComponentsInChildren<Transform>(true))t.gameObject.layer=PreviewLayer;
                foreach(var collider in model.GetComponentsInChildren<Collider>(true))collider.enabled=false;
                foreach(var body in model.GetComponentsInChildren<Rigidbody>(true)){body.isKinematic=true;body.detectCollisions=false;}
                if(!camera){camera=new GameObject("Blueprint thumbnail camera").AddComponent<Camera>();camera.transform.SetParent(transform,false);camera.enabled=false;camera.stereoTargetEye=StereoTargetEyeMask.None;camera.gameObject.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>().allowXRRendering=false;camera.orthographic=true;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Color.clear;camera.cullingMask=1<<PreviewLayer;camera.nearClipPlane=.01f;camera.farClipPlane=40;}
                var bounds=WorkshopArt.VisibleModelBounds(model);camera.transform.position=bounds.center+new Vector3(.55f,.22f,-2)*3;camera.transform.LookAt(bounds.center);camera.orthographicSize=Mathf.Max(bounds.size.y,bounds.size.x/.95f)*.6f;camera.aspect=1.5f;
                var active=RenderTexture.active;var prior=camera.targetTexture;var target=RenderTexture.GetTemporary(384,256,24,RenderTextureFormat.ARGB32);
                try
                {camera.targetTexture=target;camera.Render();RenderTexture.active=target;texture=new Texture2D(384,256,TextureFormat.RGBA32,false);texture.name="Blueprint "+design.name;texture.ReadPixels(new Rect(0,0,384,256),0,0);texture.Apply();}
                finally{camera.targetTexture=prior;RenderTexture.active=active;RenderTexture.ReleaseTemporary(target);}
                if(cache.Count>=24){foreach(var t in cache.Values)if(t)Destroy(t);cache.Clear();}
                cache[key]=texture;return texture;
            }
            catch(Exception e){if(texture)Destroy(texture);Debug.LogWarning("Blueprint thumbnail unavailable: "+e.Message);return null;}
            finally{model.SetActive(false);Destroy(model);}
        }
        void OnDestroy(){foreach(var t in cache.Values)if(t)Destroy(t);cache.Clear();if(camera)Destroy(camera.gameObject);}
    }
}
