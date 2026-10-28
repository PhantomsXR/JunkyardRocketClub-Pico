using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
namespace JunkyardRocketClub
{
    // Reversible scene dressing. The authored environment and its asset files remain intact.
    public sealed class WorkshopLookDevelopment:MonoBehaviour
    {
        WorkshopSession session;readonly List<Material> ownedMaterials=new List<Material>();readonly List<Mesh> ownedMeshes=new List<Mesh>();
        readonly Dictionary<Material,Material> finishes=new Dictionary<Material,Material>();
        DepthOfField depth;bool flightFocus,previousDepthActive;
        public bool FlightFocus=>flightFocus;
        public void SetFlightFocus(bool value)
        {if(value==flightFocus)return;flightFocus=value;if(depth==null)return;if(value){previousDepthActive=depth.active;depth.active=false;}else depth.active=previousDepthActive;}
        public int RoundedRockCount {get;private set;}
        public int RoundedPlantCount {get;private set;}
        public void Setup(WorkshopSession owner){session=owner;}
        void Start()
        {
            if(!session)return;
            RenderSettings.ambientSkyColor=new Color(.67f,.80f,.86f);RenderSettings.ambientEquatorColor=new Color(.65f,.70f,.61f);RenderSettings.ambientGroundColor=new Color(.43f,.48f,.32f);
            RenderSettings.fogColor=new Color(.76f,.87f,.89f);RenderSettings.fogStartDistance=38;RenderSettings.fogEndDistance=150;
            if(RenderSettings.skybox){RenderSettings.skybox.SetColor("_Top",new Color(.28f,.62f,.87f));RenderSettings.skybox.SetColor("_Horizon",new Color(.80f,.89f,.87f));}
            if(RenderSettings.sun){RenderSettings.sun.intensity=1.55f;RenderSettings.sun.color=new Color(1,.96f,.85f);RenderSettings.sun.shadowStrength=.62f;RenderSettings.sun.shadowNormalBias=.08f;}
            var volume=GetComponent<Volume>();if(volume&&volume.profile)
            {volume.profile.TryGet<DepthOfField>(out depth);if(volume.profile.TryGet<ColorAdjustments>(out var grade)){grade.contrast.Override(0);grade.saturation.Override(9);grade.postExposure.Override(.20f);}if(volume.profile.TryGet<Tonemapping>(out var tone))tone.mode.Override(TonemappingMode.Neutral);if(volume.profile.TryGet<Bloom>(out var bloom))bloom.intensity.Override(session.rig.touch?.035f:.09f);}
            ReplaceRocks();ReplacePlants();RefineMaterials();
            gameObject.AddComponent<WorkshopWorldEnvironment>().Setup(session);
            if(session.rig.touch)MobileReflection();
        }
        void MobileReflection()
        {
            var go=new GameObject("Shared mobile PBR reflection");go.transform.SetParent(transform,false);go.transform.position=new Vector3(0,2.0f,2.5f);
            var reflection=go.AddComponent<WorkshopEnvironmentReflection>();reflection.resolution=64;reflection.size=new Vector3(12,8,14);reflection.intensity=.9f;
        }
        void ReplaceRocks()
        {
            var stoneMaterial=WorkshopArt.Material(new Color(.65f,.69f,.65f));stoneMaterial.SetFloat("_Smoothness",.22f);ownedMaterials.Add(stoneMaterial);
            var temporary=GameObject.CreatePrimitive(PrimitiveType.Sphere);var rockMesh=Instantiate(temporary.GetComponent<MeshFilter>().sharedMesh);Destroy(temporary);rockMesh.name="Smooth weathered stone";
            var vertices=rockMesh.vertices;for(int i=0;i<vertices.Length;i++){var p=vertices[i];float noise=1+.07f*Mathf.Sin(p.x*14+p.z*9)*Mathf.Cos(p.y*11);p*=noise;p.y=Mathf.Max(-.43f,p.y);vertices[i]=p;}rockMesh.vertices=vertices;rockMesh.RecalculateNormals();rockMesh.RecalculateBounds();ownedMeshes.Add(rockMesh);
            foreach(var original in GetComponentsInChildren<Transform>(true).Where(t=>t.name.StartsWith("Kenney nature/stone_")).ToArray())
            {var bounds=WorkshopArt.VisibleModelBounds(original.gameObject);var go=new GameObject("Rounded shore stone");go.transform.SetParent(transform,false);go.transform.position=bounds.center;go.transform.localScale=bounds.size;go.AddComponent<MeshFilter>().sharedMesh=rockMesh;var renderer=go.AddComponent<MeshRenderer>();renderer.sharedMaterial=stoneMaterial;WorkshopLakeSurface.SeatShoreRock(go.transform,renderer.bounds);original.gameObject.SetActive(false);RoundedRockCount++;}
        }
        void ReplacePlants()
        {
            var leaf=WorkshopPolishedArt.Lathe("Rounded leaf",12,8,t=>new Vector2(Mathf.Sin(t*Mathf.PI)*.5f,t-.5f));ownedMeshes.Add(leaf);
            var clusters=new Mesh[3];var materials=new Material[3];
            for(int variant=0;variant<3;variant++)
            {
                var pieces=new CombineInstance[7];
                for(int i=0;i<7;i++)
                {float angle=(i*137.5f+variant*31)*Mathf.Deg2Rad;var position=new Vector3(Mathf.Cos(angle)*.22f,i==6?.55f:.35f,Mathf.Sin(angle)*.22f);var rotation=Quaternion.Euler(Mathf.Sin(angle)*30,i*137.5f,Mathf.Cos(angle)*28);pieces[i]=new CombineInstance{mesh=leaf,transform=Matrix4x4.TRS(position,rotation,new Vector3(.36f,i==6?.9f:.7f,.20f))};}
                clusters[variant]=new Mesh{name="Sculpted round foliage "+variant};clusters[variant].CombineMeshes(pieces);clusters[variant].RecalculateBounds();ownedMeshes.Add(clusters[variant]);
                materials[variant]=WorkshopArt.Material(Color.Lerp(new Color(.24f,.48f,.14f),new Color(.48f,.67f,.22f),variant*.4f));materials[variant].SetFloat("_Smoothness",.24f);ownedMaterials.Add(materials[variant]);
            }
            var originals=GetComponentsInChildren<Transform>(true).Where(t=>t.name.StartsWith("Kenney nature/plant_")||t.name.StartsWith("Garden border planting")||t.name=="Potted workshop greenery").ToArray();
            foreach(var original in originals)
            {
                var bounds=WorkshopArt.VisibleModelBounds(original.gameObject);if(bounds.size.y<.08f)continue;int variant=RoundedPlantCount%3;var mesh=clusters[variant];var shape=new GameObject("Rounded herb cluster");shape.transform.SetParent(transform,false);var size=bounds.size;
                shape.transform.localScale=new Vector3(size.x/mesh.bounds.size.x,size.y/mesh.bounds.size.y,size.z/mesh.bounds.size.z);shape.transform.position=bounds.center-Vector3.Scale(mesh.bounds.center,shape.transform.localScale);shape.AddComponent<MeshFilter>().sharedMesh=mesh;shape.AddComponent<MeshRenderer>().sharedMaterial=materials[variant];original.gameObject.SetActive(false);RoundedPlantCount++;
            }
        }
        // Keep the original tree meshes, placement and materials authored in the scene.
        static bool IsAuthoredTree(Transform node)
        {
            for(;node;node=node.parent)
                if(node.name.StartsWith("LayeredPine")||node.name.StartsWith("Kenney nature/tree_"))return true;
            return false;
        }
        void RefineMaterials()
        {
            var glass=Resources.Load<Material>("Polish/GlassPET");
            foreach(var renderer in GetComponentsInChildren<MeshRenderer>(true))
            {
                if(renderer.GetComponent<TMPro.TMP_Text>()||renderer.GetComponentInParent<WorkshopPart>()||IsAuthoredTree(renderer.transform))continue;var materials=renderer.sharedMaterials;bool changed=false;
                for(int i=0;i<materials.Length;i++)
                {
                    var original=materials[i];if(!original)continue;
                    if(glass&&(original.name.Contains("GlassBottle")||original.shader.name.Contains("GlassBottle"))){materials[i]=glass;changed=true;continue;}
                    if(!original.shader.name.Contains("Soft Cartoon"))continue;
                    if(!finishes.TryGetValue(original,out var material))
                    {material=new Material(original){name="Daylight "+original.name};var color=original.color;Color.RGBToHSV(color,out var h,out var s,out var v);material.color=Color.HSVToRGB(h,Mathf.Clamp01(s*.96f),Mathf.Clamp01(v*1.07f));material.enableInstancing=true;finishes[original]=material;ownedMaterials.Add(material);}
                    materials[i]=material;changed=true;
                }
                if(changed)renderer.sharedMaterials=materials;
            }
        }
        void OnDestroy(){foreach(var material in ownedMaterials)if(material)Destroy(material);foreach(var mesh in ownedMeshes)if(mesh)Destroy(mesh);}
    }
}
