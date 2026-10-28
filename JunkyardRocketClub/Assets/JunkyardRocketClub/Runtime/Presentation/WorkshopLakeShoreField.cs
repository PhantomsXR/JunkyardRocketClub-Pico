using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace JunkyardRocketClub
{
    // A static world-space silhouette field makes the stylized rim visible even from above,
    // where an overhanging rock otherwise hides its entire underwater depth intersection.
    public static class WorkshopLakeShoreField
    {
        public const int Width=1024,Height=512;
        public static readonly Vector4 Rect=new Vector4(-26,10.5f,52,25);
        static float Cross(Vector2 a,Vector2 b)=>a.x*b.y-a.y*b.x;
        static List<Vector2> Hull(List<Vector2> input)
        {
            var points=input.Distinct().OrderBy(p=>p.x).ThenBy(p=>p.y).ToArray();var result=new List<Vector2>();
            foreach(var p in points){while(result.Count>=2&&Cross(result[result.Count-1]-result[result.Count-2],p-result[result.Count-1])<=0)result.RemoveAt(result.Count-1);result.Add(p);}
            int lower=result.Count;for(int i=points.Length-2;i>=0;i--){var p=points[i];while(result.Count>lower&&Cross(result[result.Count-1]-result[result.Count-2],p-result[result.Count-1])<=0)result.RemoveAt(result.Count-1);result.Add(p);}if(result.Count>1)result.RemoveAt(result.Count-1);return result;
        }
        static float Distance(Vector2 point,List<Vector2> hull)
        {
            float nearest=float.MaxValue;bool inside=true;
            for(int i=0;i<hull.Count;i++){Vector2 a=hull[i],b=hull[(i+1)%hull.Count],edge=b-a,delta=point-a;inside&=Cross(edge,delta)>=0;var at=a+edge*Mathf.Clamp01(Vector2.Dot(delta,edge)/Mathf.Max(.0000001f,edge.sqrMagnitude));nearest=Mathf.Min(nearest,(point-at).sqrMagnitude);}
            return Mathf.Sqrt(nearest)*(inside?-1:1);
        }
        public static Texture2D Create(IEnumerable<MeshFilter> filters)
        {
            var pixels=new Color32[Width*Height];for(int i=0;i<pixels.Length;i++)pixels[i]=new Color32(255,255,255,255);
            foreach(var filter in filters)
            {
                var renderer=filter.GetComponent<Renderer>();if(!renderer||!renderer.enabled||!renderer.gameObject.activeInHierarchy)continue;var bounds=renderer.bounds;
                float radius=new Vector2((bounds.center.x-WorkshopLakeSurface.Centre.x)/26,(bounds.center.z-23)/12.5f).magnitude;
                if(radius>=.98f||bounds.min.y>WorkshopLakeSurface.Level||bounds.max.y<WorkshopLakeSurface.Level)continue;
                var points=new List<Vector2>();var mesh=filter.sharedMesh;if(!mesh)continue;
                if(mesh.isReadable)foreach(var vertex in mesh.vertices){var p=filter.transform.TransformPoint(vertex);points.Add(new Vector2(p.x,p.z));}
                else for(int i=0;i<48;i++){float a=i*2*Mathf.PI/48;points.Add(new Vector2(bounds.center.x+Mathf.Cos(a)*bounds.extents.x,bounds.center.z+Mathf.Sin(a)*bounds.extents.z));}
                var hull=Hull(points);if(hull.Count<3)continue;
                int x0=Mathf.Clamp(Mathf.FloorToInt((bounds.min.x-.45f-Rect.x)/Rect.z*Width),0,Width-1),x1=Mathf.Clamp(Mathf.CeilToInt((bounds.max.x+.45f-Rect.x)/Rect.z*Width),0,Width-1);
                int y0=Mathf.Clamp(Mathf.FloorToInt((bounds.min.z-.45f-Rect.y)/Rect.w*Height),0,Height-1),y1=Mathf.Clamp(Mathf.CeilToInt((bounds.max.z+.45f-Rect.y)/Rect.w*Height),0,Height-1);
                for(int y=y0;y<=y1;y++)for(int x=x0;x<=x1;x++)
                {var p=new Vector2(Rect.x+(x+.5f)/Width*Rect.z,Rect.y+(y+.5f)/Height*Rect.w);byte encoded=(byte)Mathf.RoundToInt(Mathf.Clamp01((Distance(p,hull)+.4f)/1.6f)*255);int i=y*Width+x;if(encoded<pixels[i].r)pixels[i]=new Color32(encoded,encoded,encoded,255);}
            }
            var texture=new Texture2D(Width,Height,TextureFormat.RGBA32,true,true){name="Lake · static rock silhouette distance",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear};texture.SetPixels32(pixels);texture.Apply(true,false);return texture;
        }
    }
}
