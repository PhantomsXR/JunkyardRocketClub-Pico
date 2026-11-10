using UnityEngine;
namespace JunkyardRocketClub
{
    [RequireComponent(typeof(AudioSource))]
    public sealed class WorkshopAmbience:MonoBehaviour
    {
        public AudioClip clip;
        AudioSource source;WorkshopSession session;
        void Start()
        {
            source=GetComponent<AudioSource>();source.clip=clip;source.loop=true;source.playOnAwake=false;
            source.spatialBlend=.7f;source.rolloffMode=AudioRolloffMode.Linear;source.minDistance=6;source.maxDistance=45;
            source.volume=0;if(clip)source.Play();
        }
        void Update()
        {
            if(!session)session=FindAnyObjectByType<WorkshopSession>();
            if(!source)return;
            if(session&&session.IsPaused){source.Pause();return;}source.UnPause();
            float target=session&&session.feedback?session.feedback.soundVolume*.23f*(session.feedback.Flight?session.feedback.Flight.AmbienceGain:1):0;
            if(session&&session.feedback.RoomMix)target*=session.feedback.RoomMix.AmbienceGain;
            if(session&&session.feedback.soundVolume<=0)source.volume=0;else source.volume=Mathf.MoveTowards(source.volume,target,Time.unscaledDeltaTime*.8f);
        }
    }
}
