using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
namespace JunkyardRocketClub
{
    public sealed partial class WorkshopSession
    {
        struct PartPose { public WorkshopPart part;public RocketPartDefinition definition;public Vector3 position;public Quaternion rotation;public int slot; }
        struct LoosePose {public WorkshopPart part;public Vector3 position;public Quaternion rotation;public bool kinematic,gravity,parked;}
        sealed class DesignState
        {
            public WorkshopPart bottle;public RocketPartDefinition bottleDefinition,tape;public RocketLiquidDefinition liquid;
            public float fill,power,angle;public readonly List<PartPose> pieces=new List<PartPose>();
            public readonly List<LoosePose> loose=new List<LoosePose>();
        }
        readonly List<DesignState> history=new List<DesignState>();
        public bool CanUndo=>CanEdit&&(!inspection||!inspection.Pending)&&history.Count>0&&!parts.Exists(p=>p.IsHeld);
        public bool CanReset=>CanEdit&&(!inspection||!inspection.Pending)&&bottle&&!parts.Exists(p=>p.IsHeld);
        // A pour or continuous grab gesture records its starting design once.
        public void BeginDesignEdit()
        {
            if(restoring||touchEditing||!CanEdit)return;
            var state=new DesignState{bottle=bottle,bottleDefinition=bottle?bottle.definition:null,tape=tape,liquid=liquid,fill=fill,power=launchPower,angle=launchAngle};
            foreach(var p in installed)state.pieces.Add(new PartPose{part=p,definition=p.definition,position=p.assemblyPosition,rotation=p.assemblyRotation,slot=p.slot});
            foreach(var p in parts)if(p.workbenchLoose&&!p.attached)state.loose.Add(new LoosePose{part=p,position=p.transform.position,rotation=p.transform.rotation,kinematic=p.body.isKinematic,gravity=p.body.useGravity,parked=p.pointerParked});
            if(history.Count>=24)history.RemoveAt(0);history.Add(state);
        }
        public void UndoDesign(XRNode? hand=null)
        {
            if(!CanUndo)return;
            var state=history[history.Count-1];history.RemoveAt(history.Count-1);
            inspection?.StopPresentationMoves();
            restoring=true;
            try
            {
                ClearAssembly();fill=state.fill;launchPower=state.power;launchAngle=state.angle;liquid=state.liquid;
                if(state.bottle)
                {
                    bottle=state.bottle;bottle.ChangeDefinition(state.bottleDefinition);bottle.attached=true;Place(bottle,transform,buildPosition,Quaternion.identity,false);
                    foreach(var pose in state.pieces)
                    {if(!pose.part)continue;pose.part.ChangeDefinition(pose.definition);pose.part.attached=true;pose.part.slot=pose.slot;installed.Add(pose.part);Place(pose.part,bottle.transform,pose.position,pose.rotation,true);}
                    if(state.tape){reinforced=true;tape=state.tape;WorkshopArt.Shape("Reinforced seam",PrimitiveType.Cylinder,bottle.transform,new Vector3(0,-.08f,0),new Vector3(.152f,.018f,.152f),WorkshopArt.OrangeMat);}
                }
                foreach(var pose in state.loose)
                {
                    var p=pose.part;if(!p)continue;p.workbenchLoose=true;p.attached=false;p.slot=-1;p.transform.SetParent(transform,true);p.transform.SetPositionAndRotation(pose.position,pose.rotation);
                    p.body.position=pose.position;p.body.rotation=pose.rotation;p.body.isKinematic=pose.kinematic;p.body.useGravity=pose.gravity;p.body.detectCollisions=true;p.pointerParked=pose.parked;
                }
            }
            finally{restoring=false;}
            foreach(var part in parts)if(!part.attached&&part.pointerParked)WorkshopLooseLayout.Park(part);
            SaveBlueprint();RefreshUI();feedback.Play("snap",buildPosition,hand);Notify("已撤销上一步 · 自由试试另一种设计");
        }
        public void ResetDesign(XRNode? hand=null)
        {
            if(!CanReset)return;BeginDesignEdit();ClearAssembly();SaveBlueprint();RefreshUI();
            feedback.Play("vent",buildPosition,hand);Notify("零件已回到取料盘 · 可撤销这次重置");
        }
    }
}
