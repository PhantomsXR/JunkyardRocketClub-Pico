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
        static bool AssemblyKey(string key)=>key=="unsnap"||key.StartsWith("snap",StringComparison.Ordinal);
        public SpatialAssemblyFeedback BeginSpatialAssembly(Vector3 point,Color tint,RocketPartDefinition part=null,XRNode? hand=null,bool reduced=false)
        {var scope=new SpatialAssemblyFeedback(this,assemblyFeedback,point,tint,part,hand,reduced);assemblyFeedback=scope;return scope;}
        public sealed class SpatialAssemblyFeedback:IDisposable
        {
            readonly FeedbackDirector owner;readonly SpatialAssemblyFeedback previous;readonly Vector3 point;readonly Color tint;readonly XRNode? hand;readonly bool reduced;readonly string fallback;
            string pending;float pitch=1;bool committed,disposed;
            internal SpatialAssemblyFeedback(FeedbackDirector owner,SpatialAssemblyFeedback previous,Vector3 point,Color tint,RocketPartDefinition part,XRNode? hand,bool reduced)
            {this.owner=owner;this.previous=previous;this.point=point;this.tint=tint;this.hand=hand;this.reduced=reduced;fallback=!part?"unsnap":owner.AssemblyCue(part);}
            internal void Record(string key,float value){if(pending!=null)return;pending=key;pitch=value;}
            public void Commit(){committed=true;}
            public void Dispose()
            {
                if(disposed)return;disposed=true;owner.assemblyFeedback=previous;if(!committed)return;
                if(previous!=null){previous.Record(pending??fallback,pitch);return;}
                owner.spatialAssemblyFlush=true;owner.reducedAssemblyFlush=reduced;owner.assemblyFlushTint=tint;
                try{owner.SpatialAssemblyCount++;owner.LastSpatialAssemblyPoint=point;owner.Play(fallback=="unsnap"?pending??fallback:fallback,point,hand,pitch);}
                finally{owner.spatialAssemblyFlush=false;owner.reducedAssemblyFlush=false;}
            }
        }
    }
}
