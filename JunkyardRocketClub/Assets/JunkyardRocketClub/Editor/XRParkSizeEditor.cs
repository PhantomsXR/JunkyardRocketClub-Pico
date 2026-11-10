#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        const string ParkSizeValidation="JRC.XR.ParkSizeValidation";
        static readonly string ParkSizeOutput=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRStylizedLaunchPark/Scale"));
        [MenuItem("Junkyard Rocket Club/XR 场景/场地调整为 1.8 米（不构建）")]
        static void ResizeLaunchPark()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play before saving arena dimensions.");
            var prefab=PrefabUtility.LoadPrefabContents(StagePrefab);
            try{var prefabLayout=prefab.GetComponent<XRAssemblySceneLayout>();var arena=RepairArenaSlots(prefabLayout);prefabLayout.assemblyDisplayScale=.65f;arena.fieldWidthMetres=1.8f;arena.assemblyEdgeGap=.23f;arena.ApplyDimensions();PrefabUtility.SaveAsPrefabAsset(prefab,StagePrefab);}finally{PrefabUtility.UnloadPrefabContents(prefab);}
            var layout=UnityEngine.Object.FindAnyObjectByType<XRAssemblySceneLayout>();var live=RepairArenaSlots(layout);layout.assemblyDisplayScale=.65f;live.fieldWidthMetres=1.8f;live.assemblyEdgeGap=.23f;live.ApplyDimensions();
            foreach(var item in new UnityEngine.Object[]{layout,live,live.landscapeCenter,layout.GetComponent<XRParkAtmosphere>()}.Concat(live.workstations.Skip(1).Cast<UnityEngine.Object>())){EditorUtility.SetDirty(item);if(PrefabUtility.IsPartOfPrefabInstance(item))PrefabUtility.RecordPrefabInstancePropertyModifications(item);}
            EditorSceneManager.MarkSceneDirty(layout.gameObject.scene);EditorSceneManager.SaveScene(layout.gameObject.scene);AssetDatabase.SaveAssets();
            Directory.CreateDirectory(ParkSizeOutput);Selection.activeGameObject=live.gameObject;
        }
        static XRSharedArenaLayout RepairArenaSlots(XRAssemblySceneLayout layout)
        {
            var arena=layout.GetComponent<XRSharedArenaLayout>();arena.landscapeCenter=layout.diorama.Root;
            if(arena.launchPads==null||arena.launchPads.Length!=4)arena.launchPads=new Transform[4];
            if(arena.workstations==null||arena.workstations.Length!=4)arena.workstations=new Transform[4];
            arena.launchPads[0]=layout.diorama.LaunchPad;arena.workstations[0]=layout.assemblyAnchor;
            var frame=layout.playSpaceAnchor;var group=frame.Cast<Transform>().FirstOrDefault(t=>t.name=="Shared arena workstations");
            if(!group){group=new GameObject("Shared arena workstations").transform;group.SetParent(frame,false);}
            var points=new[]{new Vector3(0,.081f,-.355f),new Vector3(.435f,.081f,0),new Vector3(0,.081f,.355f),new Vector3(-.435f,.081f,0)};
            for(int i=1;i<4;i++)
            {
                string workName="Player "+(i+1)+" · private assembly region";var work=frame.GetComponentsInChildren<Transform>(true).FirstOrDefault(t=>t.name==workName);
                if(!work){work=new GameObject(workName).transform;work.SetParent(group,false);}arena.workstations[i]=work;
                string padName="Fixed miniature launch reference · "+(i+1);var pad=arena.landscapeCenter.GetComponentsInChildren<Transform>(true).FirstOrDefault(t=>t.name==padName);
                if(!pad){pad=new GameObject(padName).transform;pad.SetParent(arena.landscapeCenter,false);pad.localPosition=points[i];}arena.launchPads[i]=pad;
            }
            var atmosphere=layout.GetComponent<XRParkAtmosphere>();if(atmosphere)atmosphere.windSocks=arena.landscapeCenter.GetComponentsInChildren<Transform>(true).Where(t=>t.name.StartsWith("WindSock_")).ToArray();
            return arena;
        }
        static void ValidateParkSize(string id)
        {foreach(var flag in FreePlayValidationFlags)SessionState.SetBool(flag,false);SessionState.SetBool(ParkSizeValidation,true);ValidateDedicatedUI(id);}
        static async Task VerifyParkSize(WorkshopSession s,Action<bool,string> check,Func<string,bool,Task> tap,Func<string,float,float,Task> drag)
        {
            Directory.CreateDirectory(ParkSizeOutput);var table=s.Tabletop;var layout=table.Layout;var arena=layout.GetComponent<XRSharedArenaLayout>();var ui=table.Workspace.UI;
            check(Mathf.Abs(arena.fieldWidthMetres-1.8f)<.001f&&Mathf.Abs(arena.EffectiveWidthMetres-1.512f)<.002f,"Solo landscape uses the smaller one-player footprint with a 1.8 metre four-player upper size");
            check(Mathf.Abs(arena.landscapeCenter.localScale.x-arena.EffectiveWidthMetres/1.18f)<.001f&&arena.landscapeCenter.localScale==Vector3.one*arena.LandscapeScale,"The authored miniature is uniformly scaled, preserving all model proportions");
            check(Vector3.Distance(layout.assemblyAnchor.localPosition,new Vector3(-.04f,.029f,-.05f))<.001f&&layout.playSpaceAnchor.localScale==Vector3.one,"Local assembly stays in its original reach position with a unit-scale placement anchor");
            var centre=layout.playSpaceAnchor.InverseTransformPoint(arena.Center);float gap=centre.z-arena.FieldDepthMetres*.5f-layout.assemblyAnchor.localPosition.z;
            check(Mathf.Abs(gap-.23f)<.001f,"The enlarged near shore retains 23 cm clearance from the local assembly centre");
            check(arena.workstations.Take(arena.PlayerCount).All(w=>w&&w.gameObject.activeInHierarchy),"Only occupied workstations remain active around the arena");
            var atmosphere=layout.GetComponent<XRParkAtmosphere>();check(atmosphere.windSocks.Length==2&&atmosphere.windSocks.All(t=>t)&&atmosphere.Pollen&&atmosphere.Music&&atmosphere.Water,"Scene reload preserves wind props, particles and the layered soundscape after resizing");
            var camera=s.rig.view;var pose=new Pose(camera.transform.position,camera.transform.rotation);var projection=camera.projectionMatrix;var anchor=layout.assemblyAnchor.position;var materialAnchor=layout.materialAnchor.position;float uiScale=ui.Surface.transform.localScale.x;
            var boards=Enumerable.Range(0,4).Select(arena.BoardFor).ToArray();arena.fieldWidthMetres=2f;arena.ApplyDimensions();await Frames(8);
            check(boards.Select((board,i)=>Vector3.Distance(board.position,arena.launchPads[i].position)).All(d=>d<.001f),"Existing flight origins follow every shoreline pad after a live size change");
            check(camera.transform.position==pose.position&&camera.transform.rotation==pose.rotation&&camera.projectionMatrix==projection,"Adjusting arena size never moves or changes the tracked XR camera");
            check(layout.assemblyAnchor.position==anchor&&layout.materialAnchor.position==materialAnchor&&Mathf.Approximately(ui.Surface.transform.localScale.x,uiScale),"Live resizing leaves assembly, material pickup and physical UI size unchanged");
            arena.fieldWidthMetres=1.8f;arena.ApplyDimensions();await Frames(8);
            await tap("dock-materials",false);await Frames(30);await tap("part-B01",false);await tap("material-select",false);var token=table.Spatial.Materials.Tokens.Last();var definition=s.shop.catalog.First(d=>d.id=="B01");var bounds=WorkshopArt.VisibleModelBounds(token.gameObject);
            check(Mathf.Abs(bounds.size.y-definition.height*table.Assembly.Scale)<.035f&&token.Grab.enabled,"Dispensed materials use the configured presentation scale and native grabbing");table.Spatial.Materials.Clear();ui.Controller.CancelSelection();
            s.RestoreDesign(JunkyardRocketClub.Multiplayer.HeightMatchRules.Starter(s.shop.catalog));await Frames(25);check(table.Assembly.Scale<=layout.assemblyDisplayScale&&s.bottle.transform.localScale==Vector3.one,"Assembly fits within the configured display scale while production geometry stays unchanged");
            CaptureFourWorkstations(s);File.Copy(Path.Combine(LaunchParkOutput,"four-player-arrangement.png"),Path.Combine(ParkSizeOutput,"four-player-arrangement.png"),true);
            await tap("primary",false);await Until(()=>s.heightWorkshop.CanAddPower,"Power stage unavailable after arena resize",8);await Frames(25);
            await drag("water-slider",ui.Sliders["water-slider"].value,.36f);await drag("pressure-slider",ui.Sliders["pressure-slider"].value,.60f);check(s.heightWorkshop.PowerReady,"Native near-hand water and pressure adjustment still work at the original reach distance");
            CaptureDedicatedUI(s,"enlarged-arena-and-real-scale-rocket",ParkSizeOutput);
            CaptureParkView(layout,"enlarged-arena",false);File.Copy(Path.Combine(LaunchParkOutput,"enlarged-arena.png"),Path.Combine(ParkSizeOutput,"enlarged-arena.png"),true);
            File.WriteAllText(Path.Combine(ParkSizeOutput,"dimensions.json"),JsonUtility.ToJson(new ParkDimensions{width=arena.fieldWidthMetres,depth=arena.FieldDepthMetres,scale=arena.LandscapeScale,workRadius=arena.WorkCentreRadius,edgeGap=gap},true));
        }
        [Serializable]sealed class ParkDimensions{public float width,depth,scale,workRadius,edgeGap;}
    }
    [CustomEditor(typeof(XRSharedArenaLayout))]
    public sealed class XRSharedArenaInspector:UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            EditorGUI.BeginChangeCheck();DrawDefaultInspector();bool changed=EditorGUI.EndChangeCheck();var arena=(XRSharedArenaLayout)target;
            var layout=arena.GetComponent<XRAssemblySceneLayout>();EditorGUILayout.HelpBox($"{arena.PlayerCount} 人场地 {arena.EffectiveWidthMetres:F2} × {arena.FieldDepthMetres:F2} 米 · 装配显示上限 {layout.assemblyDisplayScale:P0} · 飞行物理维持原尺寸",MessageType.Info);
            if(changed||GUILayout.Button("应用场地尺寸"))
            {
                var nodes=new UnityEngine.Object[]{arena,arena.landscapeCenter}.Concat(arena.workstations.Skip(1).Where(t=>t).Cast<UnityEngine.Object>()).Where(o=>o).ToArray();Undo.RecordObjects(nodes,"调整 XR 场地尺寸");arena.ApplyDimensions();foreach(var node in nodes){EditorUtility.SetDirty(node);if(PrefabUtility.IsPartOfPrefabInstance(node))PrefabUtility.RecordPrefabInstancePropertyModifications(node);}
                if(!Application.isPlaying&&arena.gameObject.scene.IsValid())EditorSceneManager.MarkSceneDirty(arena.gameObject.scene);
            }
        }
    }
}
#endif
