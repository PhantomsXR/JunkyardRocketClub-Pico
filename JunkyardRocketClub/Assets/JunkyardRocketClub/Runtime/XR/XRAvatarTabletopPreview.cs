using UnityEngine;
namespace JunkyardRocketClub
{
    // Local presentation only: no pose stream, sockets, stock or game physics.
    [DefaultExecutionOrder(410)]
    public sealed class XRAvatarTabletopPreview:MonoBehaviour
    {
        XRTabletopWorkshop table;XRTabletopAvatar avatar;string prefabId;float yaw,introAt,exitAt=-1;bool introducing;Renderer[] presentationRenderers;MaterialPropertyBlock block;
        public XRTabletopAvatar Avatar=>avatar;
        public void Setup(XRTabletopWorkshop owner,XRAvatarRecipe recipe,string preset){table=owner;transform.SetParent(owner.transform,false);Preview(recipe,preset);introAt=Time.unscaledTime;introducing=true;}
        public void Rotate(float degrees){if(float.IsFinite(degrees))yaw=Mathf.Repeat(yaw+degrees,360);Place();}
        public void Preview(XRAvatarRecipe recipe,string preset)
        {
            Place();
            string id=preset??"crew";
            if(!avatar||prefabId!=id)
            {
                if(avatar){avatar.gameObject.SetActive(false);Destroy(avatar.gameObject);}
                avatar=Instantiate(XRAvatarCatalog.Active.Resolve(id).prefab,transform).GetComponent<XRTabletopAvatar>();prefabId=id;avatar.enabled=false;avatar.PreserveArrival(0);
                foreach(var collider in avatar.GetComponentsInChildren<Collider>(true))collider.enabled=false;
                foreach(var t in avatar.GetComponentsInChildren<Transform>(true))t.gameObject.layer=2;
            }
            var pose=new XRTabletopPose{sequence=1,reference=1,headTracked=true,leftTracked=true,rightTracked=true,head=new Vector3(0,1.6f,0),left=new Vector3(-.24f,1.16f,.22f),right=new Vector3(.24f,1.16f,.22f),customAvatar=recipe!=null&&preset==null,appearance=recipe?.Copy()};
            avatar.Apply(pose);avatar.ConfigurationPose();
            presentationRenderers=avatar.GetComponentsInChildren<Renderer>(true);foreach(var renderer in presentationRenderers){renderer.forceRenderingOff=false;var appearance=new MaterialPropertyBlock();renderer.GetPropertyBlock(appearance);appearance.SetFloat("_SpawnProgress",1);renderer.SetPropertyBlock(appearance);}
            Place();
        }
        void Place(){if(!table||!table.Layout)return;float scale=.22f*XRDisplayPolicy.WorkspaceScale;transform.localScale=Vector3.one*scale;transform.SetPositionAndRotation(table.Layout.assemblyAnchor.position-Vector3.up*(.92f*scale),table.Layout.playSpaceAnchor.rotation*Quaternion.Euler(0,180+yaw,0));}
        public void Dismiss(){exitAt=Time.unscaledTime;introducing=false;}
        void LateUpdate()
        {
            Place();if(avatar)avatar.nameTag.gameObject.SetActive(false);if(!introducing&&exitAt<0)return;
            float p=Mathf.Clamp01((Time.unscaledTime-(exitAt>=0?exitAt:introAt))/(XRAvatarAssembly.ReduceMotion?.08f:exitAt>=0?.1f:.18f));block??=new MaterialPropertyBlock();
            foreach(var renderer in presentationRenderers)if(renderer){renderer.GetPropertyBlock(block);if(exitAt>=0)block.SetFloat("_PartVisibility",1-p);else{block.SetFloat("_SpawnProgress",p);block.SetFloat("_SpawnBaseY",table.Layout.assemblyAnchor.position.y);block.SetFloat("_SpawnHeight",.24f);}renderer.SetPropertyBlock(block);}
            if(p<1)return;introducing=false;if(exitAt>=0){gameObject.SetActive(false);Destroy(gameObject);}
        }
    }
}
