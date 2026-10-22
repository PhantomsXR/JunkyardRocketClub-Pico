using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
namespace JunkyardRocketClub
{
    // Layout and picking use scene geometry, including decorative meshes without colliders.
    // Conservative bounds reserve clear space; they never change render depth or hide obstacles.
    public sealed class WorkshopSpatialUI
    {
        Renderer[] renderers;float refreshAt;static int geometryRevision;int revision=-1;
        public static void InvalidateGeometry(){geometryRevision++;}
        readonly List<Obstacle> obstacles=new List<Obstacle>();
        struct Obstacle {public Rect rect;public float near,far;public bool focus;}
        void Refresh()
        {
            if(renderers!=null&&revision==geometryRevision&&Time.unscaledTime<refreshAt)return;
            renderers=Object.FindObjectsByType<Renderer>();refreshAt=Time.unscaledTime+.65f;revision=geometryRevision;
        }
        bool Solid(Renderer r,Camera view,Transform ignore)
        {
            return r&&r.enabled&&r.gameObject.activeInHierarchy&&(r is MeshRenderer||r is SkinnedMeshRenderer)&&
                (view.cullingMask&(1<<r.gameObject.layer))!=0&&(!ignore||!r.transform.IsChildOf(ignore))&&
                !r.GetComponent<TMPro.TMP_Text>()&&!r.GetComponentInParent<WorkshopRig>()&&r.name!="Selected silhouette"&&r.bounds.size.sqrMagnitude>.000001f;
        }
        static Vector3 Corner(Bounds b,int i)=>b.center+Vector3.Scale(b.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1));
        public static Rect Project(Camera view,Bounds bounds,out float near,out float far)
        {
            var min=new Vector2(float.PositiveInfinity,float.PositiveInfinity);var max=new Vector2(float.NegativeInfinity,float.NegativeInfinity);near=float.PositiveInfinity;far=float.NegativeInfinity;
            for(int i=0;i<8;i++)
            {
                var p=view.WorldToViewportPoint(Corner(bounds,i));near=Mathf.Min(near,p.z);far=Mathf.Max(far,p.z);
                min=Vector2.Min(min,p);max=Vector2.Max(max,p);
            }
            return Rect.MinMaxRect(min.x,min.y,max.x,max.y);
        }
        public bool Visible(Camera view,Ray ray,float distance,Transform ignore,Transform permitted=null)
        {
            Refresh();
            foreach(var r in renderers)
            {
                if(!Solid(r,view,ignore)||permitted&&r.transform.IsChildOf(permitted))continue;
                // Test oriented local bounds instead of the much larger world-space AABB.
                var t=r.transform;var local=new Ray(t.InverseTransformPoint(ray.origin),t.InverseTransformVector(ray.direction));
                var b=r.localBounds;if(b.Contains(local.origin))continue;
                if(b.IntersectRay(local,out float at))
                {var world=t.TransformPoint(local.GetPoint(at));float along=Vector3.Dot(world-ray.origin,ray.direction);if(along>.008f&&along<distance-.006f)return false;}
            }
            foreach(var hit in Physics.RaycastAll(ray,distance-.006f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Collide))
            {
                var c=hit.collider;if(ignore&&c.transform.IsChildOf(ignore)||permitted&&c.transform.IsChildOf(permitted)||c.GetComponentInParent<WorkshopRig>())continue;
                // Trigger volumes need a visible surface. Opaque scenery also blocks without a Renderer.
                if(!c.isTrigger&&!c.GetComponentInParent<UIDocument>())return false;
            }
            return true;
        }
        void Collect(Camera view,Transform panel,Transform focus)
        {
            Refresh();obstacles.Clear();
            foreach(var r in renderers)
            {
                if(!Solid(r,view,panel))continue;
                var rect=Project(view,r.bounds,out float near,out float far);
                if(near<view.nearClipPlane||far<0||rect.xMax<0||rect.xMin>1||rect.yMax<0||rect.yMin>1)continue;
                bool part=focus&&r.transform.IsChildOf(focus);
                part|=r.GetComponentInParent<WorkshopCRT>();
                var p=r.GetComponentInParent<WorkshopPart>();part|=p&&p.attached;
                obstacles.Add(new Obstacle{rect=rect,near=near,far=far,focus=part});
            }
        }
        bool Clear(Rect rect,float depth,Vector3 position,float height)
        {
            if(rect.xMin<.035f||rect.xMax>.965f||rect.yMin<.05f||rect.yMax>.94f||position.y-height*.5f<1.065f)return false;
            foreach(var o in obstacles)
            {
                // Keep selected/assembled parts readable on either side of the panel's depth.
                if(o.near>depth+.025f&&!o.focus)continue;
                var padded=o.rect;padded.xMin-=.012f;padded.xMax+=.012f;padded.yMin-=.014f;padded.yMax+=.014f;
                if(rect.Overlaps(padded))return false;
            }
            return true;
        }
        public bool Place(Camera view,Transform panel,Vector2 size,Transform focus,Bounds content,bool retain,out Vector3 position,out Quaternion rotation,out float scaleRatio)
        {
            Collect(view,panel,focus);rotation=view.transform.rotation;position=panel.position;scaleRatio=1;
            var focusRect=Project(view,content,out float near,out float far);float centerDepth=Mathf.Clamp((near+far)*.5f-.10f,.50f,2f);
            float tangent=Mathf.Tan(view.fieldOfView*.5f*Mathf.Deg2Rad);
            if(retain&&Quaternion.Angle(panel.rotation,rotation)<4)
            {
                var old=view.WorldToViewportPoint(panel.position);float hh=size.y/(2*old.z*tangent),ww=size.x/(2*old.z*tangent*view.aspect);
                if(old.z>.2f&&Clear(new Rect(old.x-ww*.5f,old.y-hh*.5f,ww,hh),old.z,panel.position,size.y)){rotation=panel.rotation;return true;}
            }
            float best=float.PositiveInfinity;bool found=false;
            // Stay beside the inspection content. A nearer plane is a fallback, not a depth override.
            for(int d=0;d<6;d++)
            {
                float ratio=1-d*.12f,depth=centerDepth*ratio;float hh=size.y/(2*centerDepth*tangent),ww=size.x/(2*centerDepth*tangent*view.aspect);
                if(hh>.87f||ww>.88f)continue;
                float right=focusRect.xMax+.035f+ww*.5f,left=focusRect.xMin-.035f-ww*.5f;
                for(int x=0;x<6;x++)for(int y=0;y<6;y++)
                {
                    float px=x==0?right:x==1?left:x==2?.965f-ww*.5f:x==3?.035f+ww*.5f:x==4?.5f:.7f;
                    float py=y==0?Mathf.Clamp(focusRect.center.y,.05f+hh*.5f,.94f-hh*.5f):.94f-hh*.5f-(y-1)*.065f;
                    var p=view.ViewportToWorldPoint(new Vector3(px,py,depth));var rect=new Rect(px-ww*.5f,py-hh*.5f,ww,hh);
                    if(!Clear(rect,depth,p,size.y*ratio))continue;
                    float score=Vector2.Distance(rect.center,focusRect.center)+d*.18f+(x>1?.08f:0);
                    if(score>=best)continue;best=score;position=p;scaleRatio=ratio;found=true;
                }
                if(found)break;
            }
            return found;
        }
        public bool IsClear(Camera view,Transform panel,Vector2 size,Transform focus)
        {
            Collect(view,panel,focus);var p=view.WorldToViewportPoint(panel.position);float tangent=Mathf.Tan(view.fieldOfView*.5f*Mathf.Deg2Rad);
            float h=size.y/(2*p.z*tangent),w=size.x/(2*p.z*tangent*view.aspect);
            return p.z>0&&Clear(new Rect(p.x-w*.5f,p.y-h*.5f,w,h),p.z,panel.position,size.y);
        }
        public static bool ElementContains(VisualElement root,VisualElement element,Vector2 point)
        {
            if(element==null||!element.enabledInHierarchy||element.resolvedStyle.display==DisplayStyle.None||element.resolvedStyle.visibility!=Visibility.Visible)return false;
            if(!ElementBounds(root,element).Contains(point))return false;
            for(var parent=element.parent;parent!=null&&parent!=root;parent=parent.parent)
                if(parent.resolvedStyle.display==DisplayStyle.None||parent.resolvedStyle.visibility!=Visibility.Visible||
                    !ElementBounds(root,parent).Contains(point))return false;
            return true;
        }
        // contentRect excludes button padding. The painted button, including padding, is the target.
        public static Rect ElementBounds(VisualElement root,VisualElement element)=>element.ChangeCoordinatesTo(root,new Rect(Vector2.zero,element.layout.size));
    }
}
