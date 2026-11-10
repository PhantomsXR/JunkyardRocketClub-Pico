using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace JunkyardRocketClub
{
    // Four short, body-local wisps. There is no history buffer or persistent trail.
    public sealed class XRFlightAirflow:IDisposable
    {
        readonly LineRenderer[] wisps=new LineRenderer[4];
        readonly Vector3[] points=new Vector3[14];
        readonly Material material;
        readonly float radius,length;
        float strength;
        public float Strength=>strength;
        public int VisibleWisps {get;private set;}
        public XRFlightAirflow(Transform parent,Bounds bottle,float modelScale)
        {
            material=new Material(Shader.Find("JRC/XR/Flight Accent"));
            radius=Mathf.Max(.003f,Mathf.Max(bottle.extents.x,bottle.extents.z)*modelScale);
            length=Mathf.Max(.025f,bottle.size.y*modelScale);
            for(int i=0;i<wisps.Length;i++)
            {
                var go=new GameObject("Ascent airflow · "+i);go.layer=2;go.transform.SetParent(parent,false);
                var line=go.AddComponent<LineRenderer>();wisps[i]=line;line.sharedMaterial=material;line.useWorldSpace=true;line.positionCount=points.Length;
                line.shadowCastingMode=ShadowCastingMode.Off;line.receiveShadows=false;line.numCapVertices=3;
                line.widthCurve=new AnimationCurve(new Keyframe(0,0),new Keyframe(.25f,.8f),new Keyframe(.6f,1),new Keyframe(1,0));
                line.widthMultiplier=Mathf.Clamp(length*.018f,.00045f,.0013f);line.enabled=false;
            }
        }
        public void Tick(Vector3 center,Vector3 measuredVelocity,Camera view,float flightTime,bool ascending,bool reduced)
        {
            // Physical metres/second control strength; display scaling only sets the wisp size.
            float target=ascending&&!reduced&&measuredVelocity.y>.8f?Mathf.SmoothStep(0,1,Mathf.InverseLerp(1,18,measuredVelocity.magnitude)):0;
            strength=target<=0?0:Mathf.MoveTowards(strength,target,Time.unscaledDeltaTime*5);
            VisibleWisps=0;
            var axis=measuredVelocity.sqrMagnitude>.001f?measuredVelocity.normalized:Vector3.up;
            var toEye=view?view.transform.position-center:Vector3.back;var side=Vector3.Cross(axis,toEye).normalized;
            if(side.sqrMagnitude<.1f)side=Vector3.Cross(axis,Vector3.right).normalized;
            var around=Vector3.Cross(side,axis).normalized;
            for(int i=0;i<wisps.Length;i++)
            {
                var line=wisps[i];bool visible=strength>.005f;line.enabled=visible;if(!visible)continue;VisibleWisps++;
                float phase=Mathf.Repeat(flightTime*Mathf.Lerp(1.4f,3.6f,strength)+i*.29f,1);
                float fade=Mathf.Sin(phase*Mathf.PI)*strength;
                var radial=(side*(i%2==0?1:-1)+around*(i<2?.22f:-.32f)).normalized;
                float head=Mathf.Lerp(.65f,-.05f,phase),span=i<2?.7f:.42f;
                for(int p=0;p<points.Length;p++)
                {
                    float u=p/(float)(points.Length-1);
                    points[p]=center+axis*((head-u*span)*length)+radial*radius*(1.12f+Mathf.Sin(u*Mathf.PI)*.55f);
                }
                line.SetPositions(points);line.startColor=new Color(.88f,.98f,1,fade*.55f);line.endColor=new Color(.88f,.98f,1,0);
            }
        }
        public void Clear(){strength=0;VisibleWisps=0;foreach(var line in wisps)if(line)line.enabled=false;}
        public void Dispose(){foreach(var line in wisps)if(line)UnityEngine.Object.Destroy(line.gameObject);if(material)UnityEngine.Object.Destroy(material);}
    }
}
