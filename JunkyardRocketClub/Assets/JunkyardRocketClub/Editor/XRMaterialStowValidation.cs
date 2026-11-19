#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        static async Task VerifyMaterialStow(WorkshopSession s,XRToolkitWorkshopUI ui,Action<bool,string> check,XRPokeInteractor poke,NearFarInteractor near,Action<Vector3> move,Action away)
        {
            string folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRMaterialStow"));Directory.CreateDirectory(folder);
            var table=s.Tabletop;var bench=table.Spatial;var materials=bench.Materials;var controller=table.Workspace.Controller;
            foreach(var d in s.shop.catalog)if(!s.progress.data.owned.Contains(d.id))s.progress.data.owned.Add(d.id);
            check(s.RestoreDesign(HeightWorkshop.SupportDesign(s.shop.catalog)),"A tabletop assembly is ready");ui.Refresh();await Frames(15);
            int coins=s.progress.data.coins;string Stock()=>string.Join(";",s.progress.data.stock.OrderBy(i=>i.id).Select(i=>i.id+":"+i.count));string stock=Stock();string design=JsonUtility.ToJson(s.CaptureDesign());
            var origin=Vector3.zero;var start=Vector3.right*.25f;var end=Vector3.right*.40f;var velocity=Vector3.right*.85f;
            bool Gesture(Vector3 v,float seconds=.4f,bool tracked=true,bool socket=false,bool stable=true)=>XRMaterialStowGesture.Qualifies(start,end,v,origin,seconds,tracked,socket,stable);
            check(Gesture(velocity),"A deliberate outward light toss qualifies");
            check(!Gesture(Vector3.right*.3f)&&!Gesture(Vector3.zero),"Slow placement and ordinary release never stow");
            check(!Gesture(-velocity)&&!Gesture(Vector3.forward*.85f),"Inward and sideways motions never stow");
            check(!Gesture(Vector3.down)&&!Gesture(new Vector3(.7f,-2,0)),"Dropping vertically cannot stow a material");
            check(!Gesture(velocity,.1f)&&!Gesture(velocity,tracked:false),"Quick accidental grabs and tracking-loss releases never stow");
            check(!Gesture(velocity,socket:true)&&!Gesture(velocity,stable:false)&&!Gesture(Vector3.right*5),"Socket rims, scene movement and tracking jumps reject tosses");
            check(!XRMaterialStowGesture.Qualifies(start,start+Vector3.right*.03f,velocity,origin,.5f,true,false,true),"A brief velocity spike without enough outward travel is ignored");
            async Task Tap(string id,bool press=false)
            {
                await Until(()=>ui.Buttons.TryGetValue(id,out var b)&&ui.IsReady(b)&&HeightWorkshopUI.Visible(b),"Stow button unavailable: "+id,6);
                var button=ui.Buttons[id];
                if(press&&button.clickable is XRNearClickable nearClick)nearClick.BeforePress?.Invoke();
                typeof(Clickable).GetMethod("Invoke",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(button.clickable,new object[]{null});await Frames(3);
            }
            XRSpatialPartToken Spawn(RocketPartDefinition d,int quantity=1)
            {check(materials.ReserveDetached(Enumerable.Repeat(d,quantity).ToArray(),out var result),"A material preview is created");return result.Single();}
            var fin=s.shop.catalog.First(d=>d.id=="F01");var nozzle=s.shop.catalog.First(d=>d.id=="N01");
            async Task Grip(XRSpatialPartToken token)
            {
                near.selectInput.QueueManualState(false,0);move(s.rig.view.transform.position+s.rig.view.transform.forward*.06f);await Frames(8);
                for(int i=0;i<3;i++){move(poke.GetAttachTransform(null).position+token.GetComponent<Collider>().ClosestPoint(s.rig.view.transform.position)+(s.rig.view.transform.position-token.GetComponent<Collider>().bounds.center).normalized*.008f-near.nearInteractionCaster.effectiveCastOrigin.position);await Frames(4);}
                near.selectInput.QueueManualState(true,1);
                try{await Until(()=>token.Grab.interactorsSelecting.Contains(near),"Native grab did not acquire material",5);}
                catch{File.WriteAllText(Path.Combine(folder,"grab-failure.txt"),"token="+token.name+" active="+token.gameObject.activeInHierarchy+" enabled="+token.Grab.enabled+" collider="+token.GetComponent<Collider>().enabled+" floating="+token.Floating+" stowing="+token.Stowing+" held="+bench.Held+" blocked="+controller.InputBlocked+" selected="+string.Join(",",near.interactablesSelected.Select(i=>i.transform.name))+" hovered="+string.Join(",",near.interactablesHovered.Select(i=>i.transform.name))+" pokeSelected="+string.Join(",",poke.interactablesSelected.Select(i=>i.transform.name))+" pokeHovered="+string.Join(",",poke.interactablesHovered.Select(i=>i.transform.name))+" overlap="+Physics.OverlapSphere(near.nearInteractionCaster.effectiveCastOrigin.position,.04f,1<<token.gameObject.layer,QueryTriggerInteraction.Ignore).Contains(token.GetComponent<Collider>())+" nearActive="+near.isActiveAndEnabled+" nearCasting="+near.enableNearCasting+" registered="+(token.Grab.interactionManager.TryGetInteractableForCollider(token.GetComponent<Collider>(),out var registered)&&registered==token.Grab)+" detect="+token.GetComponent<Rigidbody>().detectCollisions+" trigger="+token.GetComponent<Collider>().isTrigger+" uiBlocks="+table.Workspace.UI.BlocksObjectInteraction(poke)+" toolkitBlocks="+ui.BlocksObjectInteraction(poke)+" tip="+(ui.ApproachedPart?ui.ApproachedPart.name:"none")+" tipPoint="+ui.ButtonWorldPoint("part-stow")+" poke="+poke.GetAttachTransform(null).position+" bounds="+token.GetComponent<Collider>().bounds+" body="+token.GetComponent<Rigidbody>().position+" layer="+token.gameObject.layer+" position="+token.transform.position+" cast="+near.nearInteractionCaster.effectiveCastOrigin.position);throw;}
                float until=Time.unscaledTime+.45f;while(Time.unscaledTime<until)await Frames(1);
            }
            async Task Release(){near.selectInput.QueueManualState(false,0);await Frames(3);away();}
            // A stationary native release must return to a reachable floating pose.
            var ordinary=Spawn(nozzle);await Frames(12);await Grip(ordinary);await Release();await Until(()=>ordinary.Floating,"Ordinary release did not resume floating",5);
            check(ordinary&&!ordinary.Stowing&&materials.Tokens.Contains(ordinary),"A normal native release leaves the material floating");
            await Grip(ordinary);ordinary.Grab.enabled=false;near.selectInput.QueueManualState(false,0);away();await Frames(30);
            check(ordinary&&!ordinary.Stowing&&materials.Tokens.Contains(ordinary),"A cancelled native grab preserves the material");materials.Clear();await Frames(5);
            // Real tracked-hand movement drives the production velocity sampler.
            var tossed=Spawn(fin,3);await Frames(12);await Grip(tossed);
            var direction=Vector3.ProjectOnPlane(near.GetAttachTransform(tossed.Grab).position-table.Layout.assemblyAnchor.position,Vector3.up).normalized;
            float tossStart=Time.unscaledTime;
            while(Time.unscaledTime-tossStart<.42f){float dt=Mathf.Min(.035f,Time.unscaledDeltaTime);move(poke.GetAttachTransform(null).position+direction*.95f*dt);await Frames(1);}
            await Release();
            if(tossed&&!tossed.Stowing)File.WriteAllText(Path.Combine(folder,"toss-failure.txt"),"tracked="+typeof(XRSpatialPartToken).GetField("stowTrackingValid",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(tossed)+" velocity="+typeof(XRSpatialPartToken).GetField("stowVelocity",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(tossed)+" start="+typeof(XRSpatialPartToken).GetField("stowGripStart",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(tossed)+" hand="+near.GetAttachTransform(tossed.Grab).position+" root="+tossed.transform.position+" selected="+tossed.Grab.isSelected+" frame="+Time.unscaledDeltaTime);
            check(!tossed||tossed.Stowing&&!tossed.GetComponent<Collider>().enabled,"An outward native toss stows the complete three-fin group and immediately removes its collider");
            check(!tossed||!materials.Stow(tossed),"A duplicate stow cannot process the same group twice");
            await Until(()=>!tossed,"Toss animation did not remove the preview",5);check(materials.Count==0&&materials.Available==XRDesktopMaterials.Capacity,"A stowed group releases its full preview capacity");
            // Tooltip stays reachable from object to button, and a new hover cannot
            // inherit the press belonging to a different target.
            var tagged=Spawn(nozzle);await Frames(12);var hover=tagged.GetComponent<XRPartHoverTarget>();move(tagged.GetComponent<Collider>().bounds.center+Vector3.up*.012f);
            await Until(()=>ui.ApproachedPart==hover&&ui.PartApproachTip.Visible&&ui.IsReady(ui.Buttons["part-stow"]),"Interactive material tooltip did not appear",8);
            var tether=ui.PartApproachTether;check(tether.enabled&&!ui.PartApproachTip.Passive,"The floating material keeps its linked tooltip and exposes only its stow button to input");
            move(ui.ButtonWorldPoint("part-stow")-ui.PartApproachTip.Transform.forward*.015f);await Frames(15);
            check(ui.ApproachedPart==hover&&ui.PartApproachTip.Visible,"The tooltip remains reachable as the finger moves from its object onto the button");
            CaptureUsabilityDetail(s,"01-stow-tooltip",ui.PartApproachTip.Transform.position,-ui.PartApproachTip.Transform.forward*.34f,folder,60);
            await Tap("part-stow",true);check((!tagged||tagged.Stowing&&(ui.ApproachedPart==null||ui.ApproachedPart.Token!=tagged))&&!ui.PopoverOpen,"Tooltip stow removes that material and its tether without a dialog");away();await Until(()=>!tagged,"Tooltip stow did not finish",5);
            ui.ShowCategories();await Frames(20);ui.EnsureMaterialsVisible();await Frames(25);
            await Until(()=>ui.Buttons.ContainsKey("category-menu")&&ui.IsReady(ui.Buttons["category-menu"]),"Material row did not return",8);
            check(!ui.Buttons.ContainsKey("materials-stow-all"),"The material row has no unsolicited all-stow entry");
            check(s.progress.data.coins==coins&&Stock()==stock&&JsonUtility.ToJson(s.CaptureDesign())==design,"Individual stow preserves wallet, inventory and the installed design");
            var held=Spawn(fin,3);var idle=Spawn(nozzle);await Frames(10);await Grip(held);check(!materials.Stow(held),"A selected material cannot be hidden through the explicit API");check(materials.Stow(idle)&&!held.Stowing&&idle.Stowing,"Stowing an idle material cannot hide the held group");await Release();await Until(()=>held.Floating,"Held group did not resume floating",5);
            // Ordinary socket selection remains possible after adding toss gestures.
            foreach(var part in s.parts.Where(p=>p.attached&&p.definition.kind==PartKind.Fin).ToArray())s.Detach(part,true);
            await Grip(held);await Until(()=>bench.Sockets.Any(socket=>bench.CanPlace(held,socket.Key)),"No fin socket",5);var socket=bench.Sockets.First(socket=>bench.CanPlace(held,socket.Key));
            int audioCues=s.feedback.AudioEventCount,assemblyCues=s.feedback.SpatialAssemblyCount;
            for(int n=0;n<50&&!bench.SocketReady;n++){move(poke.GetAttachTransform(null).position+(socket.transform.position-held.transform.position)*.45f);await Frames(3);}
            check(bench.SocketReady,"A held group still reaches the native socket");await Frames(8);
            var feedbackPoint=socket.GetComponent<XRAssemblySocketCue>().FeedbackPoint;await Frames(15);check(s.feedback.AudioEventCount==audioCues,"Moving into the socket and holding the preview stay quiet");
            await Release();await Until(()=>s.parts.Count(p=>p.attached&&p.definition.id==fin.id)==3,"Socket release was incorrectly stowed",5);
            check(s.feedback.SpatialAssemblyCount==assemblyCues+1&&Vector3.Distance(s.feedback.LastSpatialAssemblyPoint,feedbackPoint)<.003f,"A real native three-fin socket release emits one success cue at the displayed interface");
            check(!held||!held.Stowing,"Socket release installs the full group instead of stowing it");
            File.WriteAllText(Path.Combine(folder,"scope.txt"),"Background UI Toolkit production callbacks; real native XRI simulated tracked-hand grab/release and toss motion; no headset input or speaker-listening test; no build.");
        }
    }
}
#endif
