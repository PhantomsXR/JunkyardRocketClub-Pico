using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace XRObserver
{
    public sealed class ObserverPublisher:MonoBehaviour
    {
        public ObserverSceneSource sceneSource;public string SourceId=>source;
        public void SetSourceId(string id){if(!ObserverProtocol.Identifier(id))throw new ArgumentException("Invalid source identity");if(source==id)return;source=id;RestartStream();}
        public ObserverAlignmentProvider alignment;public Transform virtualReference;
        public bool publishSourceWorld;
        // Optional application content axes for an explicit card-direction view.
        public Transform orientationReference;
        public ObservableEntity[] entities=Array.Empty<ObservableEntity>();
        readonly List<(float time,ObserverVisualEvent value)> cues=new List<(float,ObserverVisualEvent)>();
        string source=Guid.NewGuid().ToString("N"),stream=Guid.NewGuid().ToString("N");int sequence,eventSequence;
        public bool HasPhysicalReference=>alignment&&alignment.Ready;
        bool initializedReference;
        bool lastPhysical;
        bool lastSourceWorld;
        ObserverReferenceIdentity lastIdentity;

        public void RestartStream(){stream=Guid.NewGuid().ToString("N");sequence=eventSequence=0;cues.Clear();initializedReference=false;}

        Pose CaptureReference(out bool physical, out ObserverReferenceIdentity identity)
        {
            physical = HasPhysicalReference;
            identity = physical ? alignment.ReferenceIdentity : new ObserverReferenceIdentity("virtual-world", null);
            if (initializedReference && (physical != lastPhysical || !identity.Matches(lastIdentity) || publishSourceWorld != lastSourceWorld))
                RestartStream();

            initializedReference = true;
            lastPhysical = physical;
            lastIdentity = identity;
            lastSourceWorld = publishSourceWorld;
            if (physical) return alignment.Alignment.Pose;
            return virtualReference ? new Pose(virtualReference.position, virtualReference.rotation) : Pose.identity;
        }

        public ObserverSnapshot Capture()
        {
            var frame = CaptureReference(out var physical, out var identity);
            cues.RemoveAll(c => Time.unscaledTime-c.time>1.2f);
            var capture = publishSourceWorld ? Pose.identity : frame;
            var inverse=Quaternion.Inverse(frame.rotation);
            return new ObserverSnapshot{sourceId=source,streamId=stream,sequence=sequence++,hasCaptureTime=true,captureTime=Time.realtimeSinceStartupAsDouble,referenceId=identity.referenceId,calibrationId=identity.calibrationId,physicalReference=physical,sourceReferenceRotation=frame.rotation,sourceWorldSpace=publishSourceWorld,worldOriginPosition=inverse*(-frame.position),worldOriginRotation=inverse,hasContentOrientation=orientationReference,contentRotationInReference=orientationReference?inverse*orientationReference.rotation:Quaternion.identity,entities=entities.Where(e=>e).Select(e=>e.Capture(capture)).Concat(sceneSource?sceneSource.CaptureObserverEntities(capture):Array.Empty<ObserverEntityState>()).ToArray(),events=cues.Select(c=>c.value).ToArray()};
        }
        public void Emit(string key,Vector3 point,Quaternion rotation,string payload=null)
        {
            var frame=CaptureReference(out _,out _);var reference=publishSourceWorld?Pose.identity:frame;var cue=new ObserverVisualEvent{sequence=eventSequence++,key=key,payload=payload,position=Quaternion.Inverse(reference.rotation)*(point-reference.position),rotation=Quaternion.Inverse(reference.rotation)*rotation};
            if(!cue.Valid())throw new ArgumentException("Invalid observer visual event");if(cues.Count==ObserverProtocol.MaxEvents)cues.RemoveAt(0);cues.Add((Time.unscaledTime,cue));
        }
    }
}
