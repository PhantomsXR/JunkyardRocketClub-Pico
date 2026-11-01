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
        readonly Transform root,board,marker,peakMarker;
        readonly Transform[] parts;
        readonly WorkshopBottleLiquid[] liquids;
        readonly TMP_Text label;
        readonly Vector3 lane;
        readonly Material paint;
        readonly List<LineRenderer> trails=new List<LineRenderer>();
        readonly List<Vector3> strip=new List<Vector3>();
        readonly List<Material> owned=new List<Material>();
        readonly int rootIndex;
        public Vector3 MarkerPosition=>marker.position;
        public float CurrentHeight {get;private set;}
        public float ShownPeak {get;private set;}
        public bool Overflow {get;private set;}

        public XRTabletopFlight(WorkshopSession session,Transform board,string id,string name,HeightMatchReplay clip,int slot,Color color)
        {
            Id=id;Name=name;Clip=clip;this.board=board;lane=new Vector3((slot-1.5f)*.10f,0,slot%2==0?-.035f:.035f);
            root=new GameObject("Tabletop read-only · "+name).transform;root.SetParent(board,false);
            parts=new Transform[clip.tracks.Length];liquids=new WorkshopBottleLiquid[parts.Length];rootIndex=Array.FindIndex(clip.tracks,t=>t.id=="root");
            if(rootIndex<0)throw new ArgumentException("Tabletop replay needs a root bottle");
            for(int i=0;i<parts.Length;i++)
            {
                var d=session.shop.catalog.FirstOrDefault(p=>p.id==clip.tracks[i].definitionId);if(!d)throw new ArgumentException("Unknown replay part");
                var go=new GameObject("Recorded part "+clip.tracks[i].id);parts[i]=go.transform;parts[i].SetParent(root,false);
                WorkshopArt.PartVisual(d,parts[i]);
                if(d.kind==PartKind.Bottle){var water=new GameObject("Recorded water");water.transform.SetParent(parts[i],false);liquids[i]=water.AddComponent<WorkshopBottleLiquid>();liquids[i].SetupPlayback(d.height,WorkshopPolishedArt.BottleRadius(d)*.965f);}
                foreach(var c in go.GetComponentsInChildren<Collider>())UnityEngine.Object.Destroy(c);
            }
            paint=WorkshopArt.Material(color);owned.Add(paint);
            marker=WorkshopArt.Shape("Numbered flight locator",PrimitiveType.Sphere,root,Vector3.zero,Vector3.one*.022f,paint).transform;
            peakMarker=WorkshopArt.Shape("Recorded peak",PrimitiveType.Cube,root,Vector3.zero,new Vector3(.040f,.004f,.018f),paint).transform;
            label=XRTabletopWorkshop.Text(root,"",.025f,new Vector2(.36f,.09f),color);label.alignment=TextAlignmentOptions.Center;
        }
        public float FitRange()
        {
            float range=1;
            foreach(var f in Clip.frames)
            {
                var p=f.poses[rootIndex].position;
                range=Mathf.Max(range,p.y,Mathf.Abs(p.x)*XRTabletopSpace.Height/(XRTabletopSpace.HalfWidth-Mathf.Abs(lane.x)),Mathf.Abs(p.z)*XRTabletopSpace.Height/(XRTabletopSpace.HalfDepth-Mathf.Abs(lane.z)));
            }
            return Mathf.Max(XRTabletopSpace.DefaultRange,Mathf.Ceil(range*1.05f/50)*50);
        }
        LineRenderer Trail(int index)
        {
            while(trails.Count<=index)
            {
                var line=new GameObject("Clipped real trajectory").AddComponent<LineRenderer>();line.transform.SetParent(root,false);line.useWorldSpace=false;line.sharedMaterial=paint;
                line.startWidth=line.endWidth=.002f;line.numCornerVertices=2;line.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;trails.Add(line);
            }
            return trails[index];
        }
        void Flush(ref int count)
        {if(strip.Count>1){var line=Trail(count++);line.enabled=true;line.positionCount=strip.Count;line.SetPositions(strip.ToArray());}strip.Clear();}
        public void Render(float time,float range,bool review,bool selected,Camera view,bool playing)
        {
            if(Clip.frames.Count==0)return;
            float t=Mathf.Clamp(time,0,Clip.duration);var frames=Clip.frames;int lo=0,hi=frames.Count-1;
            while(lo<hi){int mid=(lo+hi+1)/2;if(frames[mid].time<=t)lo=mid;else hi=mid-1;}
            var f=frames[lo];var n=frames[Math.Min(lo+1,frames.Count-1)];float u=Mathf.InverseLerp(f.time,n.time,t);float scale=XRTabletopSpace.Height/range;
            for(int i=0;i<parts.Length;i++)
            {
                var p=f.poses[i];parts[i].gameObject.SetActive(p.visible);parts[i].localPosition=XRTabletopSpace.Map(Vector3.Lerp(p.position,n.poses[i].position,u),lane,range);
                parts[i].localRotation=Quaternion.Slerp(p.rotation,n.poses[i].rotation,u);parts[i].localScale=Vector3.one*scale;
                if(!XRTabletopSpace.Volume.Contains(parts[i].localPosition))parts[i].gameObject.SetActive(false);
                if(liquids[i])liquids[i].SetPlaybackFraction(Mathf.Lerp(p.liquid,n.poses[i].liquid,u));
            }
            var actual=XRTabletopSpace.Map(Vector3.Lerp(f.poses[rootIndex].position,n.poses[rootIndex].position,u),lane,range);
            marker.localPosition=XRTabletopSpace.Clamp(actual);Overflow=(actual-marker.localPosition).sqrMagnitude>1e-8f;
            CurrentHeight=Mathf.Max(0,Mathf.Lerp(f.height,n.height,u));ShownPeak=0;
            var peak=frames[0];int used=0;strip.Clear();
            for(int i=0;i<frames.Count;i++)
            {
                if((review||frames[i].time<=t)&&frames[i].height>peak.height)peak=frames[i];
                if(i==0)continue;float endTime=review?Clip.duration:t;if(frames[i-1].time>endTime)break;
                var a=XRTabletopSpace.Map(frames[i-1].poses[rootIndex].position,lane,range);
                float part=Mathf.InverseLerp(frames[i-1].time,frames[i].time,Mathf.Min(endTime,frames[i].time));
                var b=XRTabletopSpace.Map(Vector3.Lerp(frames[i-1].poses[rootIndex].position,frames[i].poses[rootIndex].position,part),lane,range);
                if(XRTabletopSpace.Clip(a,b,out var start,out var end))
                {if(strip.Count>0&&(strip[strip.Count-1]-start).sqrMagnitude>.000001f)Flush(ref used);if(strip.Count==0)strip.Add(start);strip.Add(end);}
                else Flush(ref used);
            }
            Flush(ref used);for(int i=used;i<trails.Count;i++)trails[i].enabled=false;
            ShownPeak=review?Clip.peak:Mathf.Max(peak.height,CurrentHeight);
            peakMarker.gameObject.SetActive(t>0||review);peakMarker.localPosition=XRTabletopSpace.Clamp(XRTabletopSpace.Map(peak.poses[rootIndex].position,lane,range));
            label.gameObject.SetActive(selected);label.transform.position=marker.position+Vector3.up*.04f+Vector3.right*.015f;
            label.text=Name+"  "+(review?Clip.peak:CurrentHeight).ToString("F1")+" m"+(Overflow?"\n超出显示范围":"");
            if(view)label.transform.rotation=view.transform.rotation;
            marker.localScale=Vector3.one*(selected?.028f:.018f);
        }
        public void Inspect(Transform detail,float time)
        {
            marker.gameObject.SetActive(false);peakMarker.gameObject.SetActive(false);label.gameObject.SetActive(false);
            var f=Clip.At(Mathf.Clamp(time,0,Clip.duration));var origin=f.poses[rootIndex];
            for(int i=0;i<parts.Length;i++)
            {var p=f.poses[i];parts[i].gameObject.SetActive(p.visible);parts[i].position=detail.position+detail.rotation*(p.position-origin.position);parts[i].rotation=detail.rotation*p.rotation;parts[i].localScale=Vector3.one;}
        }
        public void Dispose(){if(root){root.gameObject.SetActive(false);UnityEngine.Object.Destroy(root.gameObject);}foreach(var m in owned)if(m)UnityEngine.Object.Destroy(m);}
    }
}
