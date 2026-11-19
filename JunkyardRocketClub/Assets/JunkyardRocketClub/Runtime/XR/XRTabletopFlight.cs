using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using JunkyardRocketClub.Multiplayer;

namespace JunkyardRocketClub
{
    // This is a display coordinate system. No gameplay Transform or Rigidbody is scaled.
    public static class XRTabletopSpace
    {
        public const float Height=.60f,HalfWidth=.26f,HalfDepth=.22f,DefaultRange=50;
        public static Vector3 Map(Vector3 metres,Vector3 lane,float range)=>lane+metres*(Height/Mathf.Max(1,range));
        public static Bounds Volume=>new Bounds(new Vector3(0,Height*.5f,0),new Vector3(HalfWidth*2,Height,HalfDepth*2));
        public static Vector3 Clamp(Vector3 p)=>Vector3.Min(Volume.max,Vector3.Max(Volume.min,p));
        // Slab clipping preserves real direction at exits and never flattens an out-of-range path.
        public static bool Clip(Vector3 a,Vector3 b,out Vector3 start,out Vector3 end)
        {
            float enter=0,exit=1;var d=b-a;var bounds=Volume;
            for(int axis=0;axis<3;axis++)
            {
                if(Mathf.Abs(d[axis])<1e-7f){if(a[axis]<bounds.min[axis]||a[axis]>bounds.max[axis]){start=end=default;return false;}continue;}
                float t0=(bounds.min[axis]-a[axis])/d[axis],t1=(bounds.max[axis]-a[axis])/d[axis];
                if(t0>t1){float tmp=t0;t0=t1;t1=tmp;}enter=Mathf.Max(enter,t0);exit=Mathf.Min(exit,t1);
                if(enter>exit){start=end=default;return false;}
            }
            start=a+d*enter;end=a+d*exit;return true;
        }
    }

