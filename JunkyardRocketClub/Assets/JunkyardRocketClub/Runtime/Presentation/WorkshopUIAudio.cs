using UnityEngine;
namespace JunkyardRocketClub
{
    public sealed partial class FeedbackDirector
    {
        readonly System.Collections.Generic.List<AudioClip> uiOwnedClips=new();
        void EnsureUICue(string key)
        {
            if(clips.TryGetValue(key,out var existing)&&existing)return;
            const int rate=24000;float duration=key=="ui-spend"?.24f:tabletopAudio&&key=="ui-apply"?.105f:tabletopAudio&&key=="ui-stow"?.11f:key=="ui-page"?.09f:.075f;var samples=new float[Mathf.CeilToInt(rate*duration)];
            float pitch=key=="ui-off"?340:key=="ui-close"?390:key=="ui-on"?640:key=="ui-apply"?720:key=="ui-swap"?540:480;
            for(int i=0;i<samples.Length;i++)
            {
                float t=i/(float)rate,u=t/duration;
                if(!tabletopAudio)
                {
                    if(key=="ui-spend"){float local=t% .12f,frequency=t<.12f?1120:840;samples[i]=.7f*Mathf.Sin(2*Mathf.PI*frequency*local)*Mathf.Sin(Mathf.PI*Mathf.Clamp01(local/.008f))*Mathf.Exp(-local*35);continue;}
                    float oldEnvelope=Mathf.Sin(Mathf.PI*u)*Mathf.Exp(-u*5);samples[i]=oldEnvelope*(Mathf.Sin(2*Mathf.PI*pitch*t)*(key=="ui-page"?.35f:.7f)+.12f*Mathf.Sin(2*Mathf.PI*pitch*1.5f*t));continue;
                }
                if(key=="ui-spend"){float local=t% .12f,frequency=t<.12f?1120:840;float attack=1-Mathf.Exp(-local*600);samples[i]=.38f*Mathf.Sin(2*Mathf.PI*frequency*local)*attack*Mathf.Exp(-local*38)*Mathf.Clamp01((.12f-local)/.018f);continue;}
                float envelope=(1-Mathf.Exp(-t*700))*Mathf.Exp(-u*6)*Mathf.Clamp01((1-u)/.18f);
                float body=Mathf.Sin(2*Mathf.PI*pitch*t)+.18f*Mathf.Sin(2*Mathf.PI*pitch*2.003f*t)*Mathf.Exp(-u*8);
                float touch=Mathf.Sin(t*rate*1.618f)*Mathf.Sin(t*rate*.713f)*Mathf.Exp(-u*24);
                samples[i]=envelope*(body*(key=="ui-page"?.22f:.38f)+touch*.035f);
            }
            var clip=AudioClip.Create(key,samples.Length,1,rate,false);clip.SetData(samples,0);clips[key]=clip;uiOwnedClips.Add(clip);
        }
        void OnDestroy(){foreach(var clip in uiOwnedClips)if(clip)Destroy(clip);}
    }
}
