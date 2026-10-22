using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
namespace JunkyardRocketClub
{
    public sealed class WorkshopAssemblyOutline:MonoBehaviour
    {
        WorkshopPart part;Transform source;readonly List<GameObject> hulls=new List<GameObject>();
        public void Show(WorkshopPart selected)
        {
            if(selected==part&&selected&&selected.Visual==source)return;
            foreach(var hull in hulls)if(hull){hull.SetActive(false);Destroy(hull);}hulls.Clear();part=selected;source=selected?selected.Visual:null;
            if(!source||!WorkshopAssets.Active.assemblyOutlineMaterial)return;
            foreach(var filter in source.GetComponentsInChildren<MeshFilter>())
            {
                if(!filter.sharedMesh||filter.name.Contains("water",System.StringComparison.OrdinalIgnoreCase))continue;
                var hull=new GameObject("Selected silhouette");hull.transform.SetParent(filter.transform,false);hull.AddComponent<MeshFilter>().sharedMesh=filter.sharedMesh;
                var renderer=hull.AddComponent<MeshRenderer>();var materials=new Material[filter.sharedMesh.subMeshCount];for(int i=0;i<materials.Length;i++)materials[i]=WorkshopAssets.Active.assemblyOutlineMaterial;
                renderer.sharedMaterials=materials;renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;hulls.Add(hull);
            }
        }
        void OnDestroy(){foreach(var hull in hulls)if(hull)Destroy(hull);}
    }
}
