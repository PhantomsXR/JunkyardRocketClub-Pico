#if UNITY_EDITOR
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using MicahW.PointGrass;

namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        static readonly string VegetationOutput=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRAdaptiveTabletop/VegetationIntegration"));
        const string VegetationFolder=ParkFolder+"/MeadowVegetation";
        [MenuItem("Junkyard Rocket Club/XR 场景/Meadow 草木/编辑统一风格")]
        static void SelectMeadowStyle(){Selection.activeObject=AssetDatabase.LoadAssetAtPath<XRMeadowStyle>(VegetationFolder+"/MeadowStyle.asset");EditorGUIUtility.PingObject(Selection.activeObject);}
        [MenuItem("Junkyard Rocket Club/XR 场景/Meadow 草木/应用统一风格")]
        static void ApplyMeadowStyleMenu()=>ApplyVegetationPalette();
        internal static void ApplyVegetationPalette()
        {
            var style=AssetDatabase.LoadAssetAtPath<XRMeadowStyle>(VegetationFolder+"/MeadowStyle.asset");if(!style)return;
            var lighting=AssetDatabase.LoadAssetAtPath<XRTabletopLightingProfile>(ParkFolder+"/Lighting/MeadowDaylight.asset");
            string variantsPath=VegetationFolder+"/MeadowShaderVariants.shadervariants";
            var variants=AssetDatabase.LoadAssetAtPath<ShaderVariantCollection>(variantsPath);
            if(!variants){variants=new ShaderVariantCollection();AssetDatabase.CreateAsset(variants,variantsPath);}
            var pointShader=Shader.Find("JRC/XR/Meadow Point Grass");
            // Unity owns XR stereo variants; retain the procedural draw variant explicitly.
            variants.Add(new ShaderVariantCollection.ShaderVariant(pointShader,PassType.ScriptableRenderPipeline,new[]{"PROCEDURAL_INSTANCING_ON"}));
            EditorUtility.SetDirty(variants);
            foreach(var name in new[]{"Meadow","MeadowFeather"})
            {var ground=AssetDatabase.LoadAssetAtPath<Material>(ParkFolder+"/Materials/"+name+".mat");if(ground){ground.SetColor("_BaseColor",style.ground);ground.SetColor("_LightColor",Color.Lerp(style.ground,style.tip,.30f));EditorUtility.SetDirty(ground);}}
            foreach(var path in new[]{ParkFolder+"/Materials/InteractiveMeadow.mat",VegetationFolder+"/MeadowPointGrass.mat"})
            {
                var material=AssetDatabase.LoadAssetAtPath<Material>(path);if(!material)continue;
                material.SetColor("_RootColor",style.root);material.SetColor("_TipColor",style.tip);material.SetVector("_WindDirection",new Vector4(style.windDirection.x,0,style.windDirection.y,0));
                material.SetFloat("_WindStrength",style.grassWind);material.SetFloat("_WindSpeed",style.windSpeed);material.SetFloat("_ContactStrength",style.handPush);
                if(material.HasProperty("_BladeWidth")){material.SetFloat("_BladeWidth",style.bladeWidth);material.SetVector("_BladeHeight",new Vector4(style.bladeHeight.x,style.bladeHeight.y,0,0));}EditorUtility.SetDirty(material);
            }
            string rampPath=VegetationFolder+"/FoliageGradient.asset";var ramp=AssetDatabase.LoadAssetAtPath<Texture2D>(rampPath);
            if(!ramp){ramp=new Texture2D(128,1,TextureFormat.RGBA32,false){name="Meadow foliage gradient",wrapMode=TextureWrapMode.Clamp};AssetDatabase.CreateAsset(ramp,rampPath);}
            var colors=new Color[128];for(int i=0;i<128;i++){float t=i/127f;colors[i]=t<.60f?Color.Lerp(style.foliageShade,style.foliageMid,t/.60f):Color.Lerp(style.foliageMid,style.foliageLight,(t-.60f)/.40f);}ramp.SetPixels(colors);ramp.Apply();EditorUtility.SetDirty(ramp);
            foreach(var guid in AssetDatabase.FindAssets("t:Material",new[]{VegetationFolder}))
            {
                var m=AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));if(!m)continue;
                if(m.shader.name=="JRC/XR/Sparse Ground Grass")
                {m.SetColor("_RootColor",style.ground);m.SetColor("_TipColor",Color.Lerp(style.ground,style.tip,.5f));EditorUtility.SetDirty(m);}
                if(lighting&&m.HasProperty("_ReceiveShadows")){m.SetFloat("_ReceiveShadows",1);m.DisableKeyword("_RECEIVE_SHADOWS_OFF");}
                if(m.shader.name.Contains("Growth/Foliage")||m.shader.name=="JRC/XR/Fluffy Groundcover")
                {m.SetTexture("_Gradient_gradienttexture",ramp);m.SetFloat("_Dither",.001f);m.SetFloat("_ShadowFactor",lighting?lighting.grassShadowInfluence:.24f);EditorUtility.SetDirty(m);}
                if(m.shader.name=="Shader Graphs/Leaves"||m.shader.name=="Shader Graphs/Grass")
                {
                    if(m.HasProperty("_Color")){var c=lighting&&m.shader.name=="Shader Graphs/Leaves"?Color.Lerp(style.foliageMid,style.foliageShade,lighting.treeBaseShade):style.foliageMid;c.a=m.GetColor("_Color").a;m.SetColor("_Color",c);}
                    if(m.HasProperty("_EmissionColor"))m.SetColor("_EmissionColor",style.foliageLight);
                    if(m.HasProperty("_EmissionPower"))m.SetFloat("_EmissionPower",1.2f);
                    if(m.HasProperty("_Top_Color"))m.SetColor("_Top_Color",style.foliageLight);
                    if(m.HasProperty("_Bottom_Color"))m.SetColor("_Bottom_Color",lighting&&m.shader.name=="Shader Graphs/Leaves"?Color.Lerp(style.foliageMid,style.foliageShade,lighting.treeBaseShade):style.foliageMid);
                    if(m.HasProperty("_Wind_Strength"))m.SetFloat("_Wind_Strength",style.treeWind);
                    if(m.HasProperty("_Wind_Direction"))m.SetVector("_Wind_Direction",style.windDirection);
                    EditorUtility.SetDirty(m);
                }
            }
            foreach(var field in Object.FindObjectsByType<XRMeadowField>(FindObjectsInactive.Include,FindObjectsSortMode.None))
                if(field.style==style&&field.pointGrass&&(!field.fluffyCover||field.fluffyCover.sharedMaterial.shader.name!="JRC/XR/Sparse Ground Grass")&&field.pointGrass.pointCount!=style.bladeCount){field.pointGrass.pointCount=style.bladeCount;field.pointGrass.BuildPoints();EditorUtility.SetDirty(field.pointGrass);}
            AssetDatabase.SaveAssets();SceneView.RepaintAll();
        }
        static void ConfigureVendorMeadow(XRAssemblySceneLayout layout)
        {
            Directory.CreateDirectory(VegetationFolder);AssetDatabase.Refresh();
            var style=AssetDatabase.LoadAssetAtPath<XRMeadowStyle>(VegetationFolder+"/MeadowStyle.asset");
            if(!style){style=ScriptableObject.CreateInstance<XRMeadowStyle>();AssetDatabase.CreateAsset(style,VegetationFolder+"/MeadowStyle.asset");}
            EditorUtility.SetDirty(style);
            if(!style.windNoise)
            {
                string noisePath=VegetationFolder+"/WindNoise.asset";var noise=AssetDatabase.LoadAssetAtPath<Texture2D>(noisePath);
                if(!noise){noise=new Texture2D(64,64,TextureFormat.RGBA32,true,true){name="Meadow breeze noise",wrapMode=TextureWrapMode.Repeat};var pixels=new Color[4096];for(int y=0;y<64;y++)for(int x=0;x<64;x++){float n=Mathf.PerlinNoise(x/12f,y/12f);pixels[y*64+x]=new Color(n,n,n,1);}noise.SetPixels(pixels);noise.Apply();AssetDatabase.CreateAsset(noise,noisePath);}style.windNoise=noise;EditorUtility.SetDirty(style);
            }
            var material=AssetDatabase.LoadAssetAtPath<Material>(VegetationFolder+"/MeadowPointGrass.mat");
            if(!material){material=new Material(Shader.Find("JRC/XR/Meadow Point Grass")){name="Meadow · opaque instanced grass",enableInstancing=true};AssetDatabase.CreateAsset(material,VegetationFolder+"/MeadowPointGrass.mat");}
            var cedar=layout.diorama.Root.GetComponentsInChildren<MeshRenderer>().First(r=>r.name=="Park · Cedar");var cedarBounds=cedar.localBounds;var clubhouse=new Bounds();bool firstCorner=true;
            for(int x=-1;x<=1;x+=2)for(int y=-1;y<=1;y+=2)for(int z=-1;z<=1;z+=2)
            {var corner=layout.diorama.Root.InverseTransformPoint(cedar.transform.TransformPoint(cedarBounds.center+Vector3.Scale(cedarBounds.extents,new Vector3(x,y,z))));if(firstCorner){clubhouse=new Bounds(corner,Vector3.zero);firstCorner=false;}else clubhouse.Encapsulate(corner);}
            clubhouse.Expand(new Vector3(.035f,1,.035f));
            SaveMeadowMesh(XRMeadowField.BuildMeadowDistribution(clubhouse),"MeadowDistribution");SaveMeadowMesh(XRMeadowField.BuildMeadowBlade(),"MeadowBlade");
            var meadow=layout.GetComponent<XRMeadowField>();meadow.style=style;meadow.pointMaterial=material;
            var holder=new GameObject("Meadow · Point Grass Renderer");holder.layer=2;holder.SetActive(false);holder.transform.SetParent(layout.diorama.Root,false);
            var points=holder.AddComponent<PointGrassRenderer>();points.distSource=PointGrassCommon.DistributionSource.Mesh;points.baseMesh=AssetDatabase.LoadAssetAtPath<Mesh>(ParkFolder+"/Meshes/MeadowDistribution.asset");points.bladeType=PointGrassCommon.BladeType.Mesh;points.grassBladeMesh=AssetDatabase.LoadAssetAtPath<Mesh>(ParkFolder+"/Meshes/MeadowBlade.asset");points.material=material;
            points.pointCount=style.bladeCount;points.randomiseSeed=false;points.seed=72419;points.useDensity=true;points.densityCutoff=.01f;points.useLength=true;points.lengthMapping=new Vector2(0,1);points.shadowMode=ShadowCastingMode.Off;points.renderLayer=new SingleLayer(2);points.boundingBoxOffset=new Bounds(Vector3.zero,new Vector3(.18f,.15f,.18f));meadow.pointGrass=points;holder.SetActive(true);meadow.grassRenderer.enabled=false;
            var treeRoot=new GameObject("Meadow · vendor trees and bushes").transform;treeRoot.SetParent(layout.diorama.Root,false);treeRoot.gameObject.layer=2;
            var materials=new System.Collections.Generic.Dictionary<Material,Material>();
            void Plant(string relative,Vector3 position,float height,float yaw,bool fitWidth=false)
            {
                var source=AssetDatabase.LoadAssetAtPath<GameObject>((relative.StartsWith("Assets/")?relative:"Assets/Stylized Trees Pack/Assets/Prefabs/"+relative)+".prefab");if(!source)throw new System.InvalidOperationException("Missing vendor prefab: "+relative);
                var go=(GameObject)PrefabUtility.InstantiatePrefab(source);go.transform.SetParent(treeRoot,false);go.name="Meadow · "+source.name;go.transform.localRotation=Quaternion.Euler(0,yaw,0);
                var renderers=go.GetComponentsInChildren<Renderer>(true);var bounds=new Bounds();bool first=true;
                foreach(var renderer in renderers){if(first){bounds=renderer.bounds;first=false;}else bounds.Encapsulate(renderer.bounds);}
                float dimension=fitWidth?Mathf.Max(bounds.size.x,bounds.size.z):bounds.size.y;
                float scale=height/Mathf.Max(.001f,dimension/treeRoot.lossyScale.y);go.transform.localScale*=scale;
                // Vendor origins vary; normalize the bottom to the authored tabletop surface.
                var baseLocal=treeRoot.InverseTransformPoint(bounds.center-new Vector3(0,bounds.extents.y,0));go.transform.localPosition=position-baseLocal*scale;
                foreach(var node in go.GetComponentsInChildren<Transform>(true))node.gameObject.layer=2;
                foreach(var collider in go.GetComponentsInChildren<Collider>(true))Object.DestroyImmediate(collider);
                foreach(var renderer in renderers)
                {
                    renderer.sharedMaterials=renderer.sharedMaterials.Select(original=>
                    {
                        if(!original)return original;if(materials.TryGetValue(original,out var variant))return variant;
                        string path=VegetationFolder+"/"+original.name+".mat";variant=AssetDatabase.LoadAssetAtPath<Material>(path);
                        if(!variant){variant=new Material(original){name="Meadow · "+original.name,enableInstancing=true};AssetDatabase.CreateAsset(variant,path);}materials.Add(original,variant);return variant;
                    }).ToArray();renderer.shadowCastingMode=ShadowCastingMode.On;
                }
                foreach(var lod in go.GetComponentsInChildren<LODGroup>(true)){lod.fadeMode=LODFadeMode.None;lod.animateCrossFading=false;}
            }
            Plant(GhibliArt+"/Prefabs/Tree_01",new Vector3(.43f,.029f,.29f),.165f,38);
            Plant(GhibliArt+"/Prefabs/Tree_02",new Vector3(.33f,.029f,.39f),.12f,114);
            Plant(GhibliArt+"/Prefabs/Tree_03",new Vector3(-.39f,.029f,.30f),.155f,204);
            Plant(GhibliArt+"/Prefabs/Tree_02",new Vector3(.45f,.029f,-.28f),.18f,67);
            Plant(GhibliArt+"/Prefabs/Tree_01",new Vector3(.28f,.029f,-.39f),.15f,296);
            Plant(GhibliArt+"/Prefabs/Tree_03",new Vector3(-.48f,.029f,-.23f),.17f,130);
            for(int i=0;i<20;i++)
            {
                float a=i*2.39996f;var p=new Vector3(.53f*Mathf.Cos(a),.029f,.405f*Mathf.Sin(a));
                if(p.x<-.12f&&p.z<-.16f||Mathf.Abs(p.x)<.14f||Mathf.Abs(p.z)<.11f)continue;
                Plant(GhibliArt+"/Prefabs/Shrubs_"+(i%3+1).ToString("00"),p,.024f+(i%3)*.007f,i*57);
            }
            Plant(GhibliArt+"/Prefabs/Shrubs_02",new Vector3(.49f,.029f,.19f),.026f,46);
            Plant(GhibliArt+"/Prefabs/Shrubs_01",new Vector3(-.48f,.029f,-.17f),.031f,160);
            Plant(GhibliArt+"/Prefabs/Flower_01_1",new Vector3(.28f,.031f,-.29f),.020f,30,true);
            ConfigureFluffyCover(layout,clubhouse,style);
            meadow.ghibliFoliage=treeRoot.GetComponentsInChildren<Renderer>(true).Where(r=>r.sharedMaterials.Any(m=>m&&m.shader.name=="Shader Graphs/Leaves")).ToArray();
            ApplyVegetationPalette();
        }
        static void InspectVegetationAssets()
        {
            Directory.CreateDirectory(VegetationOutput);
            using var writer=new StreamWriter(Path.Combine(VegetationOutput,"vendor-diagnostics.txt"));
            foreach(var guid in AssetDatabase.FindAssets("t:Prefab",new[]{"Assets/Stylized Trees Pack/Assets/Prefabs/Trees","Assets/Stylized Trees Pack/Assets/Prefabs/Bushes"}))
            {
                var path=AssetDatabase.GUIDToAssetPath(guid);var go=AssetDatabase.LoadAssetAtPath<GameObject>(path);var renderers=go.GetComponentsInChildren<Renderer>(true);
                var meshes=go.GetComponentsInChildren<MeshFilter>(true);int triangles=meshes.Where(m=>m.sharedMesh).Sum(m=>Enumerable.Range(0,m.sharedMesh.subMeshCount).Sum(i=>(int)m.sharedMesh.GetIndexCount(i))/3);
                writer.WriteLine(path+" | renderers="+renderers.Length+" trianglesAllLODs="+triangles+" lodGroups="+go.GetComponentsInChildren<LODGroup>(true).Length);
                foreach(var m in renderers.SelectMany(r=>r.sharedMaterials).Where(m=>m).Distinct())
                {
                    writer.WriteLine("  "+AssetDatabase.GetAssetPath(m)+" shader="+m.shader.name+" supported="+m.shader.isSupported);
                }
            }
            foreach(var guid in AssetDatabase.FindAssets("t:Shader",new[]{"Assets/Stylized Trees Pack/Shared/Shaders"}))
            {
                var shader=AssetDatabase.LoadAssetAtPath<Shader>(AssetDatabase.GUIDToAssetPath(guid));writer.WriteLine("SHADER "+shader.name+" errors="+ShaderUtil.ShaderHasError(shader));
                for(int i=0;i<ShaderUtil.GetPropertyCount(shader);i++)writer.WriteLine(ShaderUtil.GetPropertyName(shader,i)+" : "+ShaderUtil.GetPropertyType(shader,i));
            }
        }
    }
}

[CustomEditor(typeof(JunkyardRocketClub.XRMeadowStyle))]
sealed class XRMeadowStyleInspector:UnityEditor.Editor
{
    public override void OnInspectorGUI()
    {
        EditorGUI.BeginChangeCheck();DrawDefaultInspector();if(EditorGUI.EndChangeCheck())EditorApplication.delayCall+=JunkyardRocketClub.Editor.XRHologramEditor.ApplyVegetationPalette;
        EditorGUILayout.HelpBox("草地、地面、树冠与风场在这里统一编辑。颜色改动会同步到项目材质，不需要改代码。",MessageType.Info);
    }
}
#endif
