using System.Linq;
using UnityEngine;

namespace JunkyardRocketClub
{
    public sealed class HeightImpactPadVisual:MonoBehaviour
    {
        Transform[] cells;bool used;
        public static void Build(GameObject root)
        {
            for(int i=0;i<4;i++)
            {
                float a=i*Mathf.PI*.5f;var at=new Vector3(Mathf.Cos(a)*.044f,0,Mathf.Sin(a)*.044f);
                WorkshopArt.Shape("Crush cell "+i,PrimitiveType.Cube,root.transform,at,new Vector3(.025f,.05f,.025f),WorkshopArt.OrangeMat);
            }
            root.AddComponent<HeightImpactPadVisual>().cells=root.transform.Cast<Transform>().ToArray();
        }
        public static void SetUsed(Transform visual,bool value)
        {
            if(!visual)return;var pad=visual.GetComponentInChildren<HeightImpactPadVisual>(true);if(!pad||pad.used==value)return;
            pad.used=value;foreach(var cell in pad.cells)if(cell)cell.localScale=new Vector3(.025f,value?.012f:.05f,.025f);
        }
    }
}
