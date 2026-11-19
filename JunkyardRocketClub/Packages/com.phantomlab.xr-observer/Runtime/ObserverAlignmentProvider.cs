using UnityEngine;
namespace XRObserver
{
    public abstract class ObserverAlignmentProvider:MonoBehaviour
    {
        public string referenceId="shared-reference";public bool horizontalOnly;
        [SerializeField] ObserverReferenceProfile referenceProfile;
        ObserverReferenceProfile resolvedProfile;
        ObserverReferenceIdentity resolvedIdentity;
        public ObserverReferenceProfile ReferenceProfile => referenceProfile;

        public virtual ObserverReferenceIdentity ReferenceIdentity
        {
            get
            {
                if (!referenceProfile) return new ObserverReferenceIdentity(referenceId, null);
                if (referenceProfile != resolvedProfile)
                {
                    if (!referenceProfile.TryGetIdentity(out resolvedIdentity))
                        throw new System.InvalidOperationException("Invalid observer reference profile");
                    resolvedProfile = referenceProfile;
                }
                return resolvedIdentity;
            }
        }

        public void SetReferenceProfile(ObserverReferenceProfile profile)
        {
            if (profile && !profile.TryGetIdentity(out _))
                throw new System.ArgumentException("Invalid observer reference profile", nameof(profile));
            referenceProfile = profile;
            resolvedProfile = null;
            ResetReference();
        }

        public StableObserverReference Alignment{get;}=new StableObserverReference();
        public bool Ready=>Alignment.Ready;
        public abstract bool TryGetObservation(out Pose pose);
        protected virtual void Update(){Alignment.HorizontalOnly=horizontalOnly;if(!Ready&&TryGetObservation(out var pose))Alignment.Observe(pose,Time.unscaledTime);}
        public virtual void ResetReference()=>Alignment.Reset();
    }

}
