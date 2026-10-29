#if UNITY_EDITOR || UNITY_SERVER
using System;
using System.Linq;
using UnityEngine;
namespace JunkyardRocketClub
{
    public sealed partial class WorkshopSession
    {
        // The standard single-bottle challenge uses the real assembly poses and evaluator.
        // No Start, UI, progress/economy, transfer animation or result settlement is invoked.
        internal RocketFlight BeginVerification(SavedDesign design,RocketPartDefinition[] catalog)
        {
            if(design?.saved!=true||design.nodes==null||design.nodes.Count!=0)throw new InvalidOperationException("Unsupported verification structure");
            enabled=false;shop=gameObject.AddComponent<WorkshopShop>();shop.enabled=false;shop.catalog=catalog;
            heightWorkshop=gameObject.AddComponent<HeightWorkshop>();heightWorkshop.SetupVerification(this);
            gasId=design.gasId;fill=design.fill;pressure=design.preparedPressure;nozzleMode=design.nozzleMode;launchAngle=design.launchAngle;launchPower=design.power;
            liquid=WorkshopAssets.Active.liquids.First(l=>l.id==design.liquid);
            foreach(var piece in design.pieces.OrderBy(p=>catalog.First(d=>d.id==p.id).kind==PartKind.Bottle?0:1))
            {
                var definition=catalog.First(d=>d.id==piece.id);
                if(definition.kind==PartKind.Tape||definition.kind>=PartKind.Connector)throw new InvalidOperationException("Unsupported standard part");
                var go=Instantiate(WorkshopAssets.Active.partPrefab,transform);var part=go.GetComponent<WorkshopPart>();part.Setup(definition,this,buildPosition);
                part.enabled=false;if(part.grab)part.grab.enabled=false;
                foreach(var b in go.GetComponentsInChildren<Behaviour>(true))b.enabled=false;
                foreach(var renderer in go.GetComponentsInChildren<Renderer>(true))renderer.enabled=false;
                part.attached=true;part.slot=piece.slot;parts.Add(part);
                if(definition.kind==PartKind.Bottle){if(bottle)throw new InvalidOperationException("Multiple root bottles");bottle=part;Place(part,transform,buildPosition,Quaternion.identity,false);}
                else
                {
                    if(!bottle)throw new InvalidOperationException("Missing root bottle");
                    Vector3 position;Quaternion rotation;
                    if(definition.kind==PartKind.Fin||definition.kind==PartKind.Weight){position=piece.position;rotation=piece.rotation;}
                    else {if(FindSlot(part,true,out position,out rotation)<0)throw new InvalidOperationException("Duplicate axial part");}
                    installed.Add(part);Place(part,bottle.transform,position,rotation,true);
                }
            }
            if(!bottle)throw new InvalidOperationException("Missing root bottle");
            if(!string.IsNullOrEmpty(design.tape)){tape=catalog.First(d=>d.id==design.tape&&d.kind==PartKind.Tape);reinforced=true;}
            var stand=GetComponent<WorkshopLaunchStand>();
            if(stand&&stand.Surfaces.Length>0)
            {
                var bounds=heightWorkshop.Build.LocalBounds();float lowest=float.PositiveInfinity;
                for(int i=0;i<8;i++){var corner=bounds.center+Vector3.Scale(bounds.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1));lowest=Mathf.Min(lowest,(LaunchRotation*corner).y);}
                mountedLaunchPosition=new Vector3(0,Mathf.Max(1.1f,stand.Bounds.max.y-lowest+.025f),5.5f);
            }
            bottle.transform.SetPositionAndRotation(launchPosition,LaunchRotation);bottle.body.position=launchPosition;bottle.body.rotation=LaunchRotation;
            foreach(var part in installed)part.SyncAssemblyPose();
            CurrentReport=new FlightReport{physicsVersion=FlightReport.CurrentPhysicsVersion,design=design.Copy()};
            phase=SessionPhase.Flying;flight=new RocketFlight(Evaluate());CurrentReport.launchSpec=Evaluate();CurrentReport.launchMass=flight.CurrentMass;
            return flight;
        }
    }
}
#endif
