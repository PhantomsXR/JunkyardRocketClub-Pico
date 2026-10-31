using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
namespace JunkyardRocketClub.Multiplayer
{
    // World-space replay in metres. Actors contain no gameplay rigidbodies or client simulation.
    public sealed class HeightMatchPresentation:IDisposable
    {
        sealed class Actor
        {
            public string id;public HeightMatchReplay clip;public Transform[] parts;public Renderer[] renderers;
            public WorkshopBottleLiquid[] liquids;public Vector3 offset;public int frame,rootIndex;public HeightMatchFlightEffects effects;
        }
        readonly List<Actor> actors=new List<Actor>();readonly Dictionary<Renderer,bool> originals=new Dictionary<Renderer,bool>();
        readonly GameObject root;readonly Camera camera,source;readonly bool sourceEnabled,previousFocus;
        readonly AudioListener sourceListener;readonly bool listenerEnabled;
        readonly WorkshopLookDevelopment look;readonly WorkshopLakeContactFoam foam;readonly List<MeshFilter> foamMeshes=new List<MeshFilter>();
        readonly Vector3 savedPosition;readonly Quaternion savedRotation;readonly float startedAt;
        string following;readonly string me;Vector3 focus,focusVelocity;float distance=3;bool framed,disposed;
        public Camera View=>camera;
        public HeightMatchPresentation(WorkshopSession s,IReadOnlyDictionary<string,HeightMatchReplay> replays,string ownId)
        {
            me=ownId;root=new GameObject("Friend flight · presentation only");source=s.rig.view;sourceEnabled=source.enabled;
            savedPosition=source.transform.position;savedRotation=source.transform.rotation;startedAt=Time.unscaledTime;
            look=s.GetComponent<WorkshopLookDevelopment>();if(look){previousFocus=look.FlightFocus;look.SetFlightFocus(true);}
            foam=UnityEngine.Object.FindAnyObjectByType<WorkshopLakeContactFoam>();
            camera=new GameObject("Friend spectator camera").AddComponent<Camera>();camera.CopyFrom(source);camera.enabled=true;camera.depth=source.depth+1;
            camera.transform.SetPositionAndRotation(savedPosition,savedRotation);
            sourceListener=source.GetComponent<AudioListener>();if(sourceListener){listenerEnabled=sourceListener.enabled;sourceListener.enabled=false;camera.gameObject.AddComponent<AudioListener>().enabled=listenerEnabled;}
            var data=camera.gameObject.AddComponent<UniversalAdditionalCameraData>();data.requiresDepthTexture=true;data.requiresColorTexture=true;data.renderShadows=true;
            var sd=source.GetComponent<UniversalAdditionalCameraData>();if(sd)
            {
                data.renderPostProcessing=sd.renderPostProcessing;data.volumeLayerMask=sd.volumeLayerMask;data.volumeTrigger=sd.volumeTrigger;
                var pipeline=GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
                if(pipeline)for(int i=0;i<pipeline.rendererDataList.Length;i++)if(pipeline.rendererDataList[i]&&pipeline.GetRenderer(i)==sd.scriptableRenderer){data.SetRenderer(i);break;}
            }
            source.enabled=false;
            foreach(var p in s.parts.Where(p=>p.attached))foreach(var r in p.GetComponentsInChildren<Renderer>())Hide(r);
            foreach(var r in source.GetComponentsInChildren<Renderer>())Hide(r);
            // The local rocket uses the authored pad. Other rockets get adjacent visual cradles;
            // lane translation is constant and never compresses height or fall distance.
            int number=0;
            foreach(var item in replays.OrderBy(p=>p.Key==me?0:1).ThenBy(p=>p.Key,StringComparer.Ordinal))
            {
                float lane=number==0?0:(number%2==1?-1:1)*((number+1)/2)*1.6f;number++;
                var a=new Actor{id=item.Key,clip=item.Value,parts=new Transform[item.Value.tracks.Length],liquids=new WorkshopBottleLiquid[item.Value.tracks.Length],offset=Vector3.right*lane};
                a.rootIndex=Array.FindIndex(a.clip.tracks,p=>p.id=="root");if(a.rootIndex<0)throw new InvalidOperationException("Replay has no main bottle");
                for(int i=0;i<a.parts.Length;i++)
                {
                    var d=s.shop.catalog.First(x=>x.id==a.clip.tracks[i].definitionId);var anchor=new GameObject("Recorded "+a.id+" "+a.clip.tracks[i].id);anchor.transform.SetParent(root.transform,false);a.parts[i]=anchor.transform;
                    WorkshopArt.PartVisual(d,anchor.transform);
                    if(a.clip.tracks[i].id=="root"&&!string.IsNullOrEmpty(a.clip.rootTape))WorkshopPolishedArt.Reinforcement(d,anchor.transform);
                    if(d.kind==PartKind.Bottle)
                    {
                        var interior=new GameObject("Recorded sealed liquid");interior.transform.SetParent(anchor.transform,false);
                        a.liquids[i]=interior.AddComponent<WorkshopBottleLiquid>();a.liquids[i].SetupPlayback(d.height,WorkshopPolishedArt.BottleRadius(d)*.965f);
                    }
                    foreach(var collider in anchor.GetComponentsInChildren<Collider>())collider.enabled=false;
                    foreach(var b in anchor.GetComponentsInChildren<Rigidbody>()){b.isKinematic=true;b.detectCollisions=false;}
                }
                a.renderers=a.parts.SelectMany(p=>p.GetComponentsInChildren<Renderer>()).ToArray();
                foamMeshes.AddRange(a.parts.SelectMany(p=>p.GetComponentsInChildren<MeshFilter>()));
                a.effects=new HeightMatchFlightEffects(root.transform,s,a.clip,a.parts);
                if(lane!=0)CopyPad(s,a.offset);actors.Add(a);
            }
        }
        void Hide(Renderer r){if(!originals.ContainsKey(r)){originals.Add(r,r.forceRenderingOff);r.forceRenderingOff=true;}}
        void CopyPad(WorkshopSession s,Vector3 offset)
        {
            var stand=s.GetComponent<WorkshopLaunchStand>();if(!stand)return;
            var cradle=stand.Surfaces.FirstOrDefault()?.transform;
            while(cradle&&!cradle.name.StartsWith("LaunchCradle",StringComparison.Ordinal))cradle=cradle.parent;
            if(!cradle)return;
            foreach(var filter in cradle.GetComponentsInChildren<MeshFilter>())
            {
                var r=filter.GetComponent<MeshRenderer>();if(!r||!filter.sharedMesh)continue;
                var go=new GameObject("Friend lane · "+filter.name);go.transform.SetParent(root.transform,false);
                go.transform.SetPositionAndRotation(filter.transform.position+offset,filter.transform.rotation);go.transform.localScale=filter.transform.lossyScale;
                go.AddComponent<MeshFilter>().sharedMesh=filter.sharedMesh;var copy=go.AddComponent<MeshRenderer>();copy.sharedMaterials=r.sharedMaterials;copy.shadowCastingMode=r.shadowCastingMode;
            }
        }
        // Read-only display anchor. Presentation transforms never feed authority physics.
        public bool TryAnchor(string id,out Vector3 world)
        {
            world=default;var actor=actors.FirstOrDefault(a=>a.id==id);
            if(actor==null||actor.rootIndex<0||!actor.parts[actor.rootIndex].gameObject.activeInHierarchy)return false;
            world=actor.parts[actor.rootIndex].position;return true;
        }
        public void Follow(string id){following=id=="me"?me:id;}
        public void Render(float time,bool launched=true)
        {
            Bounds bounds=default;bool first=true;
            foreach(var a in actors)
            {
                var frames=a.clip.frames;float t=Mathf.Clamp(time,0,a.clip.duration);
                if(a.frame>=frames.Count||frames[a.frame].time>t)a.frame=0;while(a.frame+1<frames.Count&&frames[a.frame+1].time<=t)a.frame++;
                var f=frames[a.frame];var next=frames[Math.Min(a.frame+1,frames.Count-1)];float u=Mathf.InverseLerp(f.time,next.time,t);
                for(int i=0;i<a.parts.Length;i++)
                {
                    var p=f.poses[i];var n=next.poses[i];a.parts[i].gameObject.SetActive(p.visible);
                    a.parts[i].SetPositionAndRotation(a.clip.origin+a.offset+Vector3.Lerp(p.position,n.position,u),Quaternion.Slerp(p.rotation,n.rotation,u));
                    if(a.liquids[i])a.liquids[i].SetPlaybackFraction(Mathf.Lerp(p.liquid,n.liquid,u));
                }
                a.effects.Render(t,f,next,u,launched);
                if(following==null||a.id==following)
                {
                    // Detached fins must not drag the camera away from the bottle.
                    var centre=a.parts[a.rootIndex].position;
                    foreach(var r in a.renderers)if(r&&r.enabled&&r.gameObject.activeInHierarchy&&(r.bounds.center-centre).sqrMagnitude<9)
                    {if(first){bounds=r.bounds;first=false;}else bounds.Encapsulate(r.bounds);}
                }
            }
            if(first)return;
            float dt=Mathf.Clamp(Time.unscaledDeltaTime,.001f,.05f);
            if(!framed){focus=bounds.center;framed=true;}else focus=Vector3.SmoothDamp(focus,bounds.center,ref focusVelocity,.10f,Mathf.Infinity,dt);
            focus=bounds.center+Vector3.ClampMagnitude(focus-bounds.center,.25f);
            var offset=new Vector3(1.4f,.7f,-3.2f).normalized;var rotation=Quaternion.LookRotation(-offset,Vector3.up);
            float fit=1.5f;var extents=bounds.extents;var inverse=Quaternion.Inverse(rotation);float tan=Mathf.Tan(22*Mathf.Deg2Rad);
            for(int i=0;i<8;i++)
            {
                var corner=inverse*(Vector3.Scale(extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1))+bounds.center-focus);
                fit=Mathf.Max(fit,Mathf.Max(Mathf.Abs(corner.y)/(tan*.65f),Mathf.Abs(corner.x)/(tan*camera.aspect*.68f))-corner.z+.1f);
            }
            distance=fit>distance?fit:Mathf.Lerp(distance,fit,1-Mathf.Exp(-dt*7));
            var position=focus+offset*distance;position.y=Mathf.Max(.5f,position.y);
            float approach=Mathf.SmoothStep(0,1,Mathf.Clamp01((Time.unscaledTime-startedAt)/.65f));
            camera.transform.position=Vector3.Lerp(savedPosition,position,approach);
            camera.transform.rotation=Quaternion.Slerp(savedRotation,Quaternion.LookRotation(focus-position,Vector3.up),approach);camera.fieldOfView=44;
            if(foam)foam.UsePresentation(foamMeshes);
        }
        public void Dispose()
        {
            if(disposed)return;disposed=true;
            foreach(var p in originals)if(p.Key)p.Key.forceRenderingOff=p.Value;
            if(look)look.SetFlightFocus(previousFocus);if(foam)foam.UsePresentation(null);
            foreach(var a in actors)a.effects.Dispose();
            if(camera){camera.enabled=false;var listener=camera.GetComponent<AudioListener>();if(listener)listener.enabled=false;UnityEngine.Object.Destroy(camera.gameObject);}
            if(source)source.enabled=sourceEnabled;if(sourceListener)sourceListener.enabled=listenerEnabled;if(root){root.SetActive(false);UnityEngine.Object.Destroy(root);}
        }
    }
}
