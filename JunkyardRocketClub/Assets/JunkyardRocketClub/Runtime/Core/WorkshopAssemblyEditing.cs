using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace JunkyardRocketClub
{
    public sealed partial class WorkshopSession
    {
        WorkshopPart posePart;Vector3 posePosition;Quaternion poseRotation;List<DesignState> poseHistory;
        WorkshopPart loosePosePart;Pose loosePose;bool looseGravity,looseKinematic;List<DesignState> looseHistory;
        public bool EditingLoosePose=>loosePosePart;
        public bool BeginLoosePose(WorkshopPart part)
        {
            if(!CanEdit||EditingAssemblyPose||TouchDragging||loosePosePart||part.attached||part.IsHeld)return false;
            looseHistory=new List<DesignState>(history);BeginDesignEdit();loosePosePart=part;loosePose=new Pose(part.transform.position,part.transform.rotation);looseGravity=part.body.useGravity;looseKinematic=part.body.isKinematic;touchEditing=true;return true;
        }
        public void EndLoosePose(bool cancel)
        {
            if(!loosePosePart)return;var p=loosePosePart;loosePosePart=null;touchEditing=false;
            if(cancel){p.transform.SetPositionAndRotation(loosePose.position,loosePose.rotation);p.body.position=loosePose.position;p.body.rotation=loosePose.rotation;p.body.isKinematic=looseKinematic;p.body.useGravity=looseGravity;history.Clear();history.AddRange(looseHistory);}
            looseHistory=null;
        }
        public bool EditingAssemblyPose=>posePart;
        public bool BeginAssemblyPose(WorkshopPart part)
        {
            if(!CanEdit||TouchDragging||posePart||!part||!part.attached||part==bottle||part.IsHeld)return false;
            poseHistory=new List<DesignState>(history);BeginDesignEdit();posePart=part;posePosition=part.assemblyPosition;poseRotation=part.assemblyRotation;touchEditing=true;return true;
        }
        public bool PreviewAssemblyPose(Vector3 position,Quaternion rotation)
        {
            if(!posePart||!float.IsFinite(position.sqrMagnitude)||!float.IsFinite(Quaternion.Dot(rotation,rotation))||Quaternion.Dot(rotation,rotation)<.0001f)return false;
            posePart.assemblyPosition=position;posePart.assemblyRotation=rotation.normalized;posePart.SyncAssemblyPose();return true;
        }
        public bool ValidAssemblyPose(WorkshopPart part)
        {
            if(!part||!bottle)return false;var p=part.assemblyPosition;float h=bottle.definition.height;
            if(part.definition.kind==PartKind.Nose)return Vector3.Distance(p,Vector3.up*h*.5f)<.055f;
            if(part.definition.kind==PartKind.Nozzle)return Vector3.Distance(p,Vector3.down*(h*.5f+.03f))<.055f;
            float radius=new Vector2(p.x,p.z).magnitude;
            if(radius<.045f||radius>.095f||p.y<-.42f*h||p.y>.32f*h)return false;
            foreach(var other in installed)if(other!=part&&other.definition.kind==part.definition.kind&&Vector3.Distance(other.assemblyPosition,p)<.035f)return false;
            return true;
        }
        public bool EndAssemblyPose(bool cancel)
        {
            if(!posePart)return true;
            if(!cancel&&!ValidAssemblyPose(posePart)){Notify("连接点尚未贴合瓶身，或与同类部件太近 · 可继续移动");return false;}
            var p=posePart;posePart=null;touchEditing=false;
            if(cancel){p.assemblyPosition=posePosition;p.assemblyRotation=poseRotation;history.Clear();history.AddRange(poseHistory);}
            poseHistory=null;p.SyncAssemblyPose();if(!cancel){SaveBlueprint();feedback.Play("snap",p.transform.position);}RefreshUI();return true;
        }
        public bool ReplaceAssemblyPart(WorkshopPart part,RocketPartDefinition definition)
        {
            if(heightWorkshop&&!heightWorkshop.CanAssemble)return false;
            if(!CanEdit||EditingAssemblyPose||!part||!part.attached||part.IsHeld||!definition||part.definition.kind!=definition.kind)return false;
            if(part.definition==definition)return true;
            if(heightWorkshop&&heightWorkshop.Friends&&!heightWorkshop.Friends.CanReplaceMaterial(part,definition))return false;
            if(!progress.Owns(definition)&&!IsLoan(definition)&&!progress.Buy(definition))return false;
            BeginDesignEdit();part.ChangeDefinition(definition);
            if(part==bottle)foreach(var p in installed)
            {
                var at=p.assemblyPosition;
                if(p.definition.kind==PartKind.Nose)at.y=definition.height*.5f;
                else if(p.definition.kind==PartKind.Nozzle)at.y=-definition.height*.5f-.03f;
                else at.y=Mathf.Clamp(at.y,-definition.height*.4f,definition.height*.26f);
                p.assemblyPosition=at;p.SyncAssemblyPose();
            }
            SaveBlueprint();RefreshUI();part.SnapFeedback();feedback.Play("snap",part.transform.position);return true;
        }
        public bool ReinstallInspectionPart(WorkshopPart part,Pose pose)
        {
            if(!CanEdit||!bottle||!part||part.attached||part.IsHeld)return false;
            if(installed.FindAll(p=>p.definition.kind==part.definition.kind).Count>=(part.definition.kind==PartKind.Nose||part.definition.kind==PartKind.Nozzle?1:MaxAccessoryCount)){Notify("该类部件已达当前装配上限");return false;}
            if(installed.Exists(p=>p.definition.kind==part.definition.kind&&Vector3.Distance(p.assemblyPosition,pose.position)<.035f))
            {Notify("原安装位置已有部件 · 可拿起后选择其他位置");return false;}
            BeginDesignEdit();int token=0;while(installed.Exists(p=>p.slot==token))token++;
            part.attached=true;part.slot=part.definition.kind==PartKind.Nose?100:part.definition.kind==PartKind.Nozzle?101:token;installed.Add(part);
            Place(part,bottle.transform,pose.position,pose.rotation,true);SaveBlueprint();RefreshUI();feedback.Play("snap",part.transform.position);return true;
        }
        internal bool AppendCoreFins(List<BlueprintPart> fins)
        {
            if(!CanEdit||!heightWorkshop||!heightWorkshop.CanAssemble||!bottle||fins.Count==0)return false;
            var definitions=fins.Select(fin=>System.Array.Find(shop.catalog,d=>d.id==fin.id)).ToArray();
            if(definitions.Any(d=>!d||d.kind!=PartKind.Fin||(heightWorkshop.Rankings&&!heightWorkshop.Rankings.Allows(d))||
                (heightWorkshop.Friends&&!heightWorkshop.Friends.Allows(d))))return false;

            var design=CaptureDesign();
            foreach(var fin in fins)
            {
                int slot=0;
                while(design.pieces.Any(p=>p.slot==slot))slot++;
                fin.slot=slot;
                design.pieces.Add(fin);
            }
            if(!ValidateDesign(design)||(heightWorkshop.Friends&&!heightWorkshop.Friends.CheckMaterials(design)))return false;

            BeginDesignEdit();
            for(int i=0;i<fins.Count;i++)
            {
                var fin=fins[i];
                var definition=definitions[i];
                var part=parts.Find(p=>!p.attached&&!p.IsHeld&&p.definition==definition)??WorkshopPart.Spawn(definition,this,buildPosition);
                part.attached=true;
                part.slot=fin.slot;
                part.finGroup=fin.finGroup;
                installed.Add(part);
                Place(part,bottle.transform,fin.position,fin.rotation,true);
                part.ResetPresentation();
                feedback.AssemblyAudio(definition,part.transform.position);
                part.SnapFeedback();
            }
            Notify("已安装 "+ClubText.Part(definitions[0])+" · 尾翼自动吸附，可上下拖动");
            heightWorkshop.Build.RefreshFinExtension("root");
            RefreshUI();
            SaveBlueprint();
            return true;
        }
    }
}
