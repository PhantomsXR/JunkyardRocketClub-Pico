#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using TMPro;

namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        const string FinishFolder="Assets/JunkyardRocketClub/Resources/XRAssembly/Finishes";
        [MenuItem("Junkyard Rocket Club/XR Hologram/Refine authored workshop (no build)")]
        public static void PolishAssemblyScene()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Leave Play Mode before refining the authored scene.");
            OpenAssemblyScene();PrepareFinishes();
            var boot=UnityEngine.Object.FindAnyObjectByType<WorkshopBoot>();WorkshopAssets.Active=boot.assets;
            var stage=PrefabUtility.LoadPrefabContents(StagePrefab);
            try
            {
                var layout=stage.GetComponent<XRAssemblySceneLayout>();layout.materialAnchor.localPosition=new Vector3(-.26f,1.047f,.12f);
                foreach(var child in stage.GetComponentsInChildren<Transform>(true).Where(t=>t.parent==stage.transform&&(t.name.StartsWith("Oak work surface")||t.name=="Inset metal table leg"||t.name=="Refined oak worktable"||t.name=="Crafted workshop room"||t.name=="Work surface collider"||t.name=="Inlaid workflow plaque")).ToArray())UnityEngine.Object.DestroyImmediate(child.gameObject);
                PolishedModel("RefinedWorktable",stage.transform,Vector3.zero).name="Refined oak worktable";
                var top=new GameObject("Work surface collider");top.transform.SetParent(stage.transform,false);top.transform.localPosition=new Vector3(0,1.01f,.45f);var collider=top.AddComponent<BoxCollider>();collider.size=new Vector3(1.25f,.065f,1.17f);
                var root=layout.diorama.Root;var pad=layout.diorama.LaunchPad;
                foreach(var child in root.GetComponentsInChildren<Transform>(true).Where(t=>t.parent==root&&t!=pad).ToArray())UnityEngine.Object.DestroyImmediate(child.gameObject);
                PolishedModel("RefinedLakeside",root,Vector3.zero);
                var water=WorkshopArt.Shape("Shallow turquoise lake",PrimitiveType.Cylinder,root,new Vector3(0,.018f,0),new Vector3(.895f,.001f,.48f),Finish("LakeWater"));
                layout.authoredRoom=PolishedModel("RefinedWorkshopRoom",stage.transform,Vector3.zero);layout.authoredRoom.name="Crafted workshop room";
                if(layout.editPreview)UnityEngine.Object.DestroyImmediate(layout.editPreview);
                var plaque=XRAssemblyArt.Label(stage.transform,"装 配  →  动 力",new Vector3(-.28f,1.049f,-.146f),new Vector2(.26f,.041f),.014f,new Color(.045f,.13f,.12f));plaque.name="Inlaid workflow plaque";plaque.transform.localRotation=Quaternion.Euler(90,0,0);
                PersistStageResources(stage);PrefabUtility.SaveAsPrefabAsset(stage,StagePrefab);
            }
            finally{PrefabUtility.UnloadPrefabContents(stage);}
            // Reload the existing scene's prefab instance, preserving its authored gameplay references.
            EditorSceneManager.OpenScene(AssemblyScene);
            boot=UnityEngine.Object.FindAnyObjectByType<WorkshopBoot>();var live=boot.xrAssemblyLayout;
            foreach(var r in boot.environmentInstance.GetComponentsInChildren<Renderer>(true))r.enabled=false;
            var lights=boot.tabletopKeyLight.transform.parent;
            foreach(var old in lights.GetComponentsInChildren<Light>())if(old!=boot.tabletopKeyLight)UnityEngine.Object.DestroyImmediate(old.gameObject);
            var fill=new GameObject("Cool window bounce").AddComponent<Light>();fill.transform.SetParent(lights,false);fill.transform.position=new Vector3(-.7f,2.15f,.65f);fill.type=LightType.Point;fill.range=4;fill.intensity=1.1f;fill.color=new Color(.71f,.86f,.91f);fill.shadows=LightShadows.None;
            live.keyLight=boot.tabletopKeyLight;live.fillLight=fill;live.ApplyLighting();
            var oldProbe=UnityEngine.Object.FindObjectsByType<ReflectionProbe>();foreach(var p in oldProbe)UnityEngine.Object.DestroyImmediate(p.gameObject);
            var probe=new GameObject("Authored workshop reflection").AddComponent<ReflectionProbe>();probe.transform.position=new Vector3(0,1.5f,.4f);probe.mode=ReflectionProbeMode.Realtime;probe.refreshMode=ReflectionProbeRefreshMode.ViaScripting;probe.timeSlicingMode=ReflectionProbeTimeSlicingMode.NoTimeSlicing;probe.resolution=64;probe.size=new Vector3(4.5f,3,4);probe.intensity=.8f;probe.boxProjection=true;live.previewReflection=probe;
            bool previous=QualitySettings.realtimeReflectionProbes;QualitySettings.realtimeReflectionProbes=true;probe.RenderProbe();QualitySettings.realtimeReflectionProbes=previous;
            EditorUtility.SetDirty(live);EditorSceneManager.MarkSceneDirty(boot.gameObject.scene);EditorSceneManager.SaveScene(boot.gameObject.scene);AssetDatabase.SaveAssets();
            FrameAssembly();CaptureAuthoredScene();
        }
        static void InspectPolish()
        {
            var text=new System.Text.StringBuilder();
            foreach(var name in new[]{"RefinedWorktable","RefinedLakeside","RefinedWorkshopRoom"})
            {
                var source=Resources.Load<GameObject>("XRAssembly/"+name);text.AppendLine(name+" rotation="+source.transform.localEulerAngles+" scale="+source.transform.localScale);
                foreach(var r in source.GetComponentsInChildren<Renderer>())text.AppendLine(r.name+" "+r.bounds+" finishes="+string.Join(",",r.sharedMaterials.Select(m=>m.name)));
            }
            var layout=UnityEngine.Object.FindAnyObjectByType<XRAssemblySceneLayout>();foreach(var r in layout.GetComponentsInChildren<Renderer>())if(r.name=="Oak"||r.name=="Sand")text.AppendLine("SCENE "+r.name+" "+r.bounds+" "+string.Join(",",r.sharedMaterials.Select(m=>m.name+"/"+m.color)));
            var lod=layout.projector?layout.projector.GetComponent<LODGroup>():null;
            if(lod)foreach(var level in lod.GetLODs())text.AppendLine("LOD "+level.screenRelativeTransitionHeight+" "+string.Join(",",level.renderers.Select(r=>r.name)));

            File.WriteAllText(Path.Combine(Output,"artwork-inspection.txt"),text.ToString());
        }
        static GameObject PolishedModel(string name,Transform parent,Vector3 at)
        {
            var source=Resources.Load<GameObject>("XRAssembly/"+name);if(!source)throw new InvalidOperationException("Missing Blender artwork "+name);
            var go=(GameObject)PrefabUtility.InstantiatePrefab(source);go.transform.SetParent(parent,false);go.transform.localPosition=at;go.transform.localRotation=Quaternion.Euler(0,180,0);
            foreach(var r in go.GetComponentsInChildren<Renderer>())r.sharedMaterials=r.sharedMaterials.Select(m=>Finish(m.name.Split('.')[0])).ToArray();
            return go;
        }
        static Material Finish(string role)=>AssetDatabase.LoadAssetAtPath<Material>(FinishFolder+"/"+role+".mat")??throw new InvalidOperationException("Missing finish "+role);
        static void PrepareFinishes()
        {
            Directory.CreateDirectory(FinishFolder);AssetDatabase.Refresh();
            void Make(string role,Color color,float metallic,float smooth,float grain=0)
            {
                string path=FinishFolder+"/"+role+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);var shader=Shader.Find("Universal Render Pipeline/Lit");
                if(!m){m=new Material(shader);AssetDatabase.CreateAsset(m,path);}m.shader=shader;m.SetColor("_BaseColor",color);m.SetFloat("_Metallic",metallic);m.SetFloat("_Smoothness",smooth);m.enableInstancing=true;
                m.SetTexture("_BaseMap",null);if(grain>0){m.SetTexture("_BaseMap",Resources.Load<Texture2D>("XRAssembly/WarmOak_BaseColor"));m.SetTextureScale("_BaseMap",new Vector2(1.4f,1.4f));}EditorUtility.SetDirty(m);
            }
            Make("Oak",new Color(.94f,.87f,.74f),0,.37f,.40f);Make("EdgeWood",new Color(.58f,.43f,.27f),0,.35f,.35f);
            Make("TealEnamel",new Color(.065f,.23f,.21f),.45f,.58f);Make("Brass",new Color(.65f,.46f,.22f),.78f,.56f);
            Make("Sand",new Color(.54f,.44f,.28f),0,.06f);Make("Moss",new Color(.25f,.34f,.12f),0,.05f);
            Make("PineDark",new Color(.055f,.17f,.095f),0,.06f);Make("PineLight",new Color(.14f,.29f,.14f),0,.08f);
            Make("Stone",new Color(.38f,.39f,.32f),0,.12f);Make("Cedar",new Color(.82f,.65f,.44f),0,.24f,.25f);
            Make("Roof",new Color(.12f,.20f,.18f),.3f,.35f);Make("Ivory",new Color(.89f,.83f,.65f),0,.30f);
            Make("Ink",new Color(.025f,.06f,.055f),.25f,.35f);Make("Panel",new Color(.68f,.57f,.43f),0,.20f,.20f);
            Make("WarmGlass",new Color(.95f,.53f,.15f),0,.55f);
            var warm=Finish("WarmGlass");warm.shader=Shader.Find("Universal Render Pipeline/Lit");warm.SetColor("_EmissionColor",new Color(1,.49f,.13f)*1.5f);warm.EnableKeyword("_EMISSION");
            const string lake=FinishFolder+"/LakeWater.mat";var water=AssetDatabase.LoadAssetAtPath<Material>(lake);if(!water){water=new Material(Resources.Load<Shader>("XRAssembly/MiniatureWater"));AssetDatabase.CreateAsset(water,lake);}water.enableInstancing=true;
            foreach(var name in new[]{"Projector","Fixture"})
            {
                var material=Resources.Load<Material>("XRAssembly/"+name+"PBR");
                if(name=="Projector")
                {
                    foreach(var suffix in new[]{"BaseColor","Mask"})
                    {string file="Assets/JunkyardRocketClub/Resources/XRAssembly/ProjectorRefined_"+suffix+".png";var importer=AssetImporter.GetAtPath(file) as TextureImporter;if(importer==null)throw new InvalidOperationException("Run the Blender enamel bake first.");importer.sRGBTexture=suffix=="BaseColor";importer.maxTextureSize=2048;importer.SaveAndReimport();}
                    material.SetTexture("_BaseMap",Resources.Load<Texture2D>("XRAssembly/ProjectorRefined_BaseColor"));material.SetTexture("_MetallicGlossMap",Resources.Load<Texture2D>("XRAssembly/ProjectorRefined_Mask"));material.EnableKeyword("_METALLICSPECGLOSSMAP");material.SetColor("_BaseColor",Color.white);material.SetTexture("_BumpMap",null);material.DisableKeyword("_NORMALMAP");material.SetFloat("_BumpScale",0);
                }
                else material.SetFloat("_BumpScale",.30f);
                material.SetFloat("_Smoothness",.62f);EditorUtility.SetDirty(material);
            }
            AssetDatabase.SaveAssets();
        }
        static void CreatePolishedPreview(XRAssemblySceneLayout layout,WorkshopAssets assets)
        {
            layout.editPreview=new GameObject("Edit preview · replaced by live catalogue and blueprint");layout.editPreview.transform.SetParent(layout.transform,false);
            var definitions=assets.parts.Where(p=>p.kind==PartKind.Fin).Take(3).ToArray();
            var projection=new Material(Resources.Load<Shader>("Projection"));projection.SetColor("_BaseColor",new Color(.12f,.78f,.85f,.54f));
            for(int i=0;i<definitions.Length;i++)
            {
                var definition=definitions[i];var t=SceneAnchor(layout.editPreview.transform,"Preview · "+definition.title,layout.materialAnchor.position+new Vector3((i-1)*.135f,.112f,0));t.localRotation=Quaternion.Euler(20,0,0);t.gameObject.AddComponent<XRMaterialCard>().SetupPreview(definition);
                var sample=WorkshopArt.PartVisual(definition,t);var bounds=WorkshopArt.VisibleModelBounds(sample);sample.transform.localScale*=.075f/Mathf.Max(bounds.size.x,bounds.size.y,bounds.size.z);bounds=WorkshopArt.VisibleModelBounds(sample);sample.transform.position+=t.TransformPoint(new Vector3(0,.131f,-.012f))-bounds.center;
                foreach(var r in sample.GetComponentsInChildren<Renderer>())r.sharedMaterials=r.sharedMaterials.Select(_=>projection).ToArray();
            }
            var bottle=assets.parts.First(p=>p.kind==PartKind.Bottle&&p.starter);var rocket=WorkshopArt.PartVisual(bottle,layout.editPreview.transform);rocket.name="Blueprint scale preview";
            var b=WorkshopArt.VisibleModelBounds(rocket);rocket.transform.localScale*=.245f/b.size.y;b=WorkshopArt.VisibleModelBounds(rocket);rocket.transform.position+=layout.assemblyAnchor.position-new Vector3(b.center.x,b.min.y,b.center.z);
        }
    }
}
#endif
