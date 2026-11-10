#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        static Color CleanColour(string context,string key)
        {
            switch(key)
            {
                case "Oak":case "Cedar":return new Color(.49f,.39f,.28f);
                case "Ivory":return new Color(.79f,.78f,.67f);
                case "PineDark":return new Color(.14f,.24f,.20f);
                case "PineLight":return new Color(.27f,.36f,.27f);
                case "Moss":return new Color(.31f,.39f,.28f);
                case "Sand":return new Color(.60f,.56f,.46f);
                case "Stone":return new Color(.45f,.49f,.47f);
                case "Roof":case "Ink":return new Color(.14f,.23f,.24f);
                case "TealEnamel":return new Color(.23f,.43f,.41f);
                case "EdgeWood":return new Color(.26f,.31f,.28f);
                case "Brass":return new Color(.44f,.43f,.34f);
                default:return new Color(.62f,.64f,.56f);
            }
        }
        static Material CleanFinish(Material source,string context)
        {
            string key=new[]{"Oak","Cedar","Panel","Ivory","TealEnamel","PineDark","PineLight","Moss","Sand","Stone","Roof","Ink","EdgeWood","Brass","WarmGlass"}.FirstOrDefault(k=>source.name.EndsWith(k))??source.name;
            string path=FinishFolder+"/Clean_"+context+"_"+key+".mat";var material=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!material){material=new Material(source){name="Clean_"+context+"_"+key};AssetDatabase.CreateAsset(material,path);}
            material.SetColor("_BaseColor",CleanColour(context,key));material.SetTexture("_BaseMap",null);material.SetFloat("_Smoothness",key=="Brass"?.38f:.22f);
            material.SetFloat("_Metallic",key=="Brass"?.5f:context=="Table"&&key=="TealEnamel"?.35f:0);material.SetFloat("_BumpScale",context=="Table"?.12f:.06f);material.enableInstancing=true;EditorUtility.SetDirty(material);return material;
        }
        static void CleanModel(Transform node,string context)
        {
            if(!node)return;
            foreach(var renderer in node.GetComponentsInChildren<MeshRenderer>(true))
            {
                if(renderer.sharedMaterials.Any(m=>m&&m.shader.name.Contains("Water")))continue;
                renderer.sharedMaterials=renderer.sharedMaterials.Select(m=>m?CleanFinish(m,context):m).ToArray();
            }
        }
        static void ComposeCleanStage(XRAssemblySceneLayout layout)
        {
            foreach(var old in layout.GetComponentsInChildren<Transform>(true).Where(t=>t.name=="Refined oak worktable"||t.name=="Crafted workshop room"||t.name=="Work surface collider").ToArray())if(old)UnityEngine.Object.DestroyImmediate(old.gameObject);
            layout.authoredRoom=null;
            if(!layout.playSpaceAnchor){layout.playSpaceAnchor=new GameObject("Tabletop play space · content only").transform;layout.playSpaceAnchor.SetParent(layout.transform,false);}
            layout.playSpaceAnchor.SetPositionAndRotation(new Vector3(0,1.052f,.35f),Quaternion.identity);layout.playSpaceAnchor.localScale=Vector3.one;
            layout.materialAnchor.SetParent(layout.playSpaceAnchor,false);layout.materialAnchor.localPosition=new Vector3(-.40f,0,-.08f);
            layout.assemblyAnchor.SetParent(layout.playSpaceAnchor,false);layout.assemblyAnchor.localPosition=new Vector3(-.04f,.029f,-.05f);
            var fixture=layout.GetComponentsInChildren<Transform>(true).FirstOrDefault(t=>t.name=="Baked PBR · Fixture");if(fixture){fixture.SetParent(layout.playSpaceAnchor,false);fixture.localPosition=new Vector3(-.04f,-.005f,-.05f);fixture.localScale=Vector3.one*.58f;}
            layout.diorama.Root.SetParent(layout.playSpaceAnchor,false);layout.diorama.Root.localPosition=new Vector3(-.12f,0,.47f);layout.diorama.Root.localRotation=Quaternion.identity;layout.diorama.Root.localScale=Vector3.one*.64f;
            CleanModel(layout.diorama.Root,"Landscape");
            var lake=layout.diorama.Root.GetComponentsInChildren<MeshRenderer>(true).FirstOrDefault(r=>r.name=="Shallow turquoise lake");
            if(lake)
            {
                string path=FinishFolder+"/CleanLakeWater.mat";var water=AssetDatabase.LoadAssetAtPath<Material>(path);if(!water){water=new Material(Resources.Load<Shader>("XRAssembly/MiniatureWater"));AssetDatabase.CreateAsset(water,path);}
                water.SetVector("_LakeCenter",new Vector4(layout.diorama.Root.position.x,layout.diorama.Root.position.z,0,0));water.SetVector("_LakeExtent",new Vector4(.453f*.64f,.242f*.64f,0,0));lake.sharedMaterial=water;EditorUtility.SetDirty(water);
            }
            foreach(var old in layout.GetComponentsInChildren<Transform>(true).Where(t=>t.name=="Inlaid workflow plaque").ToArray())UnityEngine.Object.DestroyImmediate(old.gameObject);
        }
        static void ApplyCleanMobileScene()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play Mode before updating authored artwork.");
            if(EditorSceneManager.GetActiveScene().path!=AssemblyScene)OpenAssemblyScene();
            PreparePressureSlider();
            var prefab=PrefabUtility.LoadPrefabContents(StagePrefab);
            try{ComposeCleanStage(prefab.GetComponent<XRAssemblySceneLayout>());PrefabUtility.SaveAsPrefabAsset(prefab,StagePrefab);}finally{PrefabUtility.UnloadPrefabContents(prefab);}
            var boot=UnityEngine.Object.FindAnyObjectByType<WorkshopBoot>();ComposeCleanStage(boot.xrAssemblyLayout);
            foreach(var renderer in boot.environmentInstance.GetComponentsInChildren<Renderer>(true))renderer.enabled=false;
            if(boot.xrAssemblyLayout.fillLight){boot.xrAssemblyLayout.fillLight.intensity=1.8f;boot.xrAssemblyLayout.fillLight.color=new Color(.83f,.91f,1);}
            boot.xrAssemblyLayout.ApplyLighting();if(boot.tabletopRigInstance&&boot.tabletopRigInstance.Camera){boot.tabletopRigInstance.Camera.clearFlags=CameraClearFlags.SolidColor;boot.tabletopRigInstance.Camera.backgroundColor=new Color(.12f,.17f,.18f);}EditorUtility.SetDirty(boot.xrAssemblyLayout);AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(boot.gameObject.scene);EditorSceneManager.SaveScene(boot.gameObject.scene);
        }
    }
}
#endif
