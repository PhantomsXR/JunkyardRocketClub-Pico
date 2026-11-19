using UnityEngine;
using XRObserver;
namespace JunkyardRocketClub
{
    public sealed class JrcObserverPresentation:MonoBehaviour
    {
        public ObserverViewer Viewer{get;private set;}public Transform CardRoot=>Viewer?Viewer.World.ReferenceRoot:null;
        public int PartCount=>Viewer?Viewer.World.Count:0;public XRTabletopEffects Effects{get;private set;}
        public void Setup(ObserverViewer viewer,RocketPartDefinition[] parts,XRWorkshopCard card)
        {
            Viewer=viewer;Effects=gameObject.AddComponent<XRTabletopEffects>();viewer.VisualFactory=new JrcObserverVisualFactory(parts,Effects,card);viewer.Prepare();Effects.SetupObservation(CardRoot);viewer.World.VisualEvent+=Effect;
        }
        void Effect(string source,ObserverVisualEvent cue)
        {var point=Viewer.World.SourceFrame(source).TransformPoint(cue.position);if(cue.key=="WATER_CONTACT"||cue.key=="GROUND_CONTACT")Effects.EmitContact(point,cue.key=="WATER_CONTACT");else Effects.Emit(cue.key,point,cue.payload=="record");}
        void OnDestroy(){if(Viewer&&Viewer.World)Viewer.World.VisualEvent-=Effect;}
    }
}
