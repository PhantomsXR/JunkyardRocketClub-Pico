using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace JunkyardRocketClub
{
    // Pure presentation: all options resolve from a local whitelist. No arbitrary
    // network asset loads, colliders, local input or Animator are introduced.
    public sealed partial class XRAvatarAssembly:MonoBehaviour
    {
        public XRAvatarRecipe Recipe {get;private set;}
        XRTabletopAvatar avatar;XRSidekickAvatarRig rig;string key;bool covered;
        SkinnedMeshRenderer hair,beard,accessory;MaterialPropertyBlock arrivalBlock;
        readonly Dictionary<string,Transform> core=new(),extra=new();
        readonly Dictionary<SkinnedMeshRenderer,Material> materials=new();
        readonly Dictionary<SkinnedMeshRenderer,(Mesh mesh,Transform[] bones,Material material)> original=new();
        Material originalHead;Material[] originalSeats;SkinnedMeshRenderer[] baseSkins;Renderer[] baseTint;readonly List<GameObject> generated=new();
        public void Configure(XRAvatarRecipe value)
        {
            var library=XRAvatarParts.Active;if(!library)return;
            var recipe=library.Normalize(value);if(key==recipe.Key)return;
            if(!avatar)
            {
                avatar=GetComponent<XRTabletopAvatar>();rig=avatar.skeleton;
                baseSkins=rig.Skins.ToArray();baseTint=avatar.seatTint;foreach(var renderer in rig.Skins)original.Add(renderer,(renderer.sharedMesh,renderer.bones,renderer.sharedMaterial));originalHead=rig.headMaterial;originalSeats=rig.seatMaterials;
                foreach(var t in rig.model.GetComponentsInChildren<Transform>(true))if(IsCore(t.name))core.TryAdd(t.name,t);
            }
            CompletePartTransitions();var before=Recipe;bool fit=before==null||before.head!=recipe.head;
            foreach(var skin in baseSkins)skin.enabled=false;
            SkinnedMeshRenderer Create(string name,SkinnedMeshRenderer source,SkinnedMeshRenderer old)
            {
                if(old&&generated.Contains(old.gameObject)){BeginOldPart(old);materials.Remove(old);generated.Remove(old.gameObject);old.gameObject.SetActive(false);if(Application.isPlaying)Destroy(old.gameObject);else DestroyImmediate(old.gameObject);}
                var go=new GameObject("Custom avatar · "+name);go.layer=source.gameObject.layer;go.transform.SetParent(source.transform.parent,false);go.transform.SetLocalPositionAndRotation(source.transform.localPosition,source.transform.localRotation);go.transform.localScale=source.transform.localScale;generated.Add(go);
                var skin=go.AddComponent<SkinnedMeshRenderer>();skin.rootBone=source.rootBone;skin.quality=SkinQuality.Bone4;skin.receiveShadows=true;skin.shadowCastingMode=source.shadowCastingMode;skin.skinnedMotionVectors=false;return skin;
            }
            bool coverChanged=before!=null&&library.Find(XRAvatarParts.Kind.Accessory,before.accessory).hidesHair!=library.Find(XRAvatarParts.Kind.Accessory,recipe.accessory).hidesHair;
            bool outfit=fit||before.outfit!=recipe.outfit,gloves=fit||before.gloves!=recipe.gloves,changeHair=fit||before.hair!=recipe.hair||coverChanged,changeBeard=fit||before.beard!=recipe.beard||coverChanged,headwear=fit||before.accessory!=recipe.accessory;
            if(fit)rig.headSkin=Create("face",baseSkins[0],rig.headSkin);
            if(outfit){rig.bodySkin=Create("outfit",baseSkins[1],rig.bodySkin);rig.leftArmSkin=Create("left sleeve",baseSkins[2],rig.leftArmSkin);rig.rightArmSkin=Create("right sleeve",baseSkins[3],rig.rightArmSkin);}
            if(gloves){rig.leftHandSkin=Create("left glove",baseSkins[4],rig.leftHandSkin);rig.rightHandSkin=Create("right glove",baseSkins[5],rig.rightHandSkin);}
            if(changeHair)hair=Create("hair",baseSkins[0],hair);if(changeBeard)beard=Create("beard",baseSkins[0],beard);if(headwear)accessory=Create("headwear",baseSkins[0],accessory);
            hair.shadowCastingMode=beard.shadowCastingMode=accessory.shadowCastingMode=ShadowCastingMode.Off;
            avatar.seatTint=rig.Skins.Cast<Renderer>().ToArray();avatar.leftFingers.palm=rig.leftHandSkin.transform;avatar.leftFingers.fingers=rig.leftHandSkin;avatar.rightFingers.palm=rig.rightHandSkin.transform;avatar.rightFingers.fingers=rig.rightHandSkin;
            Recipe=recipe;key=recipe.Key;covered=library.Find(XRAvatarParts.Kind.Accessory,recipe.accessory).hidesHair;
            void Put(XRAvatarParts.Kind kind,string id,params SkinnedMeshRenderer[] targets)
            {
                var part=library.Find(kind,id);var variant=part.variants.FirstOrDefault(v=>v.head==recipe.head)??part.variants.FirstOrDefault();
                for(int index=0;index<targets.Length;index++)
                {
                    var target=targets[index];var data=variant?.skins.ElementAtOrDefault(index);
                    if(data==null||!data.mesh){target.sharedMesh=null;target.enabled=false;continue;}
                    target.sharedMesh=null;target.skinnedMotionVectors=false;target.sharedMesh=data.mesh;target.bones=data.bones.Select(b=>Map(kind,b,data.hierarchy)).ToArray();target.sharedMaterial=data.material;materials[target]=data.material;target.localBounds=new Bounds(new Vector3(0,1.3f,0),Vector3.one*3);if(before!=null)BeginNewPart(target);
                }
            }
            if(fit)Put(XRAvatarParts.Kind.Head,recipe.head,rig.headSkin);
            if(outfit)Put(XRAvatarParts.Kind.Outfit,recipe.outfit,rig.bodySkin,rig.leftArmSkin,rig.rightArmSkin);
            if(gloves)Put(XRAvatarParts.Kind.Gloves,recipe.gloves,rig.leftHandSkin,rig.rightHandSkin);
            if(changeHair)Put(XRAvatarParts.Kind.Hair,recipe.hair,hair);if(changeBeard)Put(XRAvatarParts.Kind.Beard,recipe.beard,beard);if(headwear)Put(XRAvatarParts.Kind.Accessory,recipe.accessory,accessory);
            rig.headMaterial=materials[rig.headSkin];ApplyMaterials();if(before!=null&&before.palette!=recipe.palette)BeginPaletteTransition(before.palette,recipe.palette);
        }
        static bool IsCore(string name)=>name=="root"||name=="pelvis"||name=="head"||name=="jaw"||name.StartsWith("spine_")||name.StartsWith("neck_")||name.StartsWith("eye_")||name.StartsWith("clavicle_")||name.StartsWith("upperarm_")||name.StartsWith("lowerarm_")||name.StartsWith("hand_")||new[]{"thumb_","index_","middle_","ring_","pinky_"}.Any(name.StartsWith);
        Transform Map(XRAvatarParts.Kind kind,XRAvatarParts.Bone bone,XRAvatarParts.Bone[] all)
        {
            if(core.TryGetValue(bone.name,out var shared))return shared;
            string id=kind+"/"+bone.name;
            if(!extra.TryGetValue(id,out var result)){result=new GameObject("Custom "+id).transform;result.gameObject.layer=2;extra.Add(id,result);}
            var parent=all.FirstOrDefault(b=>b.name==bone.parent);
            result.SetParent(parent!=null?Map(kind,parent,all):rig.model,false);result.SetLocalPositionAndRotation(bone.position,bone.rotation);result.localScale=bone.scale;return result;
        }
        public void ApplyMaterials()
        {
            if(Recipe==null)return;var palette=XRAvatarParts.Active.Find(XRAvatarParts.Kind.Palette,Recipe.palette);
            foreach(var pair in materials)
            {
                pair.Key.sharedMaterial=pair.Value;var block=new MaterialPropertyBlock();pair.Key.GetPropertyBlock(block);
                block.SetColor("_ClothingColor",palette.colour);block.SetFloat("_StyleMix",palette.tint);block.SetFloat("_SeatTint",0);pair.Key.SetPropertyBlock(block);
            }
        }
        public void Visibility(bool fresh,XRTabletopPose pose)
        {
            if(Recipe==null)return;bool visible=fresh&&pose!=null&&pose.headTracked;if(!visible)CompletePartTransitions();
            hair.enabled=visible&&!covered&&hair.sharedMesh;beard.enabled=visible&&!covered&&beard.sharedMesh;accessory.enabled=visible&&accessory.sharedMesh;
            hair.localBounds=beard.localBounds=accessory.localBounds=rig.headSkin.localBounds;
        }
        public void Arrival(float progress,float baseY)
        {
            if(Recipe==null)return;void Paint(Renderer skin){arrivalBlock??=new MaterialPropertyBlock();skin.GetPropertyBlock(arrivalBlock);arrivalBlock.SetFloat("_SpawnProgress",progress);arrivalBlock.SetFloat("_SpawnBaseY",baseY);arrivalBlock.SetFloat("_SpawnHeight",1.05f);skin.SetPropertyBlock(arrivalBlock);}Paint(hair);Paint(beard);Paint(accessory);
        }
        public void TrackingVisibility(float alpha)
        {
            if(Recipe==null)return;bool visible=alpha>.001f;if(!visible)CompletePartTransitions();
            hair.enabled=visible&&!covered&&hair.sharedMesh;beard.enabled=visible&&!covered&&beard.sharedMesh;accessory.enabled=visible&&accessory.sharedMesh;
            hair.localBounds=beard.localBounds=accessory.localBounds=rig.headSkin.localBounds;
            void Paint(Renderer skin){arrivalBlock??=new MaterialPropertyBlock();skin.GetPropertyBlock(arrivalBlock);arrivalBlock.SetFloat("_TrackingVisibility",alpha);skin.SetPropertyBlock(arrivalBlock);}
            Paint(hair);Paint(beard);Paint(accessory);
        }
        public void Restore()
        {
            CompletePartTransitions();if(Recipe==null)return;foreach(var pair in original){pair.Key.sharedMesh=pair.Value.mesh;pair.Key.bones=pair.Value.bones;pair.Key.sharedMaterial=pair.Value.material;pair.Key.SetPropertyBlock(null);}rig.headMaterial=originalHead;rig.seatMaterials=originalSeats;
            foreach(var go in generated){go.SetActive(false);if(Application.isPlaying)Destroy(go);else DestroyImmediate(go);}generated.Clear();
            rig.headSkin=baseSkins[0];rig.bodySkin=baseSkins[1];rig.leftArmSkin=baseSkins[2];rig.rightArmSkin=baseSkins[3];rig.leftHandSkin=baseSkins[4];rig.rightHandSkin=baseSkins[5];avatar.seatTint=baseTint;avatar.leftFingers.palm=baseSkins[4].transform;avatar.leftFingers.fingers=baseSkins[4];avatar.rightFingers.palm=baseSkins[5].transform;avatar.rightFingers.fingers=baseSkins[5];Recipe=null;key=null;materials.Clear();avatar.ReapplyIdentity();
        }
    }
}
