#ifndef JRC_LAKE_WAVES_INCLUDED
#define JRC_LAKE_WAVES_INCLUDED
   float4 _LakeImpacts[4];
   float ClubLakeWave(float2 p)
   {
    float time=_Time.y;
    float2 q=p+.35*float2(sin(p.y*.47+time*.2),sin(p.x*.35-time*.17));
    float height=.018*sin(q.x*1.12+q.y*.44-time*1.35)+.012*sin(-q.x*.65+q.y*1.67-time*1.05)+.005*sin(q.x*2.8+q.y*1.9+time*1.7);
    [unroll] for(int j=0;j<4;j++)
    {
     float4 impact=_LakeImpacts[j];float age=time-impact.z;
     if(impact.w>0&&age>=0&&age<3){float d=distance(p,impact.xy);height+=sin(d*12-age*15)*exp(-pow(d-age*1.5,2)*5)*exp(-age*1.6)*impact.w*.022;}
    }
    float r=length((p-float2(0,23))/float2(26,12.5));return height*(1-smoothstep(.74,1,r));
   }
#endif
