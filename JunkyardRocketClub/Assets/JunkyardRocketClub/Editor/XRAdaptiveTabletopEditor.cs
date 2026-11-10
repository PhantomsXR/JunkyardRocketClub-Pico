#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        static void PrepareMeadowAssets()
        {
            var ground=ParkMaterial("Meadow",new Color(.43f,.59f,.39f),Shader.Find("JRC/XR/Meadow Surface"));ground.SetFloat("_Feather",0);ground.SetFloat("_ZWrite",1);ground.renderQueue=2010;
            var edge=ParkMaterial("MeadowFeather",new Color(.43f,.59f,.39f),Shader.Find("JRC/XR/Meadow Surface"));edge.SetFloat("_Feather",1);edge.SetFloat("_ZWrite",0);edge.renderQueue=2990;
            var grass=AssetDatabase.LoadAssetAtPath<Material>(ParkFolder+"/Materials/InteractiveMeadow.mat");
            if(!grass){grass=new Material(Shader.Find("JRC/XR/Interactive Meadow")){name="Interactive meadow · wind and hand bending"};grass.enableInstancing=true;AssetDatabase.CreateAsset(grass,ParkFolder+"/Materials/InteractiveMeadow.mat");}
            DirectoryForMeadow();
            SaveMeadowMesh(XRMeadowField.BuildBlades(),"InteractiveMeadow");SaveMeadowMesh(XRMeadowField.BuildApron(),"MeadowFeather");
        }
        static void DirectoryForMeadow(){if(!AssetDatabase.IsValidFolder(ParkFolder+"/Meshes"))AssetDatabase.CreateFolder(ParkFolder,"Meshes");}
        static void SaveMeadowMesh(Mesh generated,string name)
        {
            string path=ParkFolder+"/Meshes/"+name+".asset";var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(!mesh)AssetDatabase.CreateAsset(generated,path);else{EditorUtility.CopySerialized(generated,mesh);EditorUtility.SetDirty(mesh);Object.DestroyImmediate(generated);}
        }
        static void ConfigureMeadow(XRAssemblySceneLayout layout)
        {
            var meadow=layout.GetComponent<XRMeadowField>();if(!meadow)meadow=layout.gameObject.AddComponent<XRMeadowField>();
            MeshRenderer Mesh(string name,string asset,Material material)
            {
                var go=new GameObject(name);go.layer=2;go.transform.SetParent(layout.diorama.Root,false);go.AddComponent<MeshFilter>().sharedMesh=AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>(ParkFolder+"/Meshes/"+asset+".asset");
                var renderer=go.AddComponent<MeshRenderer>();renderer.sharedMaterial=material;renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;return renderer;
            }
            meadow.grassMaterial=AssetDatabase.LoadAssetAtPath<Material>(ParkFolder+"/Materials/InteractiveMeadow.mat");meadow.edgeMaterial=AssetDatabase.LoadAssetAtPath<Material>(ParkFolder+"/Materials/MeadowFeather.mat");
            meadow.grassRenderer=Mesh("Rooted grass · GPU wind and contact", "InteractiveMeadow",meadow.grassMaterial);meadow.edgeRenderer=Mesh("Meadow apron · feather into real tabletop","MeadowFeather",meadow.edgeMaterial);
        }
        static void ConfigureAdaptivePads(XRAssemblySceneLayout layout)
        {
            var arena=layout.GetComponent<XRSharedArenaLayout>();arena.padVisuals=new Transform[4];var source=AssetDatabase.LoadAssetAtPath<GameObject>(ParkFolder+"/PadModule.fbx");
            for(int i=0;i<4;i++)
            {
                var holder=new GameObject("Participant "+(i+1)+" · roster-controlled launch pad").transform;holder.SetParent(arena.landscapeCenter,false);holder.gameObject.layer=2;
                var model=(GameObject)PrefabUtility.InstantiatePrefab(source);model.transform.SetParent(holder,false);model.transform.localRotation=Quaternion.Euler(0,180,0);
                foreach(var renderer in model.GetComponentsInChildren<MeshRenderer>())
                {
                    renderer.gameObject.layer=2;string role=renderer.name.Replace("Pad · ","");var material=AssetDatabase.LoadAssetAtPath<Material>(ParkFolder+"/Materials/"+role+".mat");
                    if(!material)throw new System.InvalidOperationException("Missing pad finish "+role);renderer.sharedMaterials=Enumerable.Repeat(material,renderer.sharedMaterials.Length).ToArray();
                    var properties=new MaterialPropertyBlock();properties.SetFloat("_OcclusionStrength",0);renderer.SetPropertyBlock(properties);
                }
                var labelObject=new GameObject("Participant number");labelObject.layer=2;labelObject.transform.SetParent(holder,false);var label=labelObject.AddComponent<TMPro.TextMeshPro>();
                label.font=AssetDatabase.LoadAssetAtPath<TMPro.TMP_FontAsset>("Assets/JunkyardRocketClub/Art/Fonts/ClubUIChinese.asset");label.text=(i+1).ToString();label.fontSize=1;label.color=new Color(.13f,.24f,.26f);label.alignment=TMPro.TextAlignmentOptions.Center;label.textWrappingMode=TMPro.TextWrappingModes.NoWrap;
                label.rectTransform.sizeDelta=Vector2.one;label.ForceMeshUpdate(true,true);label.fontSize=.027f/Mathf.Max(.001f,label.GetRenderedValues().y);label.rectTransform.sizeDelta=new Vector2(.10f,.08f);label.transform.localPosition=new Vector3(0,.087f,0);label.transform.localRotation=Quaternion.Euler(90,0,0);
                arena.padVisuals[i]=holder;
            }
        }
        static void RecordGeneratedReferences(XRAssemblySceneLayout layout)
        {
            foreach(var component in layout.GetComponentsInChildren<Component>(true))if(component)
            {EditorUtility.SetDirty(component);if(PrefabUtility.IsPartOfPrefabInstance(component))PrefabUtility.RecordPrefabInstancePropertyModifications(component);}
        }
        static void RepairAdaptiveReferences()
        {
            if(Application.isPlaying)throw new System.InvalidOperationException("Stop Play before repairing serialized scene references.");
            var layout=Object.FindAnyObjectByType<XRAssemblySceneLayout>();var arena=RepairArenaSlots(layout);var root=layout.diorama.Root;
            var children=root.GetComponentsInChildren<Transform>(true);arena.padVisuals=new Transform[4];
            for(int i=0;i<4;i++)arena.padVisuals[i]=children.First(t=>t.name=="Participant "+(i+1)+" · roster-controlled launch pad");
            var meadow=layout.GetComponent<XRMeadowField>();meadow.grassRenderer=children.First(t=>t.name=="Rooted grass · GPU wind and contact").GetComponent<MeshRenderer>();meadow.edgeRenderer=children.First(t=>t.name=="Meadow apron · feather into real tabletop").GetComponent<MeshRenderer>();
            arena.previewPlayers=1;arena.SetParticipants(new[]{1});arena.ApplyDimensions();RecordGeneratedReferences(layout);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(layout.gameObject.scene);UnityEditor.SceneManagement.EditorSceneManager.SaveScene(layout.gameObject.scene);AssetDatabase.SaveAssets();
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene(AssemblyScene);
            var restored=Object.FindAnyObjectByType<XRSharedArenaLayout>();var restoredMeadow=restored.GetComponent<XRMeadowField>();
            if(restored.launchPads.Any(p=>!p)||restored.padVisuals.Any(p=>!p)||!restoredMeadow.grassRenderer||!restoredMeadow.edgeRenderer)throw new System.InvalidOperationException("Generated references did not survive a scene reload.");
        }
        [MenuItem("Junkyard Rocket Club/XR 场景/预览人数/1 人") ]static void PreviewOne()=>PreviewRoster(1);
        [MenuItem("Junkyard Rocket Club/XR 场景/预览人数/2 人") ]static void PreviewTwo()=>PreviewRoster(2);
        [MenuItem("Junkyard Rocket Club/XR 场景/预览人数/3 人") ]static void PreviewThree()=>PreviewRoster(3);
        [MenuItem("Junkyard Rocket Club/XR 场景/预览人数/4 人") ]static void PreviewFour()=>PreviewRoster(4);
        static void PreviewRoster(int count)
        {var arena=Object.FindAnyObjectByType<XRSharedArenaLayout>();if(!arena)return;arena.previewPlayers=count;arena.SetParticipants(Enumerable.Range(1,count).ToArray());Selection.activeGameObject=arena.gameObject;SceneView.RepaintAll();}
    }
}
#endif
