using TMPro;
using UnityEngine;
namespace JunkyardRocketClub
{
    // Curve the notice inside the existing rotation annulus, keeping all glyphs on its horizontal plane.
    public sealed class XRRingNotice:MonoBehaviour
    {
        TMP_Text text;
        public void Setup(TMP_Text value){text=value;text.OnPreRenderText+=Curve;text.SetVerticesDirty();}
        void Curve(TMP_TextInfo info)
        {
            const float radius=236;
            for(int i=0;i<info.characterCount;i++)
            {
                var letter=info.characterInfo[i];if(!letter.isVisible)continue;var vertices=info.meshInfo[letter.materialReferenceIndex].vertices;int index=letter.vertexIndex;
                float x=(vertices[index].x+vertices[index+2].x)*.5f,baseline=letter.baseLine,angle=Mathf.Clamp(x/radius,-1.25f,1.25f),c=Mathf.Cos(angle),s=Mathf.Sin(angle);
                var centre=new Vector3(Mathf.Sin(angle)*radius,-Mathf.Cos(angle)*radius,0);
                for(int j=0;j<4;j++){var delta=vertices[index+j]-new Vector3(x,baseline,0);vertices[index+j]=centre+new Vector3(delta.x*c-delta.y*s,delta.x*s+delta.y*c,delta.z);}
            }
        }
        void OnDestroy(){if(text)text.OnPreRenderText-=Curve;}
    }
}
