using UnityEngine;
using TMPro;
using UnityEngine.Rendering;
using System.Collections.Generic;

namespace JunkyardRocketClub
{
    public static class WorkshopArt
    {
        public static readonly Color Cream = new Color(.96f,.88f,.7f);
        public static readonly Color Teal = new Color(.12f,.57f,.52f);
        public static readonly Color Orange = new Color(1f,.38f,.12f);
        public static readonly Color Ink = new Color(.12f,.19f,.25f);
        public static readonly Color Purple = new Color(.49f,.32f,.66f);
        static Material cream, teal, orange, ink, purple;
        static Mesh roundedBox;
        static readonly Dictionary<Material,Material> kenneyMaterials=new Dictionary<Material,Material>();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetRuntimeMaterials()
        {
            cream=teal=orange=ink=purple=null;roundedBox=null;kenneyMaterials.Clear();
        }
        public static Bounds VisualBounds(GameObject go)
        {
            var renderers=go.GetComponentsInChildren<Renderer>(true);var bounds=renderers[0].bounds;
            for(int i=1;i<renderers.Length;i++)bounds.Encapsulate(renderers[i].bounds);return bounds;
        }
        public static Bounds VisibleModelBounds(GameObject go)
        {
            var bounds=new Bounds(go.transform.position,Vector3.zero);bool found=false;
            foreach(var renderer in go.GetComponentsInChildren<Renderer>())
            {
                if(!renderer.enabled||!renderer.gameObject.activeInHierarchy||
                    !(renderer is MeshRenderer||renderer is SkinnedMeshRenderer)||
                    renderer.GetComponent<TMPro.TMP_Text>()||renderer.name=="Selected silhouette")continue;
                if(!found){bounds=renderer.bounds;found=true;}else bounds.Encapsulate(renderer.bounds);
            }
            return found?bounds:new Bounds(go.transform.position,Vector3.one*.06f);
        }
        // Preserve the publisher's meshes, UVs and separate material slots.
        public static GameObject Kenney(string model,Transform parent,Vector3 position,Vector3 size)
        {
            var go=new GameObject("Kenney "+model);
            var source=WorkshopAssets.Get<GameObject>("ThirdParty/Kenney/"+model);
            if(!source){Debug.LogError("Missing licensed model: "+model);return go;}
            var child=Object.Instantiate(source,go.transform,false);var bounds=VisualBounds(child);
            child.transform.position-=new Vector3(bounds.center.x,bounds.min.y,bounds.center.z)-go.transform.position;
            var scale=new Vector3(size.x/bounds.size.x,size.y/bounds.size.y,size.z/bounds.size.z);go.transform.SetParent(parent,false);go.transform.localScale=scale;go.transform.localPosition=position;
            foreach(var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var originals=r.sharedMaterials;var converted=new Material[originals.Length];
                for(int i=0;i<originals.Length;i++)
                {
                    var original=originals[i];if(!kenneyMaterials.TryGetValue(original,out var mat)||!mat)
                    {
                        mat=Material(original.color);mat.name="Kenney "+original.name;
                        bool wood=original.name.ToLowerInvariant().Contains("wood");
                        mat.SetFloat("_Grain",wood?1:0);
                        mat.SetFloat("_Smoothness",wood?.08f:original.name.ToLowerInvariant().Contains("metal")?.65f:.28f);
                        mat.SetFloat("_Metallic",original.name.ToLowerInvariant().Contains("metal")?.6f:0);
                        if(original.mainTexture)mat.SetTexture("_BaseMap",original.mainTexture);
                        else if(original.name.Contains("leaf")||original.name=="grass")mat.color=new Color(.40f,.61f,.32f);
                        else if(original.name.Contains("wood"))mat.color=original.name.Contains("Bark")?new Color(.38f,.25f,.16f):new Color(.66f,.48f,.30f);
                        else if(original.name=="stone")mat.color=new Color(.54f,.58f,.56f);
                        kenneyMaterials[original]=mat;
                    }
                    converted[i]=mat;
                }
                r.sharedMaterials=converted;r.shadowCastingMode=ShadowCastingMode.On;
            }
            return go;
        }
        public static GameObject Prop(string model,Transform parent,Vector3 position,Vector3 scale)
        {
            var source=WorkshopAssets.Get<GameObject>("Models/"+model);if(!source)return new GameObject("Missing "+model);
            var go=new GameObject(model);go.transform.SetParent(parent,false);go.transform.localPosition=position;go.transform.localScale=scale;
            Object.Instantiate(source,go.transform,false);
            foreach(var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var name=r.name;var color=name.Contains("Rubber")||name.Contains("Foot")?Ink:name.Contains("Trim")||name.Contains("Bolt")||name.Contains("Reflector")?Cream:name.Contains("Wood")||name.Contains("Base")||name.Contains("Shelf")?new Color(.63f,.40f,.24f):name.Contains("Jaw")||name.Contains("Rim")||name.Contains("Body")?Orange:Teal;
                r.sharedMaterial=Material(color);r.shadowCastingMode=ShadowCastingMode.On;
            }
            return go;
        }
        public static void ContactShadow(Transform parent,Vector3 position,Vector2 size)
        {
            var mat=new Material(WorkshopAssets.Get<Material>("Materials/Fade"));mat.color=new Color(.09f,.15f,.15f,.16f);mat.renderQueue=2990;
            Shape("Painted contact shadow",PrimitiveType.Cylinder,parent,position,new Vector3(size.x,.002f,size.y),mat);
        }
        public static Material Material(Color color)
        {
            var source=WorkshopAssets.Get<Material>("Materials/Cartoon");
            var mat = source?new Material(source):new Material(Shader.Find("Universal Render Pipeline/Simple Lit"));
            mat.color = color;
            mat.SetFloat("_Smoothness", .32f);
            mat.enableInstancing = true;
            return mat;
        }
        public static Material Wood(Color color)
        {var mat=Material(color);mat.SetFloat("_Grain",1);mat.SetFloat("_Smoothness",.08f);return mat;}
        public static Material UI(Color color)
        {return new Material(Shader.Find("Universal Render Pipeline/Unlit")){color=color};}
        public static Material CreamMat => cream ? cream : cream = Material(Cream);
        public static Material TealMat => teal ? teal : teal = Material(Teal);
        public static Material OrangeMat => orange ? orange : orange = Material(Orange);
        public static Material InkMat => ink ? ink : ink = Material(Ink);
        public static Material PurpleMat => purple ? purple : purple = Material(Purple);

