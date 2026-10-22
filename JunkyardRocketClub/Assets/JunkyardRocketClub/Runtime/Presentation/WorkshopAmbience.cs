using UnityEngine;
namespace JunkyardRocketClub
{
    [RequireComponent(typeof(AudioSource))]
    public sealed class WorkshopAmbience:MonoBehaviour
    {
        public AudioClip clip;
        AudioSource source;WorkshopSession session;float timer;
        void Start()
        {
            source=GetComponent<AudioSource>();source.clip=clip;source.loop=true;source.playOnAwake=false;
            source.spatialBlend=.7f;source.rolloffMode=AudioRolloffMode.Linear;source.minDistance=6;source.maxDistance=45;
            source.volume=0;if(clip)source.Play();
        }
        void Update()
        {
            timer+=Time.unscaledDeltaTime;if(timer<.2f)return;timer=0;
            if(!session)session=FindAnyObjectByType<WorkshopSession>();
            if(source)source.volume=session&&session.feedback?session.feedback.soundVolume*.32f*(session.feedback.Flight?session.feedback.Flight.AmbienceGain:1):0;
        }
    }
}
