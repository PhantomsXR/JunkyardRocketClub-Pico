#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        const string AdaptiveValidation="JRC.XR.AdaptiveTabletopValidation";
        static readonly string AdaptiveOutput=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRAdaptiveTabletop/UnityValidation"));
        [MenuItem("Junkyard Rocket Club/XR Hologram/Validate adaptive tabletop and interactive grass (no build)")]
        public static void ValidateAdaptiveTabletop()=>ValidateAdaptiveTabletop("menu");
        static void ValidateAdaptiveTabletop(string id){ValidateInteractionFixes(id);SessionState.SetBool(AdaptiveValidation,true);}
        static async Task VerifyAdaptiveBefore(WorkshopSession s,Action<bool,string> check,Action<Vector3> move,Action away)
        {
            if(!SessionState.GetBool(AdaptiveValidation,false))return;Directory.CreateDirectory(AdaptiveOutput);
            var table=s.Tabletop;var layout=table.Layout;var arena=layout.GetComponent<XRSharedArenaLayout>();var ui=table.Workspace.UI;
            check(arena.PlayerCount==1&&arena.padVisuals.Count(p=>p&&p.gameObject.activeInHierarchy)==1,"Solo boot contains exactly one visible launch platform rather than four empty seats");
            var boot=UnityEngine.Object.FindAnyObjectByType<WorkshopBoot>();var entrance=boot.SceneEntrance;
            var reference=layout.playSpaceAnchor.TransformPoint(layout.PlacementReferenceLocal);
            check(entrance.Placed&&Vector3.Distance(reference,entrance.SurfacePlacement.position)<.002f,"After the same three-second palm hold, the near UI row aligns with the palm and the landscape extends forward");
            var synthetic=new Pose(new Vector3(.3f,.8f,-.2f),Quaternion.Euler(0,63,0));var resolved=layout.ResolvePalmPlacement(synthetic);
            check(Vector3.Distance(resolved.position+resolved.rotation*layout.PlacementReferenceLocal,synthetic.position)<.0001f,"Palm alignment uses the content's local axes correctly at a rotated table heading");
            var camera=s.rig.view;var pose=new Pose(camera.transform.position,camera.transform.rotation);var anchor=layout.assemblyAnchor.position;
            // A temporary tabletop reference is used for review renders only; it is never saved into the MR scene.
            var tabletop=GameObject.CreatePrimitive(PrimitiveType.Plane);tabletop.name="Validation-only real-table reference";tabletop.layer=2;UnityEngine.Object.DestroyImmediate(tabletop.GetComponent<Collider>());
            var material=new Material(Shader.Find("Universal Render Pipeline/Lit"));material.color=new Color(.63f,.55f,.43f);tabletop.GetComponent<Renderer>().sharedMaterial=material;
            tabletop.transform.SetPositionAndRotation(layout.playSpaceAnchor.position-Vector3.up*.0005f,layout.playSpaceAnchor.rotation);tabletop.transform.localScale=Vector3.one*.5f;
            try
            {
                float lastWidth=0;
                for(int n=1;n<=4;n++)
                {
                    arena.SetParticipants(Enumerable.Range(1,n).ToArray());await Frames(5);
                    check(arena.PlayerCount==n&&arena.padVisuals.Count(p=>p.gameObject.activeInHierarchy)==n&&arena.launchPads.Count(p=>p.gameObject.activeInHierarchy)==n,n+" participant layout has exactly "+n+" visible pads and launch references");
                    var padText=arena.padVisuals[0].GetComponentInChildren<TMPro.TMP_Text>();padText.ForceMeshUpdate(true,true);
                    File.WriteAllText(Path.Combine(AdaptiveOutput,"pad-label-diagnostics.json"),"{\"fontSize\":"+padText.fontSize+",\"height\":"+padText.GetRenderedValues().y+",\"characters\":"+padText.textInfo.characterCount+",\"worldY\":"+padText.transform.position.y+"}");
                    check(arena.EffectiveWidthMetres>=lastWidth&&layout.assemblyAnchor.position==anchor&&camera.transform.position==pose.position&&camera.transform.rotation==pose.rotation,"Layout "+n+" adapts the shared landscape without moving the player, assembly anchor or UI reach");lastWidth=arena.EffectiveWidthMetres;
                    if(n==2)check(Vector3.Dot((arena.launchPads[0].position-arena.Center).normalized,(arena.launchPads[1].position-arena.Center).normalized)<-.90f,"Two players sit opposite one another");
                    if(n==3)check(arena.launchPads[1].localPosition.x>0&&arena.launchPads[2].localPosition.x<0&&Mathf.Abs(arena.launchPads[1].localPosition.z)<.001f,"Three players form a U with an open rear shore");
                    CaptureParkView(layout,"participants-"+n,false);File.Copy(Path.Combine(LaunchParkOutput,"participants-"+n+".png"),Path.Combine(AdaptiveOutput,"participants-"+n+".png"),true);
                }
                arena.SetParticipants(new[]{2,4},4);await Frames(3);
                check(arena.SlotForSeat(4)==0&&arena.SlotForSeat(2)==1&&arena.SlotForSeat(1)==-1&&arena.SeatId(0)==4,"Sparse room seats retain identity while the local player remains the near seat");
            }
            finally{arena.SetParticipants(new[]{1});UnityEngine.Object.DestroyImmediate(tabletop);UnityEngine.Object.DestroyImmediate(material);}
            var meadow=layout.GetComponent<XRMeadowField>();
            check(meadow&&meadow.grassRenderer&&meadow.edgeRenderer&&!layout.diorama.Root.GetComponentsInChildren<Collider>(true).Any(),"Interactive meadow and tabletop apron add no colliders that can capture hands");
            foreach(var shaderName in new[]{"JRC/XR/Interactive Meadow","JRC/XR/Meadow Surface"})
            {var shader=Shader.Find(shaderName);check(shader&&shader.isSupported&&!ShaderUtil.ShaderHasError(shader),"Shader compiles on the Editor graphics backend: "+shaderName);}
            var edgeMesh=meadow.edgeRenderer.GetComponent<MeshFilter>().sharedMesh;var colors=edgeMesh.colors;var points=edgeMesh.vertices;
            check(points.Min(p=>p.y)<.001f&&points.Max(p=>p.y)>.027f&&colors.Min(c=>c.a)==0&&colors.Max(c=>c.a)==1,"Apron slopes down to tabletop height and fades continuously to zero alpha without a vertical island wall");
            check(!layout.diorama.Root.GetComponentsInChildren<MeshRenderer>().Any(r=>r.name=="Park · Soil"||r.name=="Park · Clay"),"The old extruded soil/plinth meshes are absent");
            var roots=new List<Vector4>();meadow.grassRenderer.GetComponent<MeshFilter>().sharedMesh.GetUVs(1,roots);
            var selected=roots.First(p=>p.x<-.44f&&Mathf.Abs(p.z)<.15f);var root=meadow.grassRenderer.transform.TransformPoint(new Vector3(selected.x,selected.y,selected.z));
            move(root+Vector3.up*.02f);await Frames(12);var block=new MaterialPropertyBlock();meadow.grassRenderer.GetPropertyBlock(block);
            check(meadow.ActiveInteractions>0&&block.GetVectorArray("_GrassContacts")[0].w>.04f,"Real tracked native fingertip positions drive the meadow contact uniforms");away();await Frames(12);
            VerifyMeadowPixels(meadow,root,check);
            await VerifyVendorMeadow(table,meadow,root,check);
            check(ui.Surface.GetComponentsInChildren<Canvas>(true).Where(c=>!c.GetComponent<XRHeadFollowPanel>()).All(c=>Mathf.Abs(Vector3.Dot(c.transform.forward,layout.playSpaceAnchor.up))>.999f),"Every working UI canvas is horizontal to the table; the results modal has its explicit head-following exception");
            var avatarObject=UnityEngine.Object.Instantiate(table.AvatarPrefab);var avatar=avatarObject.GetComponent<XRTabletopAvatar>();avatar.Identity("XR 玩家",XRSharedArenaLayout.SeatColors[0]);avatar.SetUserLabel("fixture123",s.rig.view.transform);avatar.Apply(new XRTabletopPose{headTracked=true,head=Vector3.up*1.65f});await Frames(3);
            check(avatar.nameTag&&Vector3.Distance(avatar.nameTag.transform.position,avatar.head.position+Vector3.up*.29f)<.001f&&avatar.nameTag.text.Contains("FIXTURE1"),"Remote player IDs follow the tracked head above the avatar");UnityEngine.Object.DestroyImmediate(avatarObject);
            s.Notify("提示沿底部圆环显示，材料和菜单不会遮住它");ui.RefreshNow();Canvas.ForceUpdateCanvases();await Frames(3);
            var text=ui.Turntable.transform.parent.GetComponentsInChildren<TMPro.TMP_Text>(true).First(t=>t.name=="notice");text.ForceMeshUpdate();bool inside=true;
            for(int i=0;i<text.textInfo.characterCount;i++)
            {var c=text.textInfo.characterInfo[i];if(!c.isVisible)continue;for(int j=0;j<4;j++){var v=text.textInfo.meshInfo[c.materialReferenceIndex].vertices[c.vertexIndex+j];inside&=v.magnitude>208&&v.magnitude<264;}}
            check(inside&&text.GetComponent<XRRingNotice>()&&!text.raycastTarget,"Notice glyphs stay inside the rotation annulus and cannot cover menu/material targets or block a drag");
            CaptureDedicatedUI(s,"ring-notice-and-horizontal-ui",AdaptiveOutput);await Frames(5);
        }
        static void VerifyMeadowPixels(XRMeadowField meadow,Vector3 point,Action<bool,string> check)
        {
            var clone=new GameObject("Isolated meadow shader verification");clone.layer=31;clone.transform.SetPositionAndRotation(meadow.grassRenderer.transform.position,meadow.grassRenderer.transform.rotation);clone.transform.localScale=meadow.grassRenderer.transform.lossyScale;
            clone.AddComponent<MeshFilter>().sharedMesh=meadow.grassRenderer.GetComponent<MeshFilter>().sharedMesh;var renderer=clone.AddComponent<MeshRenderer>();renderer.sharedMaterial=meadow.grassMaterial;renderer.shadowCastingMode=ShadowCastingMode.Off;
            var go=new GameObject("Isolated meadow verification camera");var camera=go.AddComponent<Camera>();camera.enabled=false;camera.orthographic=true;camera.orthographicSize=.07f;camera.nearClipPlane=.005f;camera.farClipPlane=5;camera.cullingMask=1<<31;camera.stereoTargetEye=StereoTargetEyeMask.None;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.30f,.38f,.30f);
            camera.GetUniversalAdditionalCameraData().allowXRRendering=false;camera.GetUniversalAdditionalCameraData().renderPostProcessing=false;
            var delta=new Vector3(0,.10f,-.10f);camera.transform.SetPositionAndRotation(point+delta,Quaternion.LookRotation(-delta));
            var target=new RenderTexture(320,320,24);camera.targetTexture=target;var previous=RenderTexture.active;var properties=new MaterialPropertyBlock();var contacts=new Vector4[4];
            Color32[] Render(string name,float time,bool contact)
            {
                properties.SetFloat("_GrassTime",time);properties.SetFloat("_MotionScale",1);properties.SetFloat("_WindStrength",.014f);
                contacts[0]=contact?new Vector4(point.x,point.y+.015f,point.z,.085f):Vector4.zero;properties.SetVectorArray("_GrassContacts",contacts);properties.SetVectorArray("_GrassPads",new Vector4[4]);renderer.SetPropertyBlock(properties);
                camera.Render();RenderTexture.active=target;var image=new Texture2D(320,320,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,320,320),0,0);image.Apply();var pixels=image.GetPixels32();File.WriteAllBytes(Path.Combine(AdaptiveOutput,name+".png"),image.EncodeToPNG());UnityEngine.Object.DestroyImmediate(image);return pixels;
            }
            int Difference(Color32[] a,Color32[] b)=>a.Zip(b,(x,y)=>Mathf.Abs(x.r-y.r)+Mathf.Abs(x.g-y.g)+Mathf.Abs(x.b-y.b)>15?1:0).Sum();
            try
            {
                var neutral=Render("grass-neutral",0,false);var wind=Render("grass-wind",1.8f,false);var touch=Render("grass-contact",0,true);
                check(Difference(neutral,wind)>20,"GPU-rendered grass actually changes with wind time, not just a CPU property value");
                check(Difference(neutral,touch)>20,"GPU-rendered blades visibly bend under the contact field with wind time held fixed");
            }
            finally{RenderTexture.active=previous;target.Release();UnityEngine.Object.DestroyImmediate(target);UnityEngine.Object.DestroyImmediate(go);UnityEngine.Object.DestroyImmediate(clone);}
        }
        static void VerifyAdaptiveAssembly(WorkshopSession s,Action<bool,string> check)
        {
            if(!SessionState.GetBool(AdaptiveValidation,false))return;var table=s.Tabletop;float radius=0;var anchor=table.Layout.assemblyAnchor.position;
            foreach(var mesh in table.Assembly.DisplayRoot.GetComponentsInChildren<MeshFilter>())
            {
                if(!mesh.sharedMesh||mesh.GetComponentInParent<TMPro.TMP_Text>())continue;var bounds=mesh.sharedMesh.bounds;
                for(int x=-1;x<=1;x+=2)for(int y=-1;y<=1;y+=2)for(int z=-1;z<=1;z+=2)
                {var p=mesh.transform.TransformPoint(bounds.center+Vector3.Scale(bounds.extents,new Vector3(x,y,z)))-anchor;radius=Mathf.Max(radius,new Vector2(p.x,p.z).magnitude);}
            }
            check(Mathf.Abs(table.Assembly.Scale-table.Layout.assemblyDisplayScale)<.00001f,"The assembled bottle, nozzle and wide fins retain the authored fixed scale without fitting to the turntable");
            CaptureDedicatedUI(s,"rocket-fixed-assembly-scale",AdaptiveOutput);
        }
    }
}
#endif
