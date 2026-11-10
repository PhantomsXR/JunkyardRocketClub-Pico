#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        static void PreparePressureSlider()
        {
            const string folder="Assets/JunkyardRocketClub/Resources/XRAssembly/";
            AssetDatabase.ImportAsset(folder+"PressureSlider.fbx",ImportAssetOptions.ForceSynchronousImport);
            var model=AssetDatabase.LoadAssetAtPath<GameObject>(folder+"PressureSlider.fbx");if(!model)throw new Exception("Pressure slider model is missing");
            var root=new GameObject("Mechanical pressure slider · native XRI");
            try
            {
                var visual=(GameObject)PrefabUtility.InstantiatePrefab(model);visual.transform.SetParent(root.transform,false);PrefabUtility.UnpackPrefabInstance(visual,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);
                // FBX stores metres; Unity's file scale is applied by the model root.
                foreach(var r in visual.GetComponentsInChildren<Renderer>(true))r.sharedMaterials=r.sharedMaterials.Select(source=>
                {
                    string key=source.name;string path=folder+"Finishes/Slider_"+key+".mat";var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
                    if(!mat){mat=new Material(Shader.Find("Universal Render Pipeline/Lit")){name="Slider_"+key};AssetDatabase.CreateAsset(mat,path);}
                    Color c=key.Contains("Ceramic")?new Color(.78f,.80f,.72f):key.Contains("Steel")?new Color(.42f,.49f,.49f):key.Contains("Copper")?new Color(.78f,.27f,.10f):key.Contains("Etched")?new Color(.61f,.68f,.65f):key.Contains("Rubber")?new Color(.025f,.045f,.047f):new Color(.055f,.10f,.11f);
                    mat.SetColor("_BaseColor",c);mat.SetFloat("_Metallic",key.Contains("Steel")?.9f:key.Contains("Graphite")?.65f:key.Contains("Copper")?.35f:0);mat.SetFloat("_Smoothness",key.Contains("Rubber")?.25f:.55f);EditorUtility.SetDirty(mat);return mat;
                }).ToArray();
                var carriage=visual.GetComponentsInChildren<Transform>(true).First(t=>t.name=="Carriage");
                // Decouple the interaction frame from the FBX axis conversion transform.
                var thumb=new GameObject("Pinch carriage");thumb.transform.SetParent(root.transform,false);thumb.transform.localPosition=new Vector3(0,.14f,0);carriage.SetParent(thumb.transform,true);
                var b=new Bounds(thumb.transform.position,Vector3.zero);foreach(var r in carriage.GetComponentsInChildren<Renderer>())b.Encapsulate(r.bounds);
                var box=thumb.AddComponent<BoxCollider>();box.center=thumb.transform.InverseTransformPoint(b.center);box.size=new Vector3(Mathf.Max(.105f,b.size.x),Mathf.Max(.064f,b.size.y),Mathf.Max(.055f,b.size.z));
                var body=thumb.AddComponent<Rigidbody>();body.isKinematic=true;body.useGravity=false;
                var grab=thumb.AddComponent<XRGrabInteractable>();grab.trackPosition=false;grab.trackRotation=false;grab.throwOnDetach=false;
                var control=thumb.AddComponent<XRSpatialControl>();control.Axis=Vector3.up;control.Travel=.20f;control.Step=1;
                root.AddComponent<XRPressureSlider>().control=control;
                PrefabUtility.SaveAsPrefabAsset(root,folder+"PressureSliderNative.prefab");
            }
            finally{UnityEngine.Object.DestroyImmediate(root);}
        }
    }
}
#endif