    public sealed class XRTabletopFlight:IDisposable
    {
        public readonly string Id,Name;
        public readonly HeightMatchReplay Clip;
        readonly WorkshopSession session;readonly Transform root,board;readonly Transform[] parts;readonly WorkshopBottleLiquid[] liquids;
        readonly Bounds[] geometry;
        readonly Vector3[] initialOffsets,detachPositions,detachWorld;readonly bool[] detached;
        readonly HashSet<FlightEvent> cues=new HashSet<FlightEvent>();readonly int rootIndex;readonly float modelScale,trajectoryScale,launchRootOffset,recordToBeat;
        readonly HashSet<int> burstParts=new HashSet<int>();readonly float[] burstHideAt;
        Vector3 currentSource;float lastTime=-1;bool contactShown,launchSplashShown;
        XRRecordedFlightAudio audio;public XRRecordedFlightAudio RecordedAudio=>audio;
        readonly ParticleSystem jet,gasJet,launchSplash;readonly LineRenderer waterStream;readonly int nozzleIndex;
        readonly XRFlightAirflow airflow;readonly XRApogeeLabel apogee;
        readonly XRLaunchArrival arrival;
        public bool ArrivalPending=>arrival?.Pending==true;
        public bool Arriving=>arrival?.Active==true;
        public float ArrivalDissolve=>arrival?.Dissolve??0;
        public XRFlightAirflow Airflow=>airflow;public XRApogeeLabel ApogeeLabel=>apogee;
        public float JetRate {get;private set;}
        public Transform PresentationRoot=>root;
        public float ModelDisplayScale=>modelScale;
        public float DistanceDisplayScale=>trajectoryScale;
        public int VisiblePartCount=>parts.Count(p=>p.gameObject.activeSelf);
        public Vector3 MarkerPosition=>parts[rootIndex].position;
        public float CurrentHeight {get;private set;}
        public float ShownPeak {get;private set;}
        public bool Overflow=>false;
        public Vector3 RootPosition
        {
            get{var p=parts[rootIndex].position;float y=float.PositiveInfinity;for(int i=0;i<parts.Length;i++)if(!detached[i])y=Mathf.Min(y,Bottom(i));p.y=y;return p;}
        }
        float Bottom(int i){var m=parts[i].localToWorldMatrix;var e=geometry[i].extents;return parts[i].TransformPoint(geometry[i].center).y-Mathf.Abs(m.m10)*e.x-Mathf.Abs(m.m11)*e.y-Mathf.Abs(m.m12)*e.z;}
        public XRTabletopFlight(WorkshopSession session,Transform board,string id,string name,HeightMatchReplay clip,int slot,Color color,bool prepareArrival=false)
        {
            this.session=session;this.board=board;Id=id;Name=name;Clip=clip;recordToBeat=id=="solo"?session.progress.BestForWeather(session.ActiveWeather):float.PositiveInfinity;
            modelScale=session.Tabletop.Layout.FlightModelScale;trajectoryScale=session.Tabletop.Layout.FlightDistanceScale;
            root=new GameObject("Tabletop recorded flight · "+name).transform;root.SetParent(board,false);
            parts=new Transform[clip.tracks.Length];liquids=new WorkshopBottleLiquid[parts.Length];geometry=new Bounds[parts.Length];initialOffsets=new Vector3[parts.Length];detachPositions=new Vector3[parts.Length];detachWorld=new Vector3[parts.Length];detached=new bool[parts.Length];burstHideAt=new float[parts.Length];for(int i=0;i<parts.Length;i++)burstHideAt[i]=float.PositiveInfinity;
            rootIndex=Array.FindIndex(clip.tracks,t=>t.id=="root");if(rootIndex<0)throw new ArgumentException("Replay needs a root bottle");
            var first=clip.frames[0];var origin=first.poses[rootIndex];
            for(int i=0;i<parts.Length;i++)
            {
                var d=session.shop.catalog.First(p=>p.id==clip.tracks[i].definitionId);var go=new GameObject("Recorded part "+clip.tracks[i].id);go.layer=2;parts[i]=go.transform;parts[i].SetParent(root,false);
                var track=clip.tracks[i];var actual=track.id=="root"?session.bottle:session.heightWorkshop.Build.PartFor(track.partId??"")??session.parts.FirstOrDefault(p=>p.attached&&p.definition==d);
                var visual=!string.IsNullOrEmpty(track.parentDefinitionId)?XRPartGeometry.CreateRecorded(d,track,session.shop.catalog,parts[i]):actual&&actual.definition==d&&id=="solo"?XRPartGeometry.CreateMounted(actual,session,parts[i]):XRPartGeometry.Create(d,parts[i]);
                bool reinforced=!string.IsNullOrEmpty(clip.rootTape)||clip.rootTape==null&&id=="solo"&&session.reinforced;
                if(track.id=="root"&&reinforced)WorkshopPolishedArt.AppliedReinforcement(d,visual.transform);
                geometry[i]=XRPartGeometry.BoundsIn(visual,parts[i]);
                if(d.kind==PartKind.Bottle){var water=new GameObject("Recorded water");water.transform.SetParent(parts[i],false);liquids[i]=water.AddComponent<WorkshopBottleLiquid>();liquids[i].SetupPlayback(d.height,WorkshopPolishedArt.BottleRadius(d)*.965f);}
                foreach(var c in go.GetComponentsInChildren<Collider>())UnityEngine.Object.Destroy(c);
                initialOffsets[i]=Quaternion.Inverse(origin.rotation)*(first.poses[i].position-origin.position);
            }
            if(prepareArrival)arrival=new XRLaunchArrival(session.Tabletop,root,id);
            // Establish the launch datum once. Recomputing this from a turning rocket
            // every frame shifts its centre of mass and changes the apparent trajectory.
            float initialBottom=float.PositiveInfinity;
            for(int i=0;i<parts.Length;i++)
            {
                var pose=first.poses[i];var matrix=Matrix4x4.Rotate(pose.rotation);var e=geometry[i].extents;
                float bottom=(pose.position-origin.position+pose.rotation*geometry[i].center).y-Mathf.Abs(matrix.m10)*e.x-Mathf.Abs(matrix.m11)*e.y-Mathf.Abs(matrix.m12)*e.z;
                initialBottom=Mathf.Min(initialBottom,bottom);
            }
            launchRootOffset=-initialBottom*modelScale;
            nozzleIndex=Array.FindIndex(clip.tracks,track=>session.shop.catalog.First(d=>d.id==track.definitionId).kind==PartKind.Nozzle);
            jet=session.Tabletop.Effects.CreateNozzleParticles(root,true);
            gasJet=session.Tabletop.Effects.CreateNozzleParticles(root,false);
            launchSplash=session.Tabletop.Effects.CreateLaunchSplash(root);
            waterStream=session.Tabletop.Effects.CreateWaterStream(root);
            airflow=new XRFlightAirflow(root,geometry[rootIndex],modelScale);
            var label=new GameObject("Apogee height · "+id);label.transform.SetParent(root,false);apogee=label.AddComponent<XRApogeeLabel>();apogee.Setup(session.Tabletop,session.rig.view,color);
            if(Id!="solo")audio=new XRRecordedFlightAudio(root,session.feedback);
        }
        public IReadOnlyList<Transform> ObservationParts=>parts;
        public float ObservationLiquid(int index)=>liquids[index]?liquids[index].VisibleFraction:0;
        public float FitRange()=>Mathf.Max(50,Mathf.Ceil(Clip.peak/50)*50);
        public void PresentBurst(int index,bool wholeRocket)
        {
            if(!burstParts.Add(index))return;session.Tabletop.Effects.Emit("BURST",parts[index].position,source:Id);
            for(int i=0;i<parts.Length;i++)if(wholeRocket||i==index)burstHideAt[i]=Time.unscaledTime+.08f;
        }
        public Vector3 SimulationPoint(Vector3 absolute)=>parts[rootIndex].position+board.TransformVector((absolute-Clip.origin-currentSource)*trajectoryScale);
        float Surface(Vector3 world)
        {
            var table=session.Tabletop;if(table.FreeRoom&&table.FreeRoom.Active)return board.position.y;var landscape=table.Diorama.Root;var local=landscape.InverseTransformPoint(world);float radius=new Vector2(local.x/.59f,local.z/.475f).magnitude;
            float y=radius<.985f?.029f:Mathf.Lerp(.028f,0,Mathf.InverseLerp(.985f,1.3f,radius));
            var arena=table.Layout.GetComponent<XRSharedArenaLayout>();
            if(arena)for(int i=0;i<arena.launchPads.Length;i++)if(arena.SlotActive(i)&&Vector3.ProjectOnPlane(world-arena.launchPads[i].position,table.Layout.playSpaceAnchor.up).magnitude<arena.LaunchHaloRadius*1.05f)return arena.launchPads[i].position.y;
            return landscape.TransformPoint(new Vector3(local.x,y,local.z)).y;
        }
        public void Render(float time,float range,bool review,bool selected,Camera view,bool playing)
        {
            if(Clip.frames.Count==0)return;float t=Mathf.Clamp(time,0,Clip.duration);int lo=0,hi=Clip.frames.Count-1;
            while(lo<hi){int mid=(lo+hi+1)/2;if(Clip.frames[mid].time<=t)lo=mid;else hi=mid-1;}
            var f=Clip.frames[lo];var n=Clip.frames[Mathf.Min(lo+1,Clip.frames.Count-1)];float u=Mathf.InverseLerp(f.time,n.time,t);
            var source=Vector3.Lerp(f.poses[rootIndex].position,n.poses[rootIndex].position,u);var rotation=Quaternion.Slerp(f.poses[rootIndex].rotation,n.poses[rootIndex].rotation,u);currentSource=source;
            if(t<lastTime-.1f){Array.Clear(detached,0,detached.Length);cues.Clear();burstParts.Clear();contactShown=false;audio?.Rewind();for(int i=0;i<parts.Length;i++)burstHideAt[i]=float.PositiveInfinity;}
            if(t<=.001f&&lastTime>.001f)launchSplashShown=false;
            bool seek=lastTime>=0&&(t<lastTime-.1f||t-lastTime>.6f||review&&!playing&&Mathf.Abs(t-lastTime)>.0001f);if(seek){airflow.Clear();apogee.Hide();}
            var groundOrigin=board.position+board.TransformVector(source*trajectoryScale+Vector3.up*launchRootOffset);
            var burst=Clip.events.FirstOrDefault(e=>e.kind=="BOTTLE_BURST");bool burstHidden=burst!=null&&t>=burst.time+.16f;
            for(int i=0;i<parts.Length;i++)
            {
                var p=f.poses[i];var position=Vector3.Lerp(p.position,n.poses[i].position,u);var relative=position-source;
                bool apart=p.detached||(relative-rotation*initialOffsets[i]).magnitude>.035f;
                if(apart&&!detached[i]){detached[i]=true;detachPositions[i]=position;detachWorld[i]=lastTime>=0?parts[i].position:groundOrigin+board.TransformVector(rotation*initialOffsets[i]*modelScale);}
                parts[i].gameObject.SetActive(p.visible&&!burstHidden&&Time.unscaledTime<burstHideAt[i]);
                parts[i].SetPositionAndRotation(apart?detachWorld[i]+board.TransformVector((position-detachPositions[i])*trajectoryScale):groundOrigin+board.TransformVector(relative*modelScale),board.rotation*Quaternion.Slerp(p.rotation,n.poses[i].rotation,u));parts[i].localScale=Vector3.one*modelScale;
                if(liquids[i])liquids[i].SetPlaybackFraction(Mathf.Lerp(p.liquid,n.poses[i].liquid,u));
                parts[i].GetComponentInChildren<HeightRecoveryVisual>(true)?.RenderRecorded(Clip.events,Clip.tracks[i].partId,t);
                HeightMaterialDamageVisual.Recorded(parts[i],session.shop.catalog.First(d=>d.id==Clip.tracks[i].definitionId),Clip.events,Clip.tracks[i].partId,t);
            }
            // Preserve the recorded root position and orientation in the air. The model is
            // enlarged for tabletop readability, so reconcile its surface only on contact.
            float minimum=float.PositiveInfinity;for(int i=0;i<parts.Length;i++)if(!detached[i])minimum=Mathf.Min(minimum,Bottom(i));
            if(float.IsPositiveInfinity(minimum))minimum=groundOrigin.y;
            var contact=Clip.events.FirstOrDefault(e=>e.kind=="WATER_CONTACT"||e.kind=="GROUND_CONTACT"||e.kind=="LANDED");
            float contactTime=contact!=null?contact.time:review?Clip.duration:float.PositiveInfinity;
            float land=float.IsFinite(contactTime)?Mathf.SmoothStep(0,1,Mathf.InverseLerp(contactTime-.25f,contactTime,t)):0;
            float targetFloor=Surface(parts[rootIndex].position);
            float delta=(targetFloor-minimum)*land;
            if(session.Tabletop.FreeRoom&&session.Tabletop.FreeRoom.Active)delta=Mathf.Max(delta,targetFloor-minimum);
            for(int i=0;i<parts.Length;i++)
            {
                if(!detached[i])parts[i].position+=board.up*delta;
                else{float bottom=Bottom(i);float floor=Surface(parts[i].position);if(bottom<floor)parts[i].position+=board.up*(floor-bottom);}
            }
            CurrentHeight=Mathf.Max(0,Mathf.Lerp(f.height,n.height,u));ShownPeak=Clip.peak;
            bool running=!session.IsPaused&&(review?playing:session.phase==SessionPhase.Flying||session.heightWorkshop.Friends.Watching);
            bool counting=session.phase==SessionPhase.Countdown||session.heightWorkshop.Friends.Network?.State?.phase==HeightMatchPhase.Countdown;running&=!counting;
            // Live solo recordings are rendered at their newest sample: use the
            // previous physical sample there rather than a zero-length forward interval.
            var velocityFrom=n.time>f.time?f:Clip.frames[Mathf.Max(0,lo-1)];var velocityTo=n.time>f.time?n:f;
            float interval=velocityTo.time-velocityFrom.time;
            var velocity=interval>.0001f?(velocityTo.poses[rootIndex].position-velocityFrom.poses[rootIndex].position)/interval:Vector3.zero;
            bool reachedPeak=false;foreach(var e in Clip.events)if(e.kind=="APOGEE"&&e.time<=t+.001f){reachedPeak=true;break;}
            airflow.Tick(parts[rootIndex].TransformPoint(geometry[rootIndex].center),board.TransformDirection(velocity),view,t,running&&!seek&&!burstHidden&&!reachedPeak&&parts[rootIndex].gameObject.activeSelf,session.progress.data.uiReduceMotion);
            float water=Mathf.Lerp(f.waterThrust,n.waterThrust,u),gas=Mathf.Lerp(f.gasThrust,n.gasThrust,u);
            bool ruptured=burst!=null&&t>=burst.time;
            RenderNozzle(water,gas,running&&!ruptured&&t<contactTime,seek||session.IsPaused||review&&!playing||ruptured,
                t>0&&t>lastTime&&t<=.18f);
            bool audible=Id!="solo"||review;
            if(audible&&audio==null)audio=new XRRecordedFlightAudio(root,session.feedback);
            audio?.Tick(water,gas,audible&&running&&t<Clip.duration,jet.transform.position,session.IsPaused||review&&!playing||!audible);
            bool finalStep=!review&&!session.IsPaused&&lastTime>=0&&lastTime<Clip.duration&&t>=Clip.duration;
            bool advancing=!counting&&(running||finalStep)&&(lastTime>=0&&t>=lastTime&&t-lastTime<.6f||lastTime<0&&t<=.15f);
            if(audible&&advancing)audio.Launch(t,parts[rootIndex].position);
            if(!counting)
            {
                foreach(var e in Clip.events)
                {
                    if(e.time>t+.001f||!cues.Add(e))continue;
                    if(!advancing||e.time<Mathf.Max(0,lastTime)-.001f)continue;
                    bool record=e.kind=="APOGEE"&&e.height>recordToBeat+.01f;
                    if(audible)audio.Beat(e.kind,parts[rootIndex].position,record);
                    if(e.kind=="APOGEE")
                    {
                        // Locate the event between physical samples, not at the frame
                        // after it and not from the model's enlarged visual bounds.
                        int at=lo;while(at>0&&Clip.frames[at].time>e.time)at--;
                        var a=Clip.frames[at];var b=Clip.frames[Mathf.Min(at+1,Clip.frames.Count-1)];
                        var peakSource=Vector3.Lerp(a.poses[rootIndex].position,b.poses[rootIndex].position,Mathf.InverseLerp(a.time,b.time,e.time));
                        var peakPoint=board.position+board.TransformVector(peakSource*trajectoryScale+Vector3.up*launchRootOffset);
                        session.Tabletop.Effects.Emit("APOGEE",peakPoint,record,Id);apogee.Show(peakPoint,e.height,record);airflow.Clear();
                    }
                    else if(e.kind=="BOTTLE_BURST"||e.kind=="TANK_BURST"){int at=Array.FindIndex(Clip.tracks,p=>p.id==e.partId||p.partId==e.partId||p.definitionId==e.partId);PresentBurst(at>=0?at:rootIndex,e.kind=="BOTTLE_BURST");}
                    else if(!contactShown&&(e.kind=="GROUND_CONTACT"||e.kind=="WATER_CONTACT"||e.kind=="LANDED")){contactShown=true;var point=parts[rootIndex].position;point.y=Surface(point)+.002f;session.Tabletop.Effects.EmitContact(point,e.kind=="WATER_CONTACT",Id);}
                }
            }
            var network=session.heightWorkshop.Friends.Network;
            arrival?.Render(network?.State,network?network.ServerNow:0,review,board.position+board.up*.06f);
            lastTime=t;
        }
        void RenderNozzle(float water,float gas,bool running,bool clear,bool atLiftoff)
        {
            int nozzle=nozzleIndex>=0?nozzleIndex:rootIndex;
            var part=parts[nozzle];
            var bounds=geometry[nozzle];
            var outlet=part.TransformPoint(new Vector3(bounds.center.x,bounds.min.y,bounds.center.z));
            var direction=-part.up;
            var nozzleRotation=Quaternion.LookRotation(direction);
            jet.transform.SetPositionAndRotation(outlet,nozzleRotation);
            gasJet.transform.SetPositionAndRotation(outlet,nozzleRotation);
            running&=part.gameObject.activeSelf&&!detached[nozzle];
            bool spraying=running&&water>.001f;
            bool venting=running&&!spraying&&gas>.001f;
            bool reduced=session.progress.data.uiReduceMotion;
            float energy=Mathf.Sqrt(Mathf.Clamp01((water+gas)/12));
            float scale=modelScale/.15f;
            if(clear)ClearNozzleParticles();

            float length=spraying?Mathf.Lerp(.009f,.016f,energy)*scale*(reduced?.72f:1):0;
            if(length>0&&direction.y<-.05f)
                length=Mathf.Min(length,Mathf.Max(0,outlet.y-Surface(outlet))/-direction.y);
            waterStream.enabled=length>.001f*scale;
            if(waterStream.enabled)
            {
                waterStream.widthMultiplier=Mathf.Lerp(.0034f,.0054f,energy)*scale*(reduced?.8f:1);
                for(int i=0;i<waterStream.positionCount;i++)
                    waterStream.SetPosition(i,outlet+direction*(length*i/(waterStream.positionCount-1)));
            }

            float waterRate=spraying?(reduced?24:Mathf.Lerp(102,174,energy)):0;
            float gasRate=venting?(reduced?16:Mathf.Lerp(23,40,energy)):0;
            JetRate=waterRate+gasRate;
            if(spraying)
            {
                // Break up the core at its tapered end. The droplets keep moving
                // in world space when the nozzle transitions to gas.
                var shape=jet.shape;
                shape.position=Vector3.forward*(length*.76f);
                shape.radius=.0015f*scale;
                var main=jet.main;
                main.startSize=new ParticleSystem.MinMaxCurve(.0048f*scale,.0078f*scale);
                main.startSpeed=new ParticleSystem.MinMaxCurve(Mathf.Lerp(.21f,.34f,energy)*scale,Mathf.Lerp(.39f,.61f,energy)*scale);
                if(atLiftoff&&!clear&&!launchSplashShown)TryLaunchSplash(outlet,direction,energy,scale);
            }
            if(venting)
            {
                var shape=gasJet.shape;shape.radius=.002f*scale;
                var main=gasJet.main;
                main.startSize=new ParticleSystem.MinMaxCurve(.009f*scale,.015f*scale);
                main.startSpeed=new ParticleSystem.MinMaxCurve(Mathf.Lerp(.085f,.125f,energy)*scale,Mathf.Lerp(.16f,.22f,energy)*scale);
            }
            SetEmission(jet,waterRate);
            SetEmission(gasJet,gasRate,reduced?2:4,clearOnStop:true);
        }
        static void SetEmission(ParticleSystem particles,float rate,int firstPuff=0,bool clearOnStop=false)
        {
            var emission=particles.emission;emission.rateOverTime=rate;
            if(rate>0&&!particles.isEmitting)
            {particles.Play();if(firstPuff>0)particles.Emit(firstPuff);}
            else if(rate<=0&&(particles.isEmitting||clearOnStop&&particles.particleCount>0))
                particles.Stop(true,clearOnStop?ParticleSystemStopBehavior.StopEmittingAndClear:ParticleSystemStopBehavior.StopEmitting);
        }
        void TryLaunchSplash(Vector3 outlet,Vector3 direction,float energy,float scale)
        {
            var table=session.Tabletop;
            if(table.FreeRoom&&table.FreeRoom.Active)return; // Free MR has no miniature pad.
            var up=board.up;
            float incidence=-Vector3.Dot(direction,up);
            if(incidence<.35f)return;
            float height=Vector3.Dot(outlet-board.position,up);
            float distance=Mathf.Max(0,height)/incidence;
            if(height<-.006f*scale||distance>.055f*scale)return;
            var offset=Vector3.ProjectOnPlane(outlet+direction*distance-board.position,up);
            var arena=table.Layout.GetComponent<XRSharedArenaLayout>();
            float radius=arena?arena.LaunchHaloRadius:.066f*table.Layout.LandscapeDisplayScale;
            if(offset.sqrMagnitude>=radius*radius)return;
            launchSplashShown=true;
            table.Effects.PlayLaunchSplash(launchSplash,board.position+offset+up*(.002f*scale),up,board.right,energy,scale);
        }
        void ClearNozzleParticles()
        {
            static void Clear(ParticleSystem particles)
            {
                if(!particles.isStopped||particles.particleCount>0)
                    particles.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            }
            Clear(jet);Clear(gasJet);Clear(launchSplash);
        }
        public void Inspect(Transform detail,float time)
        {
            airflow.Clear();apogee.Hide();
            waterStream.enabled=false;
            ClearNozzleParticles();
            JetRate=0;
            var f=Clip.At(Mathf.Clamp(time,0,Clip.duration));var origin=f.poses[rootIndex];
            for(int i=0;i<parts.Length;i++){var p=f.poses[i];parts[i].gameObject.SetActive(p.visible);parts[i].SetPositionAndRotation(detail.position+detail.rotation*(p.position-origin.position),detail.rotation*p.rotation);parts[i].localScale=Vector3.one;}
        }
        public void Dispose(){arrival?.Dispose();airflow?.Dispose();audio?.Dispose();if(root){root.gameObject.SetActive(false);UnityEngine.Object.Destroy(root.gameObject);}}
    }
}
