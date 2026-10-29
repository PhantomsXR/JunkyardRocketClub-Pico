using UnityEngine;
using TMPro;
namespace JunkyardRocketClub
{
    public sealed class WorkshopShowcase:MonoBehaviour
    {
        WorkshopSession session;Transform[] models;WorkshopButton[] buttons;TMP_Text[] captions;string[] shown;
        public int DisplayedCount {get;private set;}
        public void Setup(WorkshopSession owner)
        {
            session=owner;int n=WorkshopMission.All.Length;models=new Transform[n];buttons=new WorkshopButton[n];captions=new TMP_Text[n];shown=new string[n];
            WorkshopArt.Shape("作品架背板",PrimitiveType.Cube,transform,new Vector3(-2.28f,1.49f,1.78f),new Vector3(1.3f,1.7f,.06f),WorkshopArt.TealMat);
            Label("俱乐部达成作品",new Vector3(-2.28f,2.22f,1.71f),new Vector2(1.25f,.16f),.85f);
            for(int i=0;i<n;i++)
            {
                int slot=i;float x=-2.6f+(i%2)*.64f,y=1.65f-(i/2)*.62f;
                WorkshopArt.Shape("作品台",PrimitiveType.Cube,transform,new Vector3(x,y,1.57f),new Vector3(.58f,.045f,.38f),WorkshopArt.CreamMat);
                models[i]=new GameObject("作品 "+(i+1)).transform;models[i].SetParent(transform,false);models[i].localPosition=new Vector3(x,y+.18f,1.56f);models[i].localScale=Vector3.one*.65f;
                var go=Instantiate(WorkshopAssets.Active.buttonPrefab,transform);go.name="取回作品 "+(i+1);go.transform.localPosition=new Vector3(x,y+.035f,1.35f);go.transform.localScale=Vector3.one*.65f;
                WorkshopArt.Shape("作品任务牌",PrimitiveType.Cube,transform,new Vector3(x,y-.12f,1.34f),new Vector3(.57f,.20f,.018f),WorkshopArt.InkMat);
                captions[i]=Label(WorkshopMission.All[i].title,new Vector3(x,y-.12f,1.32f),new Vector2(.56f,.16f),.55f);
                buttons[i]=go.GetComponent<WorkshopButton>();buttons[i].Configure(h=>session.RestoreExhibit(slot,h),session.feedback);buttons[i].SetPaint(WorkshopArt.InkMat);
            }
            var returnGo=Instantiate(WorkshopAssets.Active.buttonPrefab,transform);returnGo.name="作品架回工作台";
            returnGo.transform.localPosition=new Vector3(-2.28f,.68f,1.35f);returnGo.transform.localScale=Vector3.one*.8f;
            var returnButton=returnGo.GetComponent<WorkshopButton>();returnButton.Configure(h=>session.rig.Teleport(new Vector3(0,0,-1.35f)),session.feedback);
            returnButton.SetPaint(WorkshopArt.TealMat);ClubLocaleView.Set(returnButton.label,"回工作台");
            Refresh();
        }
        TMP_Text Label(string text,Vector3 position,Vector2 size,float font)
        {
            var go=new GameObject(text);go.transform.SetParent(transform,false);go.transform.localPosition=position;
            var label=go.AddComponent<TextMeshPro>();label.font=WorkshopAssets.Get<TMP_FontAsset>("Fonts/ClubChinese");ClubLocaleView.Set(label,text);label.fontSize=font;
            label.color=WorkshopArt.Cream;label.alignment=TextAlignmentOptions.Center;label.rectTransform.sizeDelta=size;label.enableAutoSizing=true;label.fontSizeMin=font*.65f;label.fontSizeMax=font;
            label.ForceMeshUpdate();return label;
        }
        public void Refresh()
        {
            if(session.progress==null)return;DisplayedCount=0;
            for(int i=0;i<models.Length;i++)
            {
                var exhibit=session.progress.data.exhibits.Find(e=>e.missionId==WorkshopMission.All[i].id);var report=exhibit?.report;
                if(report!=null)DisplayedCount++;
                buttons[i].SetAvailable(report!=null&&session.CanChangeMission);
                buttons[i].label.text=report==null?"待达成":"取回作品";
                captions[i].text=WorkshopMission.All[i].title+"\n"+(report==null?"尚无样品":report.peak.ToString("F1")+" m");
                if(shown[i]==report?.flightId)continue;shown[i]=report?.flightId;
                foreach(Transform child in models[i]){child.gameObject.SetActive(false);Destroy(child.gameObject);}
                if(report?.design==null)continue;
                foreach(var piece in report.design.pieces)
                {
                    var definition=System.Array.Find(session.shop.catalog,d=>d.id==piece.id);if(!definition)continue;
                    var holder=new GameObject(definition.title).transform;holder.SetParent(models[i],false);
                    holder.localPosition=piece.position;holder.localRotation=piece.freePose?piece.rotation:Quaternion.identity;
                    var visual=WorkshopArt.PartVisual(definition,holder);
                    foreach(var collider in visual.GetComponentsInChildren<Collider>(true))collider.enabled=false;
                    foreach(var rigidbody in visual.GetComponentsInChildren<Rigidbody>(true))Destroy(rigidbody);
                }
                if(!string.IsNullOrEmpty(report.design.tape))WorkshopArt.Shape("加固样品",PrimitiveType.Cylinder,models[i],new Vector3(0,-.08f,0),new Vector3(.152f,.018f,.152f),WorkshopArt.OrangeMat);
            }
        }
        float timer;void Update(){timer+=Time.deltaTime;if(timer<.2f)return;timer=0;Refresh();}
    }
}
