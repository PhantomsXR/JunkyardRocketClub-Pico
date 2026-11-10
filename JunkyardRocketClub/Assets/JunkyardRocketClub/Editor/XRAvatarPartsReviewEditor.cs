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
        static void ReviewModularAvatars()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play mode before modular art review.");Directory.CreateDirectory(PartsOutput);
            var go=new GameObject("Modular avatar review");var preview=go.AddComponent<XRAvatarBuilderPreview>();preview.Setup();var previous=RenderTexture.active;
            try
            {
                var diagnostics=new System.Text.StringBuilder();var samples=new[]{new XRAvatarRecipe(),new XRAvatarRecipe{head="h02",hair="hair04",outfit="knight",gloves="flight",palette="ivory"},new XRAvatarRecipe{head="h03",hair="none",beard="beard02",outfit="flight",gloves="knight",palette="teal"},new XRAvatarRecipe{head="h04",hair="hair02",beard="beard01",accessory="fox",palette="berry"},new XRAvatarRecipe{head="h01",accessory="helmet",outfit="knight"}};
                for(int i=0;i<samples.Length;i++)
                {
                    preview.Render(samples[i]);RenderTexture.active=preview.Image;var image=new Texture2D(preview.Image.width,preview.Image.height,TextureFormat.RGBA32,false);image.ReadPixels(new Rect(0,0,image.width,image.height),0,0);image.Apply();File.WriteAllBytes(Path.Combine(PartsOutput,"composition-"+i+".png"),image.EncodeToPNG());int coverage=image.GetPixels32().Count(p=>p.a>100);UnityEngine.Object.DestroyImmediate(image);if(coverage<1500)throw new InvalidOperationException("Modular preview is empty: "+i);
                    var shapes=preview.Avatar.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(s=>s.sharedMesh).ToArray();
                    foreach(var skin in shapes){var mesh=new Mesh();skin.BakeMesh(mesh);var bounds=mesh.bounds;diagnostics.AppendLine(i+" / "+skin.name+" enabled="+skin.enabled+" active="+skin.gameObject.activeInHierarchy+" / "+bounds+" / transform="+skin.transform.position+" / bones="+skin.bones.Length);UnityEngine.Object.DestroyImmediate(mesh);if(bounds.size.magnitude>4)throw new InvalidOperationException("Modular mesh binding is out of scale: "+skin.name+" "+bounds);}
                }
                File.WriteAllText(Path.Combine(PartsOutput,"binding-diagnostics.txt"),diagnostics.ToString());File.WriteAllText(Path.Combine(PartsOutput,"art-review.txt"),"Five structural combinations rendered with non-empty alpha coverage and finite human-scale baked bounds. No build.\n");
            }
            finally{RenderTexture.active=previous;UnityEngine.Object.DestroyImmediate(go);}
        }
    }
}
#endif
