#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
namespace JunkyardRocketClub.Editor
{
    [InitializeOnLoad] public static class WorkshopStylizedWaterAuthoring
    {
        const string Root="Assets/JunkyardRocketClub/";
        static WorkshopStylizedWaterAuthoring(){SceneView.duringSceneGui+=view=>{if(!GameObject.Find("Lake with wind ripples"))return;view.camera.depthTextureMode|=DepthTextureMode.Depth;view.camera.GetUniversalAdditionalCameraData().requiresDepthTexture=true;};}
        static float Noise(float x,float y,float period,float seed)
        {
            float u=x/period,v=y/period;
            return Mathf.Lerp(Mathf.Lerp(Mathf.PerlinNoise(x+seed,y+seed),Mathf.PerlinNoise(x-period+seed,y+seed),u),Mathf.Lerp(Mathf.PerlinNoise(x+seed,y-period+seed),Mathf.PerlinNoise(x-period+seed,y-period+seed),u),v);
        }
        public static void ConfigureSurface(GameObject lake)
        {
            string path=Root+"Art/Models/Lakeside/StyledLakeSurface.asset";var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(!mesh){mesh=WorkshopLakeSurface.CreateSurfaceMesh(false);mesh.name="Styled lake · editor and runtime surface";AssetDatabase.CreateAsset(mesh,path);}
            lake.transform.SetPositionAndRotation(new Vector3(WorkshopLakeSurface.Centre.x,WorkshopLakeSurface.Level,WorkshopLakeSurface.Centre.y),Quaternion.identity);lake.transform.localScale=Vector3.one;lake.layer=4;lake.GetComponent<MeshFilter>().sharedMesh=mesh;
            foreach(var rock in lake.transform.root.GetComponentsInChildren<Transform>(true))
                if(rock.name.StartsWith("Kenney nature/stone_")&&WorkshopLakeSurface.SeatShoreRock(rock,WorkshopArt.VisibleModelBounds(rock.gameObject)))PrefabUtility.RecordPrefabInstancePropertyModifications(rock);
            PrefabUtility.RecordPrefabInstancePropertyModifications(lake.transform);PrefabUtility.RecordPrefabInstancePropertyModifications(lake.GetComponent<MeshFilter>());PrefabUtility.RecordPrefabInstancePropertyModifications(lake);
            foreach(var collider in lake.GetComponents<Collider>()){collider.enabled=false;PrefabUtility.RecordPrefabInstancePropertyModifications(collider);}
        }
        [MenuItem("Junkyard Rocket Club/Art/Apply stylized lake")]
        public static void Apply()
        {
            string path=Root+"Art/Textures/LakeSurfaceNoise.asset";var texture=AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if(!texture){texture=new Texture2D(256,256,TextureFormat.RGBA32,true,true){name="Lake foam and flow · seamless",wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Trilinear,anisoLevel=2};AssetDatabase.CreateAsset(texture,path);}
            var pixels=new Color[256*256];for(int y=0;y<256;y++)for(int x=0;x<256;x++)
            {float u=x/256f,v=y/256f;float r=Noise(u*6,v*6,6,17)*.72f+Noise(u*16,v*16,16,47)*.28f;pixels[y*256+x]=new Color(r,Noise(u*4,v*4,4,73),Noise(u*5,v*5,5,109),1);}
            texture.SetPixels(pixels);texture.Apply(true,false);EditorUtility.SetDirty(texture);
            var material=AssetDatabase.LoadAssetAtPath<Material>(Root+"Art/Materials/Lakeside/Lake.mat");
            material.SetTexture("_SurfaceNoise",texture);material.SetColor("_BaseColor",new Color(.075f,.46f,.53f));material.SetColor("_Shallow",new Color(.30f,.78f,.77f));material.SetColor("_FoamColor",new Color(.92f,.98f,.88f));material.SetColor("_CrestColor",new Color(.47f,.85f,.86f));material.SetFloat("_FoamDistance",.18f);material.SetFloat("_FoamStrength",1);material.SetFloat("_ReflectionStrength",.10f);material.SetFloat("_DebugFoam",0);EditorUtility.SetDirty(material);var lake=GameObject.Find("Lake with wind ripples");if(lake){ConfigureSurface(lake);var filters=new System.Collections.Generic.List<MeshFilter>();foreach(var node in lake.transform.root.GetComponentsInChildren<Transform>())if(node.name.StartsWith("Kenney nature/stone_"))filters.AddRange(node.GetComponentsInChildren<MeshFilter>());var field=WorkshopLakeShoreField.Create(filters);string fieldPath=Root+"Art/Textures/LakeShoreField.asset";var saved=AssetDatabase.LoadAssetAtPath<Texture2D>(fieldPath);if(saved){EditorUtility.CopySerialized(field,saved);Object.DestroyImmediate(field);}else{AssetDatabase.CreateAsset(field,fieldPath);saved=field;}material.SetTexture("_ShoreField",saved);material.SetVector("_ShoreFieldRect",WorkshopLakeShoreField.Rect);material.SetFloat("_RockFoamWidth",.12f);EditorUtility.SetDirty(material);UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(lake.scene);UnityEditor.SceneManagement.EditorSceneManager.SaveScene(lake.scene);}AssetDatabase.SaveAssets();SceneView.RepaintAll();
        }
    }
}
#endif
