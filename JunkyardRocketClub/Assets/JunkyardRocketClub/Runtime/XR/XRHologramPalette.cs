using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace JunkyardRocketClub
{
    // Projection is presentation. Ownership, eligibility and installation remain production transactions.
    public sealed class XRHologramPalette:MonoBehaviour
    {
        public enum View { Materials, Categories, Groups }
        public View CurrentView {get;private set;}
        public PartKind Category {get;private set;}=PartKind.Bottle;
        public IReadOnlyList<XRSpatialPartToken> Tokens=>tokens;
        public IReadOnlyList<XRMaterialCard> Cards=>cards;
        public WorkshopSession Session=>S;
        public bool HasHeld=>bench.Held;
        public bool SingleCard {get;private set;}
        public Transform SharedProjection {get;private set;}
        public RocketPartDefinition Selected {get;private set;}
        public bool ConfirmingUnlock {get;private set;}
        public string Message {get;private set;}
        public int Page {get;private set;}
        public int Group {get;private set;}
        public Transform Emitter {get;private set;}
        public XRSimpleInteractable UnlockButton {get;private set;}
        public XRSimpleInteractable ConfirmButton {get;private set;}
        public Material Projection {get;private set;}
        public Material LockedProjection {get;private set;}
        public bool UsesMobileUI {get;private set;}
        readonly List<XRSpatialPartToken> tokens=new List<XRSpatialPartToken>();
        readonly List<XRMaterialCard> cards=new List<XRMaterialCard>();
        readonly List<Material> materials=new List<Material>();Mesh fanMesh;
        readonly List<GameObject> entries=new List<GameObject>();
        readonly PartKind[] kinds={PartKind.Bottle,PartKind.Nose,PartKind.Fin,PartKind.Connector,PartKind.Nozzle,PartKind.Tape,PartKind.Weight,PartKind.Utility};
        XRSpatialWorkbench bench;Transform content,confirmation,navigation,options;TMP_Text note,price;Material metal,edge;string signature;int menuPage;bool notice;XRAssemblyArt controlArt;
        WorkshopSession S=>bench.Table.Session;
        HeightWorkshopUI UI=>S.heightWorkshop.UI;
        bool Editable=>S.heightWorkshop.CanAssemble&&!bench.Held&&!UI.XRDialogOpen&&(!bench.Table.ToolsOpen||UsesMobileUI);
        public void Setup(XRSpatialWorkbench owner,Transform anchor)
        {
            bench=owner;Emitter=anchor;
            controlArt=anchor.gameObject.AddComponent<XRAssemblyArt>();
            metal=controlArt.Finish(new Color(.035f,.18f,.17f));edge=controlArt.Finish(new Color(.12f,.68f,.72f));
            Projection=Hologram(new Color(.12f,.78f,.85f,.54f));LockedProjection=Hologram(new Color(1,.61f,.20f,.48f));
            if(!(owner.Table.Layout&&owner.Table.Layout.projector)&&!XRAssemblyArt.Model("Projector",anchor,Vector3.zero))Shape("Projection emitter",PrimitiveType.Cylinder,anchor,new Vector3(0,.014f,0),new Vector3(.40f,.022f,.24f),metal);
            var fan=new GameObject("One shared aperture · projection volume");SharedProjection=fan.transform;SharedProjection.SetParent(anchor,false);
            fanMesh=new Mesh{name="Shared optical fan"};fanMesh.vertices=new[]{new Vector3(-.023f,.049f,-.018f),new Vector3(.023f,.049f,-.018f),new Vector3(.023f,.049f,.018f),new Vector3(-.023f,.049f,.018f),new Vector3(-.20f,.115f,-.035f),new Vector3(.20f,.115f,-.035f),new Vector3(.20f,.115f,.025f),new Vector3(-.20f,.115f,.025f)};fanMesh.triangles=new[]{0,4,5,0,5,1,1,5,6,1,6,2,2,6,7,2,7,3,3,7,4,3,4,0};fanMesh.RecalculateNormals();fanMesh.RecalculateBounds();
            var light=Hologram(new Color(.03f,.70f,.78f,.085f));light.SetFloat("_RimStrength",0);light.SetFloat("_Bands",0);fan.AddComponent<MeshFilter>().sharedMesh=fanMesh;fan.AddComponent<MeshRenderer>().sharedMaterial=light;
            content=new GameObject("Three volumetric catalog candidates").transform;content.SetParent(anchor,false);
            note=Label(anchor,"",new Vector3(0,.055f,.12f),new Vector2(.39f,.035f),.010f);
            navigation=new GameObject("Material navigation · disabled while holding").transform;navigation.SetParent(anchor,false);
            options=new GameObject("On-demand catalogue navigation").transform;options.SetParent(navigation,false);
            Button(options,"类别",new Vector3(-.15f,.030f,-.205f),()=>{if(!Editable)return;CurrentView=View.Categories;menuPage=0;Invalidate();});
            Button(options,"索引",new Vector3(-.05f,.030f,-.205f),()=>{if(!Editable)return;CurrentView=View.Groups;menuPage=0;Invalidate();});
            Button(options,"返回",new Vector3(.05f,.030f,-.205f),()=>{if(!Editable)return;ConfirmingUnlock=false;CurrentView=View.Materials;Invalidate();});
            Button(options,"单/三件",new Vector3(.15f,.030f,-.205f),ToggleCardLayout);
            Button(navigation,"目录",new Vector3(-.19f,.035f,-.045f),()=>options.gameObject.SetActive(!options.gameObject.activeSelf));options.gameObject.SetActive(false);
            Button(navigation,"上一组",new Vector3(-.14f,.035f,-.125f),()=>Browse(-1));
            Button(navigation,"下一组",new Vector3(.14f,.035f,-.125f),()=>Browse(1));
            var grip=controlArt.Panel("Coarse hologram browsing grip",navigation,new Vector3(0,.04f,-.125f),new Vector3(.09f,.043f,.020f),.012f,metal);grip.transform.localRotation=Quaternion.Euler(65,0,0);
            var gripHit=grip.AddComponent<BoxCollider>();gripHit.size=new Vector3(.11f,.05f,.05f);
            var gripText=Label(grip.transform,"↔ 捏拉",new Vector3(0,0,-.013f),new Vector2(.085f,.040f),.012f);gripText.transform.localRotation=Quaternion.identity;
            var browse=grip.AddComponent<XRSpatialControl>();browse.Setup("捏拉换组",-1,1,0,(v,commit)=>{if(commit&&Mathf.Abs(v)>.55f)Browse(v>0?1:-1);});browse.Step=.1f;browse.Travel=.10f;browse.SpringReturn=true;
            var unlock=Button(anchor,"查看解锁",new Vector3(0,.04f,-.29f),RequestUnlock);UnlockButton=unlock;
            confirmation=new GameObject("Explicit permanent unlock confirmation").transform;confirmation.SetParent(anchor,false);
            var surface=gameObject.AddComponent<XRAssemblyArt>();
            surface.Panel("Focused unlock card rim",confirmation,new Vector3(0,.165f,.015f),new Vector3(.285f,.220f,.010f),.018f,edge);
            surface.Panel("Stable authorization substrate",confirmation,new Vector3(0,.165f,.008f),new Vector3(.278f,.213f,.009f),.015f,metal);
            price=Label(confirmation,"",new Vector3(0,.16f,-.002f),new Vector2(.26f,.20f),.015f);
            ConfirmButton=Button(confirmation,"确认解锁",new Vector3(-.080f,.055f,-.12f),ConfirmUnlock);
            Button(confirmation,"返回",new Vector3(.080f,.055f,-.12f),()=>{ConfirmingUnlock=false;Invalidate();});
            confirmation.gameObject.SetActive(false);ChooseCategory(PartKind.Bottle);
        }
        Material Mat(Color c){var m=WorkshopArt.Material(c);materials.Add(m);return m;}
        Material Hologram(Color c)
        {
            var shader=Resources.Load<Shader>("Projection")??Shader.Find("JunkyardRocketClub/Projection");
            var m=new Material(shader?shader:Shader.Find("Universal Render Pipeline/Unlit"));m.SetColor("_BaseColor",c);materials.Add(m);return m;
        }
        GameObject Shape(string name,PrimitiveType type,Transform parent,Vector3 at,Vector3 size,Material m,bool collider=false)=>WorkshopArt.Shape(name,type,parent,at,size,m,collider);
        TMP_Text Label(Transform parent,string value,Vector3 at,Vector2 size,float metres)
        {
            var t=XRTabletopWorkshop.Text(parent,value,metres,size,Color.white);
            t.transform.position=parent.position+parent.rotation*at;
            var scale=parent.lossyScale;t.transform.localScale=new Vector3(1/scale.x,1/scale.y,1/scale.z);
            t.textWrappingMode=TextWrappingModes.Normal;return t;
        }
        XRSimpleInteractable Button(Transform parent,string name,Vector3 at,Action action)
        {
            var go=controlArt.Panel(name,parent,at,new Vector3(.085f,.043f,.012f),.011f,metal);go.transform.localRotation=Quaternion.Euler(65,0,0);
            controlArt.Panel("Navigation brass reveal",go.transform,new Vector3(0,0,.004f),new Vector3(.091f,.049f,.012f),.013f,controlArt.Finish(new Color(.47f,.32f,.14f)));
            var hit=go.AddComponent<BoxCollider>();hit.size=new Vector3(.085f,.043f,.025f);
            var button=go.AddComponent<XRSimpleInteractable>();AddPoke(button,PokeAxis.Z);
            button.selectEntered.AddListener(_=>{if(!Visible(go.transform)||bench.Held)return;S.feedback.Play("tap",go.transform.position);action();});
            var t=Label(go.transform,name,new Vector3(0,0,-.009f),new Vector2(.082f,.040f),.013f);
            t.transform.localRotation=Quaternion.identity;
            return button;
        }
        public static void AddPoke(XRSimpleInteractable button,PokeAxis axis=PokeAxis.Y)
        {
            var filter=button.gameObject.AddComponent<XRPokeFilter>();filter.pokeInteractable=button;
            // Cylinder shapes replace their temporary capsule with a mesh collider.
            // The disabled capsule still exists until end-of-frame destruction.
            filter.pokeCollider=button.GetComponents<Collider>().FirstOrDefault(c=>c.enabled);
            filter.pokeConfiguration=new PokeThresholdDatumProperty(new PokeThresholdData{pokeDirection=axis,enablePokeAngleThreshold=false,interactionDepthOffset=.003f});
        }
        bool Visible(Transform target)
        {var p=S.rig.view.WorldToViewportPoint(target.position);return p.z>0&&p.x>.02f&&p.x<.98f&&p.y>.02f&&p.y<.98f;}
        public bool CanFocus(Transform target)=>Editable&&!ConfirmingUnlock&&Visible(target);
        public void SelectCard(XRMaterialCard card){if(!CanFocus(card.transform))return;bench.Describe(card.Token);S.feedback.Play("tap",card.transform.position);}
        public void ToggleCardLayout(){if(!Editable||ConfirmingUnlock)return;SingleCard=!SingleCard;Page=Group=0;Selected=null;notice=false;UI.CancelSelection();bench.ClearTarget();Invalidate();}
        public void ChooseCategory(PartKind kind)
        {if(bench.Held)return;notice=false;Category=kind;Page=Group=menuPage=0;Selected=null;ConfirmingUnlock=false;CurrentView=View.Materials;UI.CancelSelection();Invalidate();}
        public void Browse(int direction)
        {
            if(!Editable||ConfirmingUnlock)return;
            if(CurrentView==View.Materials){int count=Catalogue().Length;int width=SingleCard?1:3;int pages=Mathf.Max(1,Mathf.CeilToInt(count/(float)width));Page=(Page+direction+pages)%pages;Group=Page*width/12;}
            else{int count=CurrentView==View.Categories?kinds.Length:Mathf.CeilToInt(Catalogue().Length/12f);int pages=Mathf.Max(1,Mathf.CeilToInt(count/3f));menuPage=(menuPage+direction+pages)%pages;}
            Selected=null;UI.CancelSelection();bench.ClearTarget();Invalidate();
        }
        public void JumpGroup(int group)
        {if(!Editable)return;Group=Mathf.Clamp(group,0,Mathf.Max(0,(Catalogue().Length-1)/12));Page=Group*(SingleCard?12:4);CurrentView=View.Materials;ConfirmingUnlock=false;Selected=null;Invalidate();}
        RocketPartDefinition[] Catalogue()=>S.shop.catalog.Where(p=>p.kind==Category).OrderBy(p=>p.id,StringComparer.Ordinal).ToArray();
        void Invalidate(){signature=null;RefreshCatalogue();}
        public void Focus(XRSpatialPartToken token)
        {notice=false;Selected=token.Definition;Message=Selected.title+"\n"+(S.progress.Owns(Selected)?"已解锁 · 回收后可复用":S.progress.HasPartAccess(Selected)?"购买材料 "+S.progress.UnlockPrice(Selected)+" 币":S.progress.PartAccessText(Selected));if(!UsesMobileUI)RefreshReadout();}
        public void UseMobileUI()
        {
            UsesMobileUI=true;ConfirmingUnlock=false;
            foreach(var token in tokens)if(token){token.gameObject.SetActive(false);Destroy(token.gameObject);}tokens.Clear();
            foreach(var card in cards)if(card){card.gameObject.SetActive(false);Destroy(card.gameObject);}cards.Clear();
            foreach(Transform child in Emitter)if(child!=content)child.gameObject.SetActive(false);
            if(bench.Table.Layout&&bench.Table.Layout.projector)bench.Table.Layout.projector.SetActive(false);
            if(bench.Table.Layout){var plaque=bench.Table.Layout.transform.Find("Inlaid workflow plaque");if(plaque)plaque.gameObject.SetActive(false);}
            content.name="Selected production UI material · native grab sample";
            content.SetParent(bench.Table.Workspace.Tablet,true);content.gameObject.SetActive(true);
        }
        void RefreshMobileSample()
        {
            if(bench.Held)return;
            var selected=UI.XRMaterialSelection?UI.Selected:null;
            if(Selected!=selected||tokens.Count==0&&selected)
            {
                foreach(var token in tokens)if(token){token.gameObject.SetActive(false);Destroy(token.gameObject);}tokens.Clear();
                bench.ClearTarget();Selected=selected;
                if(selected)
                {
                    Category=selected.kind;var go=new GameObject("Selected material sample · "+selected.id);go.transform.SetParent(content,false);
                    var token=go.AddComponent<XRSpatialPartToken>();token.Setup(bench,selected,SampleHome());token.SetProjection(this);tokens.Add(token);
                }
            }
            foreach(var token in tokens)
            {token.SetHome(SampleHome());token.Grab.enabled=Editable&&S.progress.Owns(token.Definition);token.RefreshAppearance();}
        }
        Vector3 SampleHome()=>bench.Table.Workspace.Tablet.position+new Vector3(S.progress.data.uiLeftHanded?.22f:-.22f,.24f,.32f);
        public void RequestUnlock()
        {
            if(!Editable||!Selected)return;
            notice=true;
            if(S.progress.Owns(Selected)){Message="已解锁 · 可以直接取用";RefreshReadout();return;}
            int cost=S.progress.UnlockPrice(Selected);
            if(!S.progress.HasPartAccess(Selected)){Message=S.progress.PartAccessText(Selected);RefreshReadout();return;}
            if(S.progress.data.coins<cost){Message="金币不足 · 还需 "+(cost-S.progress.data.coins)+" 币";RefreshReadout();return;}
            notice=false;ConfirmingUnlock=true;RefreshReadout();
        }
        public void ConfirmUnlock()
        {
            if(!Editable||!ConfirmingUnlock||!Selected)return;
            var part=Selected;ConfirmingUnlock=false;notice=true;
            bool ok=S.progress.Buy(part);Message=ok?"已购买材料 "+part.title+" · 回收后可复用":"解锁条件或余额已变化，未完成解锁";
            if(ok){S.feedback.Play("record",Emitter.position);UI.SelectFromPalette(part);foreach(var t in tokens)t.RefreshAppearance();}
            RefreshReadout();
        }
        public void RefreshCatalogue()
        {
            if(UsesMobileUI){RefreshMobileSample();return;}
            if(!Emitter||S.progress==null||bench.Held)return;
            var all=Catalogue();string key=Category+"|"+CurrentView+"|"+Page+"|"+menuPage+"|"+all.Length+"|"+SingleCard;
            if(key==signature){RefreshReadout();return;}signature=key;
            foreach(var token in tokens)if(token){token.gameObject.SetActive(false);Destroy(token.gameObject);}tokens.Clear();
            foreach(var entry in entries)if(entry){entry.SetActive(false);Destroy(entry);}entries.Clear();
            foreach(var card in cards)if(card){card.gameObject.SetActive(false);Destroy(card.gameObject);}cards.Clear();
            if(CurrentView==View.Materials)
            {
                int width=SingleCard?1:3;Page=Mathf.Clamp(Page,0,Mathf.Max(0,(all.Length-1)/width));
                for(int i=0;i<width&&Page*width+i<all.Length;i++)
                {
                    var part=all[Page*width+i];float x=SingleCard?0:(i-1)*.135f;
                    var cardGo=new GameObject("Holographic material card · "+part.id);cardGo.transform.SetParent(content,false);cardGo.transform.localPosition=new Vector3(x,.112f,0);cardGo.transform.localRotation=Quaternion.Euler(20,0,0);
                    var go=new GameObject("Graspable dimensional sample · "+part.id);go.transform.SetParent(content,false);
                    var token=go.AddComponent<XRSpatialPartToken>();token.Setup(bench,part,cardGo.transform.TransformPoint(new Vector3(0,.094f,-.012f)));token.SetProjection(this);tokens.Add(token);
                    var card=cardGo.AddComponent<XRMaterialCard>();card.Setup(this,token);cards.Add(card);
                }
            }
            else
            {
                int count=CurrentView==View.Categories?kinds.Length:Mathf.CeilToInt(all.Length/12f);
                for(int i=0;i<3&&menuPage*3+i<count;i++)
                {
                    int index=menuPage*3+i;PartKind kind=CurrentView==View.Categories?kinds[index]:Category;
                    var definition=CurrentView==View.Categories?S.shop.catalog.First(p=>p.kind==kind):all[Mathf.Min(index*12,all.Length-1)];
                    var node=new GameObject("Aggregate catalog node · "+index);node.transform.SetParent(content,false);node.transform.localPosition=new Vector3((i-1)*.135f,.115f,0);entries.Add(node);
                    var artStyle=node.AddComponent<XRAssemblyArt>();for(int layer=0;layer<3;layer++)artStyle.Panel("Stacked catalog cards",node.transform,new Vector3(layer*.006f,layer*.006f,layer*.006f),new Vector3(.09f,.11f,.003f),.012f,Projection);
                    var art=WorkshopArt.PartVisual(definition,node.transform);var bounds=WorkshopArt.VisualBounds(art);art.transform.localScale*=.075f/Mathf.Max(.01f,bounds.size.magnitude);
                    var projected=node.AddComponent<XRHologramAppearance>();projected.Setup(art.transform,Projection);projected.SetProjected(true,Projection);
                    var hit=node.AddComponent<SphereCollider>();hit.radius=.045f;var select=node.AddComponent<XRSimpleInteractable>();AddPoke(select);
                    select.selectEntered.AddListener(_=>{if(!Editable||!Visible(node.transform))return;if(CurrentView==View.Categories)bench.ChooseCategory(kind);else JumpGroup(index);});
                    Label(node.transform,CurrentView==View.Categories?HeightWorkshopUI.CategoryName(kind):(index*12+1)+"–"+Mathf.Min((index+1)*12,all.Length),new Vector3(0,.105f,0),new Vector2(.14f,.05f),.014f);
                }
            }
            int shown=SingleCard?1:3;Message=HeightWorkshopUI.CategoryName(Category)+" · "+(all.Length==0?"无材料":(Page*shown+1)+"–"+Mathf.Min(Page*shown+shown,all.Length)+" / "+all.Length);RefreshReadout();
        }
        void RefreshReadout()
        {
            if(!note)return;note.text=ConfirmingUnlock?"确认购买材料":HasHeld?"取用中 · 导航已停用":notice?Message:HeightWorkshopUI.CategoryName(Category)+" · "+(Page*(SingleCard?1:3)+1)+" / "+Catalogue().Length;
            bool active=ConfirmingUnlock&&Editable;confirmation.gameObject.SetActive(active);navigation.gameObject.SetActive(!active&&!HasHeld);
            SharedProjection.localScale=new Vector3(active||SingleCard?.45f:1,1,1);
            if(active&&Selected){int cost=S.progress.UnlockPrice(Selected);price.text=Selected.title+"\n"+XRMaterialCard.Parameters(Selected)+"\n购买材料 "+cost+" 币\n余额 "+S.progress.data.coins+" → "+(S.progress.data.coins-cost)+"\n回收后可复用";}
            UnlockButton.gameObject.SetActive(!active&&Selected&&!S.progress.Owns(Selected)&&Editable);
            foreach(var token in tokens){bool held=bench.Held==token;token.gameObject.SetActive(!active);token.Grab.enabled=!active&&(Editable||held);token.RefreshAppearance();}
            foreach(var card in cards){card.gameObject.SetActive(!active);card.Refresh();}
        }
        void LateUpdate(){if(!bench||S.progress==null||UsesMobileUI)return;note.transform.rotation=S.rig.view.transform.rotation;}
        void OnDestroy(){foreach(var m in materials)if(m)Destroy(m);if(fanMesh)Destroy(fanMesh);}
    }
}
