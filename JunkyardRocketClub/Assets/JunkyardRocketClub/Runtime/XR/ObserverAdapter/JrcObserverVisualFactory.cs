using System;
using System.Linq;
using UnityEngine;
using XRObserver;
namespace JunkyardRocketClub
{
    // Rocket/Meadow visual knowledge belongs to this project, not the SDK.
    public sealed class JrcObserverVisualFactory:IObserverVisualFactory
    {
        readonly RocketPartDefinition[] catalog;readonly XRTabletopEffects effects;readonly XRWorkshopCard card;
        public JrcObserverVisualFactory(RocketPartDefinition[] catalog,XRTabletopEffects effects,XRWorkshopCard card){this.catalog=catalog;this.effects=effects;this.card=card;}
        public bool Knows(string key)=>key==JrcObserverContent.LandscapeKey||key==JrcObserverContent.AvatarKey||key==ObserverUIDocumentSource.VisualKey||key==ObserverLineFrame.VisualKey||catalog.Any(d=>d.id==key);
        public ObserverVisualInstance Create(ObserverEntityState state,Transform parent)
        {
            if(state.visualKey==JrcObserverContent.LandscapeKey)return Landscape(parent);
            if(state.visualKey==JrcObserverContent.AvatarKey)return Avatar(state,parent);
            if(state.visualKey==ObserverUIDocumentSource.VisualKey)return ObserverImageVisual.Create(parent);
            if(state.visualKey==ObserverLineFrame.VisualKey)return ObserverLineFrame.Create(parent);
            var part=JsonUtility.FromJson<JrcObservedPart>(state.payload);if(part==null||!part.Valid(catalog))throw new ArgumentException("Invalid rocket visual state");
            var definition=catalog.First(d=>d.id==state.visualKey);var root=new GameObject("Observed · "+state.id).transform;root.SetParent(parent,false);
            if(part.pickup)XRPartGeometry.CreatePickup(definition,root,part.quantity);
            else XRPartGeometry.CreateRecorded(definition,new Multiplayer.HeightMatchTrack{parentDefinitionId=part.parentDefinitionId,mountHeight=part.mountHeight,mountRadius=part.mountRadius},catalog,root);
            if(part.reinforced)WorkshopPolishedArt.AppliedReinforcement(definition,root);StripInteraction(root.gameObject);
            WorkshopBottleLiquid water=null;ParticleSystem jet=null;Vector3 jetLocal=default;
            if(definition.kind==PartKind.Bottle&&!part.pickup){var go=new GameObject("Observed water");go.transform.SetParent(root,false);water=go.AddComponent<WorkshopBottleLiquid>();water.SetupPlayback(definition.height,WorkshopPolishedArt.BottleRadius(definition)*.965f);}
            if(definition.kind==PartKind.Nozzle){jet=effects.CreateJet(parent);var bounds=XRPartGeometry.BoundsIn(root.gameObject,root);jetLocal=new Vector3(bounds.center.x,bounds.min.y,bounds.center.z);}
            return new ObserverVisualInstance
            {
                Root=root,
                ApplyState=json=>
                {
                    var p=JsonUtility.FromJson<JrcObservedPart>(json);if(p==null||!p.Valid(catalog))throw new ArgumentException("Invalid rocket visual state");if(water)water.SetPlaybackFraction(p.liquid);
                    if(jet)
                    {
                        var emission=jet.emission;emission.rateOverTime=p.jetRate;var main=jet.main;float size=Mathf.Abs(root.localScale.x)/.15f,energy=Mathf.Sqrt(Mathf.InverseLerp(60,160,p.jetRate));main.startSize=new ParticleSystem.MinMaxCurve(.0015f*size,.003f*size);
                        main.startSpeed=p.jetRate>40?new ParticleSystem.MinMaxCurve(Mathf.Lerp(.25f,.45f,energy)*size,Mathf.Lerp(.5f,.95f,energy)*size):new ParticleSystem.MinMaxCurve(.1f*size,.4f*size);
                        if(p.jetRate>0&&!jet.isPlaying)jet.Play();else if(p.jetRate<=0&&jet.isPlaying)jet.Stop(true,ParticleSystemStopBehavior.StopEmitting);
                    }
                },
                AfterPose=()=>{if(jet)jet.transform.SetPositionAndRotation(root.TransformPoint(jetLocal),Quaternion.LookRotation(-root.up));},
                VisibilityChanged=active=>{if(jet)jet.gameObject.SetActive(active);},
                DisposeExtras=()=>{if(jet){jet.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);UnityEngine.Object.Destroy(jet.gameObject);}}
            };
        }
        ObserverVisualInstance Avatar(ObserverEntityState state,Transform parent)
        {
            var value=JsonUtility.FromJson<JrcObservedAvatar>(state.payload);if(value?.Valid()!=true)throw new ArgumentException("Invalid avatar state");
            var prefab=XRAvatarCatalog.Active?.Resolve(value.pose.avatarId)?.prefab;if(!prefab)throw new ArgumentException("Missing observer avatar prefab");
            var root=UnityEngine.Object.Instantiate(prefab,parent);StripInteraction(root);var avatar=root.GetComponent<XRTabletopAvatar>();
            if(avatar.nameTag)root.AddComponent<JrcObserverAvatarLabel>().Setup(avatar.nameTag);
            return new ObserverVisualInstance{Root=root.transform,ApplyState=json=>
            {
                var next=JsonUtility.FromJson<JrcObservedAvatar>(json);if(next?.Valid()!=true)throw new ArgumentException("Invalid avatar state");
                avatar.Identity(next.name,XRSharedArenaLayout.SeatColors[next.seat-1]);avatar.SetUserLabel(next.id,Camera.main?Camera.main.transform:null);avatar.SetSpeaking(next.speaking);avatar.SetConnected(true);avatar.Apply(next.pose);
            },VisibilityChanged=active=>avatar.SetConnected(active)};
        }
        ObserverVisualInstance Landscape(Transform parent)
        {
            if(!card||!card.landscape)throw new ArgumentException("Missing observer landscape");
            var stage=UnityEngine.Object.Instantiate(card.landscape,parent).transform;StripInteraction(stage.gameObject);
            var pads=stage.GetComponentsInChildren<Transform>(true).Where(t=>t.name.StartsWith("Participant ",StringComparison.Ordinal)&&t.name.Contains("roster-controlled launch pad")).OrderBy(t=>t.name,StringComparer.Ordinal).ToArray();int hash=0;
            return new ObserverVisualInstance{Root=stage,AfterPose=()=>Shader.SetGlobalMatrix("_JRCMeadowW2L",stage.worldToLocalMatrix),ApplyState=json=>
            {
                var value=JsonUtility.FromJson<JrcObservedLandscape>(json);var seats=value?.seats??Array.Empty<int>();if(seats.Length>4||seats.Any(s=>s<1||s>4)||seats.Distinct().Count()!=seats.Length)throw new ArgumentException("Invalid landscape roster");
                int next=seats.Aggregate(1,(h,s)=>h*7+s);if(hash==next)return;hash=next;
                for(int i=0;i<pads.Length;i++)
                {
                    bool active=i<seats.Length;pads[i].gameObject.SetActive(active);if(!active)continue;
                    float angle=seats.Length==2?i*180:seats.Length==3&&i==2?270:i*90;var turn=Quaternion.Euler(0,-angle,0);var direction=turn*Vector3.back;pads[i].SetLocalPositionAndRotation(new Vector3(direction.x*.435f,0,direction.z*.355f),turn);
                    var label=pads[i].GetComponentInChildren<TMPro.TMP_Text>(true);if(label)label.text=seats[i].ToString();
                    foreach(var renderer in pads[i].GetComponentsInChildren<MeshRenderer>())if(renderer.name.Contains("Coral")){var properties=new MaterialPropertyBlock();renderer.GetPropertyBlock(properties);properties.SetColor("_BaseColor",XRSharedArenaLayout.SeatColors[seats[i]-1]);renderer.SetPropertyBlock(properties);}
                }
            }};
        }
        public static void StripInteraction(GameObject root)
        {
            foreach(var c in root.GetComponentsInChildren<Collider>(true)){c.enabled=false;UnityEngine.Object.Destroy(c);}
            foreach(var c in root.GetComponentsInChildren<Rigidbody>(true))UnityEngine.Object.Destroy(c);
            foreach(var c in root.GetComponentsInChildren<UnityEngine.XR.Interaction.Toolkit.Interactables.XRBaseInteractable>(true)){c.enabled=false;UnityEngine.Object.Destroy(c);}
        }
    }
}
