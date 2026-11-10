using System.Collections.Generic;
using UnityEngine;
using MicahW.PointGrass;

namespace JunkyardRocketClub
{
    public sealed partial class XRMeadowField
    {
        public XRMeadowStyle style;
        public PointGrassRenderer pointGrass;
        public Material pointMaterial;
        public MeshRenderer fluffyCover;
        public Renderer[] ghibliFoliage;
        MaterialPropertyBlock foliageProperties;
        readonly Vector4[] sharedContacts=new Vector4[9];
        readonly List<XRTabletopAvatar> meadowAvatars=new List<XRTabletopAvatar>(3);
        float nextAvatarRefresh;
        void UpdateVegetation()
        {
            if(!style)return;
            bool sparse=fluffyCover&&fluffyCover.sharedMaterial&&fluffyCover.sharedMaterial.shader.name=="JRC/XR/Sparse Ground Grass";
            bool rejectedFur=fluffyCover&&fluffyCover.sharedMaterial&&fluffyCover.sharedMaterial.shader.name=="JRC/XR/Short Pile Fur";
            if(!pointGrass&&!sparse&&!rejectedFur){grassRenderer.enabled=true;return;}
            bool supported=SystemInfo.supportsInstancing&&SystemInfo.graphicsShaderLevel>=45;
            bool useFallback=!supported&&!sparse&&!rejectedFur;
            if(grassRenderer.enabled!=useFallback)grassRenderer.enabled=useFallback;
            bool usePoints=supported&&!sparse&&!rejectedFur;
            if(pointGrass&&pointGrass.enabled!=usePoints)pointGrass.enabled=usePoints;
            bool showCover=sparse?SystemInfo.graphicsShaderLevel>=35:supported&&!rejectedFur;
            if(fluffyCover&&fluffyCover.enabled!=showCover)fluffyCover.enabled=showCover;
            if(usePoints&&pointGrass&&pointGrass.pointCount!=style.bladeCount){pointGrass.pointCount=style.bladeCount;pointGrass.BuildPoints();}
            for(int i=0;i<3;i++)sharedContacts[i]=contacts[i];
            if(table&&Time.unscaledTime>=nextAvatarRefresh)
            {nextAvatarRefresh=Time.unscaledTime+.5f;meadowAvatars.Clear();table.GetComponentsInChildren(true,meadowAvatars);}
            int slot=3;
            void Hand(Transform hand)
            {
                if(slot>=sharedContacts.Length)return;bool tracked=hand&&hand.gameObject.activeInHierarchy;
                var p=tracked?hand.position:Vector3.zero;sharedContacts[slot++]=new Vector4(p.x,p.y,p.z,tracked?interactionRadius:0);
            }
            foreach(var avatar in meadowAvatars)
            {
                if(!avatar)continue;
                Hand(avatar.leftHand);Hand(avatar.rightHand);
            }
            while(slot<sharedContacts.Length)sharedContacts[slot++]=Vector4.zero;
            float motion=table&&table.Session.progress.data.uiReduceMotion?0:1;
            Shader.SetGlobalVectorArray("_JRCMeadowContacts",sharedContacts);Shader.SetGlobalVectorArray("_JRCMeadowPads",pads);
            Shader.SetGlobalFloat("_JRCMeadowTime",previewTime<0&&table&&table.Weather&&table.Weather.LocalWind.sqrMagnitude>.01f?table.Weather.PresentationTime:previewTime);Shader.SetGlobalFloat("_JRCMeadowMotion",motion);
            if(arena&&arena.landscapeCenter)Shader.SetGlobalMatrix("_JRCMeadowW2L",arena.landscapeCenter.worldToLocalMatrix);
            Shader.SetGlobalVector("_JRCGroundcoverParams",new Vector4(style.edgeFadeStart,style.edgeFadeEnd,style.coverHeight.y,style.handPush));
            var direction=arena&&arena.landscapeCenter?arena.landscapeCenter.TransformDirection(new Vector3(style.windDirection.x,0,style.windDirection.y)).normalized:new Vector3(style.windDirection.x,0,style.windDirection.y).normalized;
            if(table&&table.Weather&&table.Weather.LocalWind.sqrMagnitude>.01f)direction=table.Layout.playSpaceAnchor.TransformDirection(table.Weather.LocalWind).normalized;
            float weatherWind=table&&table.Weather?table.Weather.WindMotion:1;
            float treeAmplitude=Mathf.Max(.000001f,style.treeWind*motion*weatherWind);
            Shader.SetGlobalVector("_Growth_WindSettings",new Vector4(direction.x*treeAmplitude,direction.z*treeAmplitude,style.windSpeed,2));
            Shader.SetGlobalTexture("_Growth_WindNoise",style.windNoise);
            Shader.SetGlobalVector("_Growth_WindNoise_ST",new Vector4(1,1,0,0));
            foliageProperties??=new MaterialPropertyBlock();
            foliageProperties.SetFloat("_WindJitter",style.treeWind*12*motion*weatherWind);
            foliageProperties.SetFloat("_RotationSpeed",.03f*motion);foliageProperties.SetFloat("_RotationScrollSpeed",.04f*motion);foliageProperties.SetFloat("_WindScroll",.5f*motion);
            if(ghibliFoliage!=null)foreach(var renderer in ghibliFoliage)if(renderer)renderer.SetPropertyBlock(foliageProperties);
        }
        // A small mesh surface carries density/length data into the vendor's triangle sampler.
        // Lake, walking paths, clubhouse and the feather's outer edge are absent from the sampler.
        public static Mesh BuildMeadowDistribution(Bounds clubhouse)
        {
            const int nx=96,nz=80;var vertices=new List<Vector3>();var colors=new List<Color>();var uv=new List<Vector2>();var indices=new List<int>();
            for(int iz=0;iz<nz;iz++)for(int ix=0;ix<nx;ix++)
            {
                float x=-.73f+(ix+.5f)*1.46f/nx,z=-.59f+(iz+.5f)*1.18f/nz;
                float radius=new Vector2(x/.59f,z/.475f).magnitude,lake=new Vector2(x/.315f,z/.238f).magnitude,path=new Vector2(x/.405f,z/.315f).magnitude;
                if(radius>1.23f||lake<1.17f||Mathf.Abs(path-1)<.065f||clubhouse.Contains(new Vector3(x,clubhouse.center.y,z)))continue;
                float feather=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.95f,1.24f,radius));
                float patch=Mathf.PerlinNoise(x*5.8f+12,z*5.8f+4),density=feather*Mathf.Lerp(.22f,1,Mathf.SmoothStep(.25f,.75f,patch));
                if(density<.04f)continue;
                float height=radius<.985f?.029f:radius<1.035f?Mathf.Lerp(.0282f,.024f,Mathf.InverseLerp(.985f,1.035f,radius)):radius<1.12f?Mathf.Lerp(.024f,.012f,Mathf.InverseLerp(1.035f,1.12f,radius)):Mathf.Lerp(.012f,.002f,Mathf.InverseLerp(1.12f,1.24f,radius));
                int start=vertices.Count;float sx=1.46f/nx*.5f,sz=1.18f/nz*.5f;
                foreach(var offset in new[]{new Vector2(-sx,-sz),new Vector2(sx,-sz),new Vector2(-sx,sz),new Vector2(sx,sz)})
                {vertices.Add(new Vector3(x+offset.x,height,z+offset.y));colors.Add(new Color(density,Mathf.Lerp(.35f,1,patch)*Mathf.Lerp(.35f,1,feather),0,1));uv.Add(new Vector2(x/.59f,z/.475f));}
                indices.AddRange(new[]{start,start+2,start+1,start+1,start+2,start+3});
            }
            var mesh=new Mesh{name="Meadow · vendor distribution surface"};mesh.SetVertices(vertices);mesh.SetColors(colors);mesh.SetUVs(0,uv);mesh.SetTriangles(indices,0);mesh.RecalculateNormals();mesh.RecalculateBounds();return mesh;
        }
        public static Mesh BuildMeadowBlade()
        {
            var mesh=new Mesh{name="Meadow · curved opaque blade"};var vertices=new List<Vector3>();var uv=new List<Vector2>();
            for(int i=0;i<3;i++)for(int edge=0;edge<2;edge++)
            {float t=i/3f;vertices.Add(new Vector3((edge==0?-.5f:.5f)*(1-t*.72f),t,t*t*.22f));uv.Add(new Vector2(edge,t));}
            vertices.Add(new Vector3(.06f,1,.24f));uv.Add(new Vector2(.5f,1));mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.SetTriangles(new[]{0,2,1,1,2,3,2,4,3,3,4,5,4,6,5},0);mesh.RecalculateNormals();mesh.RecalculateBounds();return mesh;
        }
    }
}
