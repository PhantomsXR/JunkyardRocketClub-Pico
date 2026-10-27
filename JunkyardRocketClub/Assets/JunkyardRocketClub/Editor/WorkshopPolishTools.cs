#if UNITY_EDITOR
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
namespace JunkyardRocketClub.Editor
{
    public static class WorkshopPolishTools
    {
        const string Root="Assets/JunkyardRocketClub/Resources/Polish/";
        static Texture2D Texture(string name,bool normal=false,bool linear=false)
        {
            string path=Root+name+".png";if(!File.Exists(path))return null;var importer=(TextureImporter)AssetImporter.GetAtPath(path);
            if(importer){importer.textureType=normal?TextureImporterType.NormalMap:TextureImporterType.Default;importer.sRGBTexture=!normal&&!linear;importer.mipmapEnabled=true;importer.maxTextureSize=name.StartsWith("Nature/")?2048:1024;importer.textureCompression=TextureImporterCompression.Compressed;importer.SaveAndReimport();}
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
        static Material Material(string name,string shaderName)
        {string path=Root+name+".mat";var material=AssetDatabase.LoadAssetAtPath<Material>(path);var shader=Shader.Find(shaderName);if(!shader)throw new System.InvalidOperationException("Missing shader "+shaderName);if(!material){material=new Material(shader);AssetDatabase.CreateAsset(material,path);}else material.shader=shader;material.enableInstancing=true;return material;}
        [MenuItem("Junkyard Rocket Club/Polish/Refresh native part thumbnails (Play mode)")]
        public static void RefreshPartThumbnails()
        {
            var session=Object.FindAnyObjectByType<WorkshopSession>();if(!Application.isPlaying||!session||!session.shop)throw new System.InvalidOperationException("Open the Height Workshop in Play mode first");
            const int layer=31;string folder="Assets/JunkyardRocketClub/Resources/HeightUI/Parts";Directory.CreateDirectory(folder);
            var cameraObject=new GameObject("Polished catalogue preview camera");var camera=cameraObject.AddComponent<Camera>();camera.enabled=false;camera.orthographic=true;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.14f,.22f,.23f,0);camera.cullingMask=1<<layer;camera.nearClipPlane=.01f;camera.farClipPlane=20;camera.aspect=1;
            var prior=RenderTexture.active;var target=RenderTexture.GetTemporary(256,256,24,RenderTextureFormat.ARGB32);camera.targetTexture=target;
            try
            {
                foreach(var definition in session.shop.catalog)
                {
                    var model=new GameObject("Polished catalogue isolated model");model.transform.position=new Vector3(900,900,900);
                    try
                    {
                        WorkshopArt.PartVisual(definition,model.transform);foreach(var t in model.GetComponentsInChildren<Transform>(true))t.gameObject.layer=layer;var bounds=WorkshopArt.VisibleModelBounds(model);camera.transform.position=bounds.center+new Vector3(.48f,.18f,-2)*3;camera.transform.LookAt(bounds.center);camera.orthographicSize=Mathf.Max(bounds.size.y,bounds.size.x)*.65f;camera.Render();RenderTexture.active=target;var texture=new Texture2D(256,256,TextureFormat.RGBA32,false);texture.ReadPixels(new Rect(0,0,256,256),0,0);texture.Apply();File.WriteAllBytes(folder+"/"+definition.id+".png",texture.EncodeToPNG());Object.DestroyImmediate(texture);
                    }
                    finally{Object.DestroyImmediate(model);}
                }
            }
            finally{camera.targetTexture=null;RenderTexture.active=prior;RenderTexture.ReleaseTemporary(target);Object.DestroyImmediate(cameraObject);}
            AssetDatabase.Refresh();Debug.Log("Refreshed 32 native material thumbnails from current game geometry");
        }
        [MenuItem("Junkyard Rocket Club/Polish/Configure PBR assets")]
        public static void Configure()
        {
            Directory.CreateDirectory(Root+"Nature");AssetDatabase.Refresh();
            var pet=Material("GlassPET","JunkyardRocketClub/Polished PET");pet.SetColor("_GlassTint",new Color(.93f,.98f,1f));pet.SetFloat("_GlassOpacity",.025f);pet.SetFloat("_EdgeOpacity",.85f);pet.SetFloat("_GlassSmoothness",.88f);pet.SetFloat("_NormalScale",.12f);pet.SetTexture("_NormalMap",Texture("PET_Normal",true));pet.renderQueue=3100;EditorUtility.SetDirty(pet);
            var liquid=Material("LiquidPBR","JunkyardRocketClub/Contained Liquid PBR");liquid.renderQueue=3000;EditorUtility.SetDirty(liquid);
            var oak=Material("Nature/OakPBR","Universal Render Pipeline/Lit");oak.SetColor("_BaseColor",Color.white);oak.SetTexture("_BaseMap",Texture("Nature/Oak_BaseColor"));oak.SetTexture("_BumpMap",Texture("Nature/Oak_Normal",true));oak.SetTexture("_MetallicGlossMap",Texture("Nature/Oak_Mask",false,true));oak.SetTexture("_OcclusionMap",Texture("Nature/Oak_Mask",false,true));oak.SetFloat("_BumpScale",.8f);oak.SetFloat("_Smoothness",1);oak.SetFloat("_OcclusionStrength",.7f);oak.EnableKeyword("_NORMALMAP");oak.EnableKeyword("_METALLICSPECGLOSSMAP");oak.EnableKeyword("_OCCLUSIONMAP");EditorUtility.SetDirty(oak);
            string contactPath=Root+"PETContact.physicMaterial";var contact=AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(contactPath);if(!contact){contact=new PhysicsMaterial("PET contact");AssetDatabase.CreateAsset(contact,contactPath);}contact.staticFriction=.46f;contact.dynamicFriction=.29f;contact.bounciness=.19f;contact.frictionCombine=PhysicsMaterialCombine.Average;contact.bounceCombine=PhysicsMaterialCombine.Average;EditorUtility.SetDirty(contact);
            AssetDatabase.SaveAssets();Debug.Log("PBR polish assets configured; source models and high/low bake reports are retained in ArtSource/PolishV3.");
        }
    }
}
#endif
