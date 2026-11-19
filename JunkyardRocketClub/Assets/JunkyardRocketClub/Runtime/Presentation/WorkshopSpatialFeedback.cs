using System;
using UnityEngine;
using UnityEngine.XR;
namespace JunkyardRocketClub
{
    public sealed partial class FeedbackDirector
    {
        SpatialAssemblyFeedback assemblyFeedback;bool spatialAssemblyFlush,reducedAssemblyFlush;Color assemblyFlushTint;
        public int SpatialAssemblyCount {get;private set;}public Vector3 LastSpatialAssemblyPoint {get;private set;}
        public Action<Vector3,Color,bool> SpatialAssemblyPulse;
        static bool AssemblyKey(string key)=>key.StartsWith("unsnap",StringComparison.Ordinal)||key.StartsWith("snap",StringComparison.Ordinal);
        internal void PresentXRMaterial(Vector3 point)=>Play("snap",point,null,1,0);
        internal void GrabXRMaterial(Vector3 point,XRNode? hand,bool fromMount)=>Play("grab",point,hand,1,fromMount?0:.16f);
        public SpatialAssemblyFeedback BeginSpatialAssembly(Vector3 point,Color tint,RocketPartDefinition part,XRNode? hand=null,bool reduced=false)
            =>BeginSpatialFeedback(point,tint,AssemblyCue(part),hand,reduced);
        internal SpatialAssemblyFeedback BeginSpatialDetach(Vector3 point,Color tint,RocketPartDefinition part,XRNode? hand,bool reduced)
            =>BeginSpatialFeedback(point,tint,DetachmentCue(part),hand,reduced);
        SpatialAssemblyFeedback BeginSpatialFeedback(Vector3 point,Color tint,string cue,XRNode? hand,bool reduced)
        {var scope=new SpatialAssemblyFeedback(this,assemblyFeedback,point,tint,cue,hand,reduced);assemblyFeedback=scope;return scope;}
        public sealed class SpatialAssemblyFeedback:IDisposable
        {
            readonly FeedbackDirector owner;readonly SpatialAssemblyFeedback previous;readonly Vector3 point;readonly Color tint;readonly XRNode? hand;readonly bool reduced;readonly string cue;
            float? recordedPitch;bool committed,disposed;
            internal SpatialAssemblyFeedback(FeedbackDirector owner,SpatialAssemblyFeedback previous,Vector3 point,Color tint,string cue,XRNode? hand,bool reduced)
            {this.owner=owner;this.previous=previous;this.point=point;this.tint=tint;this.hand=hand;this.reduced=reduced;this.cue=cue;}
            internal void Record(float pitch)=>recordedPitch??=pitch;
            public void Commit(){committed=true;}
            public void Dispose()
            {
                if(disposed)return;disposed=true;owner.assemblyFeedback=previous;if(!committed)return;
                float pitch=recordedPitch??1;
                if(previous!=null){previous.Record(pitch);return;}
                owner.spatialAssemblyFlush=true;owner.reducedAssemblyFlush=reduced;owner.assemblyFlushTint=tint;
                try{owner.SpatialAssemblyCount++;owner.LastSpatialAssemblyPoint=point;owner.Play(cue,point,hand,pitch);}
                finally{owner.spatialAssemblyFlush=false;owner.reducedAssemblyFlush=false;}
            }
        }
    }
}
