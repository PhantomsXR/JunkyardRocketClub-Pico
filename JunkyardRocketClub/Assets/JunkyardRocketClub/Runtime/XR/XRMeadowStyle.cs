using UnityEngine;

namespace JunkyardRocketClub
{
    [CreateAssetMenu(menuName="Junkyard Rocket Club/XR/Meadow Style")]
    public sealed class XRMeadowStyle:ScriptableObject
    {
        [Header("草地与地面")]
        public Color ground=new Color(.43f,.58f,.36f),root=new Color(.30f,.46f,.25f),tip=new Color(.65f,.76f,.42f);
        [Header("树冠渐变 · 阴影 / 中间色 / 日照")]
        public Color foliageShade=new Color(.18f,.34f,.23f),foliageMid=new Color(.37f,.56f,.32f),foliageLight=new Color(.65f,.75f,.45f);
        [Header("蓬松地被 · 重建场景后更新网格")]
        [Range(100,1400)]public int coverClumps=900;
        public Vector2 coverWidth=new Vector2(.040f,.066f);
        public Vector2 coverHeight=new Vector2(.006f,.015f);
        [Range(.65f,1.05f)]public float edgeFadeStart=.84f;
        [Range(1.06f,1.28f)]public float edgeFadeEnd=1.18f;
        [Header("统一风场")]
        public Vector2 windDirection=new Vector2(.8f,.4f);
        [Range(0,.025f)]public float grassWind=.006f;
        [Range(0,5)]public float windSpeed=1.1f;
        [Range(0,.04f)]public float treeWind=.008f;
        [Range(.01f,.12f)]public float handPush=.045f;
        [Header("画质")]
        [Range(0,24000)]public int bladeCount=2400;
        [Range(.001f,.012f)]public float bladeWidth=.0018f;
        public Vector2 bladeHeight=new Vector2(.003f,.009f);
        public Texture2D windNoise;
        void OnValidate()
        {
            bladeHeight.x=Mathf.Max(.001f,bladeHeight.x);bladeHeight.y=Mathf.Max(bladeHeight.x,bladeHeight.y);
            if(windDirection.sqrMagnitude<.001f)windDirection=Vector2.right;
        }
    }
}
