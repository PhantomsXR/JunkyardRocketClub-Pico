using System;
using System.Collections.Generic;
using UnityEngine;
namespace JunkyardRocketClub
{
    // XR-owned overrides; mobile's original assets and gameplay timing are preserved.
    public sealed class XRPresentationAudioBank:ScriptableObject
    {
        public const string Resource="XRLaunchPark/Audio/PresentationAudio";
        [Serializable]public struct Cue{public string key;public AudioClip clip;}
        public AudioClip music,water,wind;public AudioClip[] birds;public Cue[] sfx;
        Dictionary<string,AudioClip> lookup;
        public bool TryCue(string key,out AudioClip clip)
        {
            if(lookup==null){lookup=new();foreach(var cue in sfx??Array.Empty<Cue>())if(cue.clip)lookup[cue.key]=cue.clip;}
            return lookup.TryGetValue(key,out clip);
        }
        void OnEnable()=>lookup=null;
    }
    public sealed partial class FeedbackDirector
    {
        XRPresentationAudioBank tabletopAudio;
        public void UseXRPresentationAudio(XRPresentationAudioBank bank)
        {
            if(tabletopAudio==bank)return;tabletopAudio=bank;
            // Boot may have created a UI cue before the MR presentation exists.
            foreach(var clip in uiOwnedClips)if(clip){clips.Remove(clip.name);UnityEngine.Object.Destroy(clip);}uiOwnedClips.Clear();
        }
        string AssemblyCue(RocketPartDefinition part)
        {
            if(tabletopAudio&&part.kind==PartKind.Tape&&tabletopAudio.TryCue("snap-tape",out _))return "snap-tape";
            return part.kind==PartKind.Connector||part.kind==PartKind.Nozzle?"snap-metal":part.kind==PartKind.Fin&&(tabletopAudio||part.id=="F01"||part.id=="F02")?"snap-paper":"snap";
        }
        string DetachmentCue(RocketPartDefinition part)
        {
            var cue=part.kind switch
            {
                PartKind.Bottle=>"unsnap-bottle",
                PartKind.Nozzle=>"unsnap-nozzle",
                PartKind.Fin=>"unsnap-fin",
                _=>"unsnap"
            };
            return tabletopAudio&&tabletopAudio.TryCue(cue,out _)?cue:"unsnap";
        }
    }
}
