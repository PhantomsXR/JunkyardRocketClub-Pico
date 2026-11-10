#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        static async Task VerifyAvatarScenePolish(WorkshopSession s,XRToolkitWorkshopUI ui,Action<bool,string> check)
        {
            var output=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRAvatarScenePolish"));Directory.CreateDirectory(output);File.WriteAllText(Path.Combine(output,"hand-geometry.txt"),"");
            var table=s.Tabletop;var scene=table.SceneTransition;var room=table.FreeRoom;bool reduced=s.progress.data.uiReduceMotion;
            XRAvatarTabletopPreview preview=null;XRAvatarBuilderPreview portrait=null;string design=JsonUtility.ToJson(s.CaptureDesign());
            bool Straight(XRSidekickAvatarRig rig)
            {
                bool Arm(Transform upper,Transform lower,Transform wrist)
                {var a=(lower.position-upper.position).normalized;var b=(wrist.position-lower.position).normalized;return Mathf.Abs(Vector3.Dot(a,rig.model.right))>.999f&&Vector3.Dot(a,b)>.999f;}
                return Arm(rig.leftUpper,rig.leftLower,rig.leftWrist)&&Arm(rig.rightUpper,rig.rightLower,rig.rightWrist);
            }
            bool Fingers(XRSidekickAvatarRig actual,XRSidekickAvatarRig original)=>actual.leftDigits.Select((bone,i)=>Quaternion.Angle(bone.localRotation,original.leftDigits[i].localRotation)).Concat(actual.rightDigits.Select((bone,i)=>Quaternion.Angle(bone.localRotation,original.rightDigits[i].localRotation))).All(angle=>angle<.05f);
            bool HandMeshBounded(SkinnedMeshRenderer skin,Transform wrist,float limit)
            {
                var mesh=skin.sharedMesh;var points=mesh.vertices;var weights=mesh.boneWeights;var matrices=skin.bones.Select((bone,i)=>bone.localToWorldMatrix*mesh.bindposes[i]).ToArray();var distances=new float[points.Length];
                for(int i=0;i<points.Length;i++)
                {
                    var w=weights[i];var p=matrices[w.boneIndex0].MultiplyPoint3x4(points[i])*w.weight0+matrices[w.boneIndex1].MultiplyPoint3x4(points[i])*w.weight1+matrices[w.boneIndex2].MultiplyPoint3x4(points[i])*w.weight2+matrices[w.boneIndex3].MultiplyPoint3x4(points[i])*w.weight3;
                    distances[i]=Vector3.Distance(p,wrist.position);
                }
                File.AppendAllText(Path.Combine(output,"hand-geometry.txt"),skin.name+" cpuMin="+distances.Min()+" cpuMax="+distances.Max()+" limit="+limit+" scale="+skin.transform.lossyScale+" wrist="+wrist.position+"\n");
                return distances.Length>0&&distances.All(d=>float.IsFinite(d)&&d<limit);
            }
            try
            {
                ui.ClosePopover();s.progress.data.uiReduceMotion=false;
                await Until(()=>scene&&!scene.Running&&scene.Visibility==1,"Initial tabletop scene did not complete its entrance",5);
                check(Vector3.Distance(scene.SceneRoot.localScale,scene.RestScale)<.0001f,"Initial scene appearance restores its exact authored final scale");
                ui.OpenAvatarBuilder();preview=ui.AvatarStage;await Frames(20);
                check(ui.AvatarEditing&&preview&&ui.Popup==null,"The actual tabletop appearance editor owns the isolated T-pose preview");
                foreach(var entry in XRAvatarCatalog.Active.entries.Where(e=>e.prefab))
                {
                    preview.Preview(null,entry.id);var avatar=preview.Avatar;var rig=avatar.skeleton;var original=entry.prefab.GetComponent<XRTabletopAvatar>().skeleton;
                    check(Straight(rig)&&Fingers(rig,original),"Preset configuration uses horizontal arms and authored relaxed wrist/finger bind rotations: "+entry.id);
                    check(!avatar.enabled&&avatar.HeadVisibility==1&&rig.Skins.All(skin=>skin.enabled)&&avatar.GetComponentsInChildren<Collider>(true).All(c=>!c.enabled),"Configuration preview is visible without live IK or interaction targets: "+entry.id);
                }
                var recipe=new XRAvatarRecipe{head="h02",hair="hair04",beard="beard02",outfit="knight",gloves="flight"};preview.Preview(recipe,null);await Frames(25);
                var custom=preview.Avatar;var source=XRAvatarCatalog.Active.Resolve("crew").prefab.GetComponent<XRTabletopAvatar>().skeleton;
                check(Straight(custom.skeleton)&&Fingers(custom.skeleton,source)&&custom.Assembly.Recipe.Key==recipe.Key,"Modular head/outfit/glove replacement retains the same natural T pose and authored finger rotations");
                float limit=.35f*Mathf.Abs(custom.transform.lossyScale.x);
                check(HandMeshBounded(custom.skeleton.leftHandSkin,custom.skeleton.leftWrist,limit)&&HandMeshBounded(custom.skeleton.rightHandSkin,custom.skeleton.rightWrist,limit),"Actual skinned glove vertices stay finite and close to the wrists, with no stretched finger geometry");
                preview.Rotate(45);check(Straight(custom.skeleton)&&Vector3.Distance(custom.skeleton.leftWrist.position,custom.leftHand.position)<.001f,"Rotating a preview preserves arm proportions and wrist alignment");preview.Rotate(-45);
                await CapturePresentationFx(s,"01-natural-t-pose",table.Layout.assemblyAnchor.position+Vector3.up*.13f,output);
                await Task.Delay(1100);check(custom.skeleton.Skins.All(skin=>skin.enabled)&&Straight(custom.skeleton),"Static editing stays visible and untwisted after the network pose freshness interval expires");
                portrait=new GameObject("Offscreen configuration review").AddComponent<XRAvatarBuilderPreview>();portrait.Setup();portrait.Render(recipe);
                check(Straight(portrait.Avatar.skeleton)&&Fingers(portrait.Avatar.skeleton,source),"The existing offscreen portrait uses the same non-IK configuration pose");
                UnityEngine.Object.Destroy(portrait.gameObject);portrait=null;ui.EndAvatarEditing();preview=null;await Frames(25);
                var anchor=table.Layout.assemblyAnchor.position;var materials=table.Layout.materialAnchor.position;float scale=table.Assembly.Scale;var rest=scene.RestScale;
                check(room.Choose(true)&&scene.Running&&scene.SceneRoot.gameObject.activeSelf,"Switching to Free MR begins an exit while the decorative scene remains visible");await Frames(3);
                check(scene.Visibility>0&&scene.Visibility<1&&Mathf.Approximately(scene.SceneRoot.localScale.x,rest.x)&&Mathf.Approximately(scene.SceneRoot.localScale.z,rest.z),"Scene exit changes height continuously while preserving its horizontal footprint");
                await CapturePresentationFx(s,"02-scene-exit",scene.SceneRoot.position+Vector3.up*.08f,output);
                await Until(()=>!scene.Running,"Scene exit did not complete",4);check(!scene.SceneRoot.gameObject.activeSelf&&room.Active,"The landscape deactivates only when its exit finishes");
                check(room.Choose(false)&&scene.Running&&scene.SceneRoot.gameObject.activeSelf,"Returning to tabletop starts the scene entrance from the table plane");await Frames(4);
                check(scene.Visibility>0&&scene.Visibility<1,"The scene entrance has intermediate visible states");
                await CapturePresentationFx(s,"03-scene-entrance",scene.SceneRoot.position+Vector3.up*.08f,output);
                // Reverse an active transition without restarting or snapping to an endpoint.
                float before=scene.Visibility;check(room.Choose(true)&&Mathf.Abs(scene.Visibility-before)<.0001f,"Reversing a scene transition retains its current visual progress");room.Choose(false);
                await Until(()=>!scene.Running,"Scene entrance did not finish",4);
                check(Vector3.Distance(scene.SceneRoot.localScale,rest)<.0001f&&Vector3.Distance(table.Layout.assemblyAnchor.position,anchor)<.0001f&&Vector3.Distance(table.Layout.materialAnchor.position,materials)<.0001f&&Mathf.Abs(table.Assembly.Scale-scale)<.0001f,"Scene animation restores the exact landscape scale and never moves UI anchors or scales the assembly rocket");
                check(JsonUtility.ToJson(s.CaptureDesign())==design,"Scene presentation changes never modify the user's rocket design or physics inputs");
                s.progress.data.uiReduceMotion=true;room.Choose(true);check(!scene.Running&&!scene.SceneRoot.gameObject.activeSelf,"Reduced motion hides the scene immediately without the unfolding movement");room.Choose(false);check(!scene.Running&&scene.Visibility==1,"Reduced motion restores the scene without movement");
                await CapturePresentationFx(s,"04-scene-restored",scene.SceneRoot.position+Vector3.up*.08f,output);
            }
            finally
            {
                if(ui.AvatarEditing)ui.EndAvatarEditing();if(portrait)UnityEngine.Object.Destroy(portrait.gameObject);
                s.progress.data.uiReduceMotion=true;room.Choose(false);s.progress.data.uiReduceMotion=reduced;
            }
        }
    }
}
#endif