        public static GameObject Shape(string name, PrimitiveType type, Transform parent, Vector3 pos, Vector3 scale, Material mat, bool collider = false)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            if(type==PrimitiveType.Cube)
            {
                if(!roundedBox)roundedBox=WorkshopAssets.Get<Mesh>("Models/RoundedBoxMesh");
                if(roundedBox)go.GetComponent<MeshFilter>().sharedMesh=roundedBox;
            }
            var r = go.GetComponent<Renderer>(); r.sharedMaterial = mat;
            r.shadowCastingMode = type==PrimitiveType.Quad?ShadowCastingMode.Off:ShadowCastingMode.On;
            if(collider&&type==PrimitiveType.Cylinder)
            {
                var old=go.GetComponent<Collider>();old.enabled=false;
                if(Application.isPlaying)Object.Destroy(old);else Object.DestroyImmediate(old);
                var shape=go.AddComponent<MeshCollider>();shape.sharedMesh=go.GetComponent<MeshFilter>().sharedMesh;
            }
            if (!collider){if(Application.isPlaying)Object.Destroy(go.GetComponent<Collider>());else Object.DestroyImmediate(go.GetComponent<Collider>());}
            return go;
        }

        public static GameObject PartVisual(RocketPartDefinition def, Transform parent)
        {
            if(def.kind==PartKind.Bottle)return WorkshopPolishedArt.Bottle(def,parent);
            if(def.kind==PartKind.Nozzle)return WorkshopPolishedArt.Nozzle(def,parent);
            if(def.kind==PartKind.Connector||def.kind==PartKind.Utility)return HeightModuleArt.Create(def,parent);
            if(def.visualPrefab)
            {
                var instance=Object.Instantiate(def.visualPrefab,parent,false);
                instance.name="Visual "+def.title;
                if(def.id.Length>0&&char.IsLetter(def.id[0]))instance.transform.localScale=Vector3.Scale(instance.transform.localScale,def.visualScale);
                if(def.kind==PartKind.Fin)WorkshopFinFinish.Apply(def,instance.transform);
                var owner=parent.GetComponent<WorkshopPart>();
                if(def.kind==PartKind.Bottle&&owner)
                    instance.AddComponent<WorkshopBottleLiquid>().Setup(owner,def.height/Mathf.Max(.01f,instance.transform.localScale.y),def.model=="BottleLarge"?.062f:.052f);
                return instance;
            }
            if(def.kind==PartKind.Bottle||def.kind==PartKind.Nose||def.kind==PartKind.Fin||def.kind==PartKind.Nozzle)
            {
                var root=new GameObject("Visual "+def.title);root.transform.SetParent(parent,false);
                string model=def.kind==PartKind.Bottle?"survival/"+(def.model=="BottleLarge"?"bottle-large-glass":"bottle-glass"):
                    def.kind==PartKind.Nose?"space/"+(def.model=="RoundNose"?"rocket_topB":"rocket_topA"):def.kind==PartKind.Nozzle?"space/barrel":"space/SeparatedFin";
                var size=def.kind==PartKind.Bottle?new Vector3(def.model=="BottleLarge"?.155f:.13f,def.height,.13f):def.kind==PartKind.Nose?new Vector3(.12f,.14f,.12f):def.kind==PartKind.Nozzle?new Vector3(.075f,.085f,.075f):new Vector3(.14f,.17f,.018f);
                var licensed=Kenney(model,root.transform,Vector3.zero,size);
                if(def.kind==PartKind.Bottle){licensed.transform.localRotation=Quaternion.Euler(0,0,180);licensed.transform.localPosition=Vector3.up*def.height*.5f;}
                else if(def.kind==PartKind.Fin)
                {
                    // The separated source fin's long attachment edge is on +X.
                    // Face it toward the bottle: root at X=0, span outward along +X.
                    licensed.transform.localPosition=new Vector3(.07f,-.11f,0);
                    licensed.transform.localRotation=Quaternion.Euler(0,180,0);
                }
                else if(def.kind==PartKind.Nozzle)licensed.transform.localPosition=Vector3.down*.0425f;
                foreach(var r in licensed.GetComponentsInChildren<Renderer>(true))
                {
                    var finishes=r.sharedMaterials;
                    for(int i=0;i<finishes.Length;i++)
                    {
                        finishes[i]=new Material(finishes[i]);
                        finishes[i].SetFloat("_Smoothness",def.kind==PartKind.Bottle?.65f:def.kind==PartKind.Nozzle?.75f:def.kind==PartKind.Fin?.06f:.18f);
                        finishes[i].SetFloat("_Metallic",def.kind==PartKind.Nozzle?.45f:0);
                    }
                    if(def.kind==PartKind.Bottle)
                    {
                        if(r.name.Contains("GlassShell")){finishes=new[]{WorkshopAssets.Get<Material>("Materials/GlassBottle")};r.shadowCastingMode=ShadowCastingMode.Off;}
                        else if(r.name.Contains("BottleCap"))finishes=new[]{OrangeMat};
                        else if(r.name.Contains("PaperLabel"))finishes=new[]{CreamMat};
                    }
                    r.sharedMaterials=finishes;
                }
                root.transform.localScale=def.kind==PartKind.Bottle?new Vector3(def.visualScale.x,1,def.visualScale.z):def.visualScale;
                if(def.kind==PartKind.Bottle)
                {
                    Shape("Bottle label ink band",PrimitiveType.Cube,root.transform,new Vector3(0,.066f,-.067f),new Vector3(.050f,.027f,.002f),TealMat);
                    var label=new GameObject("Bottle club label");label.transform.SetParent(root.transform,false);label.transform.localPosition=new Vector3(0,.066f,-.069f);
                    var text=label.AddComponent<TextMeshPro>();text.font=WorkshopAssets.Get<TMP_FontAsset>("Fonts/ClubChinese");ClubLocaleView.Set(text,"JRC");text.fontSize=.24f;text.enableAutoSizing=true;text.fontSizeMin=.18f;text.fontSizeMax=.24f;text.textWrappingMode=TextWrappingModes.NoWrap;text.color=Cream;text.alignment=TextAlignmentOptions.Center;text.rectTransform.sizeDelta=new Vector2(.05f,.026f);text.ForceMeshUpdate();
                    var part=parent.GetComponent<WorkshopPart>();
                    if(part){var water=new GameObject("Liquid interior");water.transform.SetParent(root.transform,false);water.AddComponent<WorkshopBottleLiquid>().Setup(part,def.height,.052f);}
                }
                return root;
            }
            var source = WorkshopAssets.Get<GameObject>("Models/" + def.model);
            var visual = new GameObject("Visual "+def.title);
            visual.transform.SetParent(parent, false);
            visual.transform.localPosition = Vector3.zero;
            visual.transform.localRotation = Quaternion.identity;
            if(source)Object.Instantiate(source,visual.transform,false);
            if (!source)
            {
                var mat = Material(def.color);
                if (def.kind == PartKind.Bottle)
                {
                    Shape("Bottle", PrimitiveType.Capsule, visual.transform, Vector3.zero, new Vector3(.14f,def.height*.5f,.14f), mat);
                    Shape("Label", PrimitiveType.Cylinder, visual.transform, Vector3.zero, new Vector3(.143f,.04f,.143f), CreamMat);
                    Shape("Neck", PrimitiveType.Cylinder, visual.transform, Vector3.down*(def.height*.48f), new Vector3(.042f,.035f,.042f), OrangeMat);
                }
                else if (def.kind == PartKind.Fin)
                    Shape("Fin", PrimitiveType.Cube, visual.transform, new Vector3(.07f,-.025f,0), new Vector3(.14f,.17f,.015f), mat);
                else if (def.kind == PartKind.Nose)
                    Shape("Cup", PrimitiveType.Capsule, visual.transform, Vector3.up*.04f,new Vector3(.11f,.07f,.11f),mat);
                else if (def.kind == PartKind.Nozzle)
                    Shape("Nozzle",PrimitiveType.Cylinder,visual.transform,Vector3.zero,new Vector3(.052f,.045f,.052f),mat);
                else Shape("Tape",PrimitiveType.Cylinder,visual.transform,Vector3.zero,new Vector3(.10f,.024f,.10f),mat);
            }
            foreach (var r in visual.GetComponentsInChildren<Renderer>(true))
            {
                if (source) r.sharedMaterial = r.name.Contains("Label")||r.name.Contains("Rim")?CreamMat:r.name.Contains("Neck")?OrangeMat:Material(def.color);
                r.shadowCastingMode = ShadowCastingMode.On;
            }
            visual.transform.localScale=def.visualScale;
            return visual;
        }

        public static LineRenderer Line(string name, Transform parent, Vector3[] points, Color color, float width)
        {
            var line = new GameObject(name).AddComponent<LineRenderer>();
            line.transform.SetParent(parent,false);
            line.useWorldSpace = false; line.positionCount=points.Length; line.SetPositions(points);
            line.sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Unlit")){color=color};
            line.startWidth = line.endWidth = width; line.numCornerVertices=3; line.numCapVertices=3;
            return line;
        }
    }
}
