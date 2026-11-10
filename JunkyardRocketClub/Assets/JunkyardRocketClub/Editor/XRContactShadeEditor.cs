#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        [Serializable]sealed class ContactContrastPixels
        {public float sceneMeanBefore,sceneMeanAfter,sceneBrightnessRatio,brightSurfaceRatio,darkenedFraction;public int pixels;}
        static void MeasureContactContrast()
        {
            string output=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRLightingContrast"));
            var before=new Texture2D(2,2);var after=new Texture2D(2,2);
            try
            {
                before.LoadImage(File.ReadAllBytes(Path.Combine(output,"before-after-overview.png")));after.LoadImage(File.ReadAllBytes(Path.Combine(LightingOutput,"after-overview.png")));
                if(before.width!=after.width||before.height!=after.height)throw new InvalidOperationException("Lighting comparison framing differs.");
                var a=before.GetPixels32();var b=after.GetPixels32();double oldSum=0,newSum=0,oldBright=0,newBright=0;int count=0,darker=0,bright=0;
                float Luma(Color32 c)=>(.2126f*c.r+.7152f*c.g+.0722f*c.b)/255;
                for(int y=0;y<before.height;y++)for(int x=1;x<before.width;x++)
                {
                    int index=y*before.width+x;var p=a[index];var sky=a[y*before.width];
                    if(Mathf.Max(Mathf.Abs(p.r-sky.r),Mathf.Abs(p.g-sky.g),Mathf.Abs(p.b-sky.b))<25)continue;
                    float old=Luma(p),current=Luma(b[index]);oldSum+=old;newSum+=current;count++;if(current<old*.85f)darker++;
                    if(old>.68f){oldBright+=old;newBright+=current;bright++;}
                }
                var report=new ContactContrastPixels{pixels=count,sceneMeanBefore=(float)(oldSum/count),sceneMeanAfter=(float)(newSum/count),sceneBrightnessRatio=(float)(newSum/oldSum),brightSurfaceRatio=(float)(newBright/oldBright),darkenedFraction=darker/(float)count};
                File.WriteAllText(Path.Combine(output,"brightness.json"),JsonUtility.ToJson(report,true));
            }
            finally{UnityEngine.Object.DestroyImmediate(before);UnityEngine.Object.DestroyImmediate(after);}
        }
        static void BakeTabletopContactShade(XRAssemblySceneLayout layout,XRTabletopLightingProfile profile)
        {
            var root=layout.diorama.Root;var plants=root.Find("Meadow · vendor trees and bushes");
            var trees=plants.Cast<Transform>().Where(t=>t.name.StartsWith("Meadow · Tree_",StringComparison.Ordinal)).Select(t=>(node:t,bounds:XRPartGeometry.BoundsIn(t.gameObject,root),basePoint:root.InverseTransformPoint(t.position))).ToArray();
            var cedar=root.GetComponentsInChildren<MeshRenderer>().First(r=>r.name=="Park · Cedar");var building=XRPartGeometry.BoundsIn(cedar.gameObject,root);
            const int width=256;var pixels=new Color32[width*width];var rect=profile.contactRect;float sum=0;int shaded=0;
            for(int y=0;y<width;y++)for(int x=0;x<width;x++)
            {
                var p=new Vector2(rect.x+(x+.5f)/width*rect.z,rect.y+(y+.5f)/width*rect.w);float contact=0,canopy=0;
                foreach(var tree in trees)
                {
                    var baseDelta=p-new Vector2(tree.basePoint.x,tree.basePoint.z);float radius=Mathf.Clamp(Mathf.Min(tree.bounds.size.x,tree.bounds.size.z)*.12f,.012f,.026f);
                    contact=Mathf.Max(contact,Mathf.Exp(-baseDelta.sqrMagnitude/(radius*radius)));
                    var delta=p-new Vector2(tree.bounds.center.x,tree.bounds.center.z);var ext=new Vector2(Mathf.Max(.025f,tree.bounds.extents.x*.90f),Mathf.Max(.025f,tree.bounds.extents.z*.90f));
                    canopy=Mathf.Max(canopy,Mathf.Exp(-1.8f*(delta.x*delta.x/(ext.x*ext.x)+delta.y*delta.y/(ext.y*ext.y))));
                }
                float dx=Mathf.Max(0,Mathf.Abs(p.x-building.center.x)-building.extents.x),dz=Mathf.Max(0,Mathf.Abs(p.y-building.center.z)-building.extents.z);
                float distance=dx*dx+dz*dz;contact=Mathf.Max(contact,.85f*Mathf.Exp(-distance/(.018f*.018f)));canopy=Mathf.Max(canopy,.25f*Mathf.Exp(-distance/(.045f*.045f)));
                float attenuation=Mathf.Min(.55f,contact*profile.contactStrength+canopy*profile.canopyShade);sum+=attenuation;if(attenuation>.01f)shaded++;
                pixels[y*width+x]=new Color(contact,canopy,0,1);
            }
            string path=LightingFolder+"/MeadowContactShade.png";var texture=new Texture2D(width,width,TextureFormat.RGBA32,true,true);texture.SetPixels32(pixels);texture.Apply();File.WriteAllBytes(path,texture.EncodeToPNG());UnityEngine.Object.DestroyImmediate(texture);AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
            var importer=(TextureImporter)AssetImporter.GetAtPath(path);importer.sRGBTexture=false;importer.mipmapEnabled=true;importer.wrapMode=TextureWrapMode.Clamp;importer.filterMode=FilterMode.Trilinear;importer.isReadable=false;importer.textureCompression=TextureImporterCompression.Uncompressed;importer.maxTextureSize=256;importer.SaveAndReimport();profile.contactShade=AssetDatabase.LoadAssetAtPath<Texture2D>(path);EditorUtility.SetDirty(profile);
            string output=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRLightingContrast"));Directory.CreateDirectory(output);
            File.WriteAllText(Path.Combine(output,"contact-map.json"),"{\"trees\":"+trees.Length+",\"resolution\":256,\"meanGroundAttenuation\":"+(sum/pixels.Length).ToString(System.Globalization.CultureInfo.InvariantCulture)+",\"affectedFraction\":"+(shaded/(float)pixels.Length).ToString(System.Globalization.CultureInfo.InvariantCulture)+"}");
        }
    }
}
#endif
