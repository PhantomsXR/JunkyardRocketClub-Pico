#if UNITY_EDITOR
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        [MenuItem("Junkyard Rocket Club/XR Hologram/Prepare default multiplayer avatar (no build)")]
        public static void PrepareDefaultAvatar()
        {
            if(EditorApplication.isPlaying)throw new System.InvalidOperationException("Stop Play mode before updating the avatar prefab.");
            if(AssetDatabase.LoadAssetAtPath<GameObject>(SidekickSource)){PrepareSidekickAvatar();return;}
            const string folder="Assets/JunkyardRocketClub/Prefabs/Tabletop/",path=folder+"XRTabletopAvatar.prefab";
            var prior=AssetDatabase.LoadAssetAtPath<GameObject>(path);var font=prior?prior.GetComponent<XRTabletopAvatar>().nameTag.font:null;
            Material Material(string name,Color colour)
            {
                string file=folder+name+".mat";var value=AssetDatabase.LoadAssetAtPath<Material>(file);
                if(!value){value=new Material(Shader.Find("Universal Render Pipeline/Simple Lit"));AssetDatabase.CreateAsset(value,file);}
                value.shader=Shader.Find("Universal Render Pipeline/Simple Lit");value.SetColor("_BaseColor",colour);value.SetFloat("_Smoothness",.25f);value.SetColor("_SpecColor",Color.white*.08f);
                value.EnableKeyword("_EMISSION");value.EnableKeyword("_RECEIVE_SHADOWS_OFF");value.SetColor("_EmissionColor",colour*.08f);value.enableInstancing=true;EditorUtility.SetDirty(value);return value;
            }
            var jacket=Material("Avatar",Color.white);var shell=Material("AvatarShell",new Color(.89f,.92f,.83f));var visor=Material("AvatarVisor",new Color(.15f,.30f,.32f));
            var root=new GameObject("XRTabletopAvatar");root.layer=2;var avatar=root.AddComponent<XRTabletopAvatar>();var tint=new List<Renderer>();
            Transform Anchor(string name,Transform parent){var t=new GameObject(name).transform;t.gameObject.layer=2;t.SetParent(parent,false);return t;}
            Transform Shape(string name,Transform parent,PrimitiveType primitive,Vector3 position,Vector3 size,Material material,bool coloured=false)
            {
                var go=GameObject.CreatePrimitive(primitive);go.name=name;go.layer=2;go.transform.SetParent(parent,false);go.transform.localPosition=position;go.transform.localScale=size;
                Object.DestroyImmediate(go.GetComponent<Collider>());var renderer=go.GetComponent<MeshRenderer>();renderer.sharedMaterial=material;renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
                if(coloured)tint.Add(renderer);return go.transform;
            }
            avatar.head=Anchor("Head",root.transform);
            Shape("Soft helmet",avatar.head,PrimitiveType.Sphere,Vector3.zero,new Vector3(.20f,.23f,.20f),shell);
            Shape("Visor",avatar.head,PrimitiveType.Sphere,new Vector3(0,0,.085f),new Vector3(.174f,.092f,.068f),visor);
            Shape("Seat badge",avatar.head,PrimitiveType.Cube,new Vector3(0,.064f,.096f),new Vector3(.032f,.016f,.008f),jacket,true);
            avatar.torso=Anchor("Torso",root.transform);
            Shape("Meadow flight jacket",avatar.torso,PrimitiveType.Capsule,Vector3.zero,new Vector3(.33f,.205f,.20f),jacket,true);
            Shape("Chest trim",avatar.torso,PrimitiveType.Cube,new Vector3(0,.065f,.096f),new Vector3(.19f,.018f,.012f),shell);
            Transform Arm(string name,bool upper)=>Shape(name,root.transform,PrimitiveType.Capsule,Vector3.zero,new Vector3(.06f,.13f,.06f),upper?jacket:shell,upper);
            avatar.leftUpperArm=Arm("Left upper arm",true);avatar.leftForearm=Arm("Left forearm",false);avatar.rightUpperArm=Arm("Right upper arm",true);avatar.rightForearm=Arm("Right forearm",false);
            XRAvatarHand Hand(bool left)
            {
                var hand=Anchor(left?"Left Hand":"Right Hand",root.transform);var palm=Shape("Glove palm",hand,PrimitiveType.Sphere,Vector3.forward*.04f,new Vector3(.08f,.027f,.08f),shell);
                var fingers=Anchor("Articulated fingers",hand).gameObject;fingers.AddComponent<MeshFilter>();var renderer=fingers.AddComponent<MeshRenderer>();renderer.sharedMaterial=shell;renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
                var controller=Anchor("Controller proxy",hand);Shape("Grip",controller,PrimitiveType.Capsule,new Vector3(0,0,.025f),new Vector3(.04f,.052f,.04f),shell);
                Shape("Controller face",controller,PrimitiveType.Sphere,new Vector3(0,.035f,.025f),new Vector3(.058f,.025f,.07f),jacket,true);controller.gameObject.SetActive(false);
                var script=hand.gameObject.AddComponent<XRAvatarHand>();script.left=left;script.palm=palm;script.controller=controller;script.fingers=renderer;return script;
            }
            avatar.leftFingers=Hand(true);avatar.rightFingers=Hand(false);avatar.leftHand=avatar.leftFingers.transform;avatar.rightHand=avatar.rightFingers.transform;
            avatar.nameTag=Anchor("Name Tag",root.transform).gameObject.AddComponent<TextMeshPro>();if(font)avatar.nameTag.font=font;
            avatar.nameTag.richText=false;avatar.nameTag.fontSize=2.1f;avatar.nameTag.alignment=TextAlignmentOptions.Center;avatar.nameTag.rectTransform.sizeDelta=new Vector2(.30f,.06f);avatar.nameTag.text="XR PLAYER";
            avatar.nameTag.overflowMode=TextOverflowModes.Ellipsis;avatar.seatTint=tint.ToArray();
            foreach(var part in new[]{avatar.head,avatar.torso,avatar.leftHand,avatar.rightHand,avatar.leftUpperArm,avatar.leftForearm,avatar.rightUpperArm,avatar.rightForearm})part.gameObject.SetActive(false);
            PrefabUtility.SaveAsPrefabAsset(root,path);Object.DestroyImmediate(root);AssetDatabase.SaveAssets();
        }
    }
}
#endif
