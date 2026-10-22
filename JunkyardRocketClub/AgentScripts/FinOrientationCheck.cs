using System.Linq;
using UnityEditor;
using UnityEngine;
using JunkyardRocketClub;
using System;
using System.IO;
using System.Collections.Generic;
using System.Threading.Tasks;

public static class FinOrientationCheck
{
    public static async Task<string> Run()
    {
        if(!Application.isPlaying)throw new Exception("Start Editor Play Mode.");
        var s=UnityEngine.Object.FindAnyObjectByType<WorkshopSession>();var original=s.progress;
        var checks=new List<string>();int frame=Time.frameCount;
        void Check(bool ok,string message){if(!ok)throw new Exception(message);checks.Add(message);}
        Vector3[] Points(WorkshopPart p)=>p.Visual.GetComponentsInChildren<MeshFilter>().SelectMany(f=>f.sharedMesh.vertices.Select(v=>p.transform.InverseTransformPoint(f.transform.TransformPoint(v)))).ToArray();
        string directory="Builds/Validation/FinOrientation";Directory.CreateDirectory(directory);
        try
        {
            s.progress=new ClubProgress(Path.GetFullPath(directory+"/isolated-save.json"));s.progress.data.goals=8;s.progress.data.coins=10000;
            foreach(var d in s.shop.catalog)s.progress.data.owned.Add(d.id);
            s.ClearAssembly();s.phase=SessionPhase.Build;
            WorkshopPart Add(RocketPartDefinition d){var p=WorkshopPart.Spawn(d,s,new Vector3(-.5f,1.3f,0));Check(s.TryInstall(p,true),"Installed "+d.id);return p;}
            Add(s.shop.catalog.First(d=>d.id.StartsWith("01")));Add(s.shop.catalog.First(d=>d.id.StartsWith("03")));Add(s.shop.catalog.First(d=>d.id.StartsWith("06")));
            WorkshopPart selected=null;
            foreach(var d in s.shop.catalog.Where(d=>d.kind==PartKind.Fin))
            {
                var p=Add(d);if(!selected)selected=p;var points=Points(p);float min=points.Min(v=>v.x),max=points.Max(v=>v.x);
                var root=points.Where(v=>v.x<min+.001f).ToArray();var tip=points.Where(v=>v.x>max-.001f).ToArray();
                float height=points.Max(v=>v.y)-points.Min(v=>v.y);
                Check(root.Max(v=>v.y)-root.Min(v=>v.y)>height*.9f,d.id+": long attachment edge faces bottle");
                Check(root.Max(v=>v.y)>tip.Max(v=>v.y)+height*.5f,d.id+": leading edge sweeps downward toward outer tip");
                Check(Vector3.Dot(p.assemblyRotation*Vector3.right,new Vector3(p.assemblyPosition.x,0,p.assemblyPosition.z).normalized)>.999f,d.id+": span points radially outward");
                var box=p.GetComponent<BoxCollider>();Check(points.All(v=>Mathf.Abs(v.x-box.center.x)<=box.size.x*.5f+.001f&&Mathf.Abs(v.y-box.center.y)<=box.size.y*.5f+.001f&&Mathf.Abs(v.z-box.center.z)<=box.size.z*.5f+.001f),d.id+": corrected visual remains inside grab collider");
            }
            s.GetComponent<WorkshopMobileController>().SetView(PhoneView.Workbench,true);await Task.Delay(800);
            ScreenCapture.CaptureScreenshot(directory+"/assembled.png");await Task.Delay(300);
            s.inspection.Open();await Task.Delay(800);s.inspection.Select(selected);await Task.Delay(500);
            Check(s.inspection.Panel.LayoutClear,"Corrected fin inspector fits clear of scene geometry");
            ScreenCapture.CaptureScreenshot(directory+"/exploded-selected.png");await Task.Delay(300);
            Check(Time.frameCount-frame>20,"Editor player loop advanced during verification");
            string json=JsonUtility.ToJson(new Report{passed=true,checks=checks.ToArray(),frames=Time.frameCount-frame},true);File.WriteAllText(directory+"/orientation.json",json);return json;
        }
        finally{s.inspection.Close(true);s.progress=original;}
    }
    [Serializable] public class Report{public bool passed;public int frames;public string[] checks;}
    public static object Inspect()
    {
        return AssetDatabase.FindAssets("t:RocketPartDefinition",new[]{"Assets/JunkyardRocketClub/Data/Parts"})
            .Select(g=>AssetDatabase.LoadAssetAtPath<RocketPartDefinition>(AssetDatabase.GUIDToAssetPath(g)))
            .Where(d=>d.kind==PartKind.Fin).Select(d=>new {
                id=d.id,
                geometry=d.visualPrefab.GetComponentsInChildren<MeshFilter>().Select(f=>new {
                    name=f.name,
                    points=f.sharedMesh.vertices.Select(v=>d.visualPrefab.transform.InverseTransformPoint(f.transform.TransformPoint(v)))
                        .Select(v=>new Vector3(Mathf.Round(v.x*1000),Mathf.Round(v.y*1000),Mathf.Round(v.z*1000)))
                        .Distinct().Select(v=>v.ToString("F0")).ToArray()
                }).ToArray()
            }).ToArray();
    }
}
