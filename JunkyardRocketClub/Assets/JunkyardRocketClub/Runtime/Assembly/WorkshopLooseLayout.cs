using System.Linq;
using UnityEngine;
namespace JunkyardRocketClub
{
    public static class WorkshopLooseLayout
    {
        public static bool UsesPointer(WorkshopSession s)=>s&&s.rig&&(s.rig.touch||s.rig.desktop);
        public static void Park(WorkshopPart part)
        {
            var s=part.session;if(!UsesPointer(s)||part.attached||part.IsHeld)return;
            if(s.heightWorkshop){part.transform.SetParent(s.transform,true);part.transform.position=part.home;part.body.position=part.home;part.body.isKinematic=true;part.body.useGravity=false;part.workbenchLoose=false;part.pointerParked=false;return;}
            part.transform.SetParent(s.transform,true);part.transform.rotation=Quaternion.identity;part.FitLooseCollider();
            var bounds=WorkshopArt.VisibleModelBounds(part.Visual.gameObject);float bottom=part.transform.position.y-bounds.min.y;
            var others=s.parts.Where(p=>p!=part&&!p.attached&&!p.IsHeld).ToArray();
            for(int cell=0;cell<128;cell++)
            {
                int row=cell/3;
                var at=new Vector3(-1.13f+cell%3*.32f,1.025f+row*.30f+Mathf.Max(.02f,bottom),-.18f+row*.32f);
                var candidate=new Bounds(at+(bounds.center-part.transform.position),bounds.size+new Vector3(.045f,.015f,.045f));
                if(others.Any(p=>candidate.Intersects(WorkshopArt.VisibleModelBounds(p.Visual.gameObject))))continue;
                part.home=at;part.transform.position=at;part.body.position=at;part.body.rotation=Quaternion.identity;
                part.body.isKinematic=true;part.body.useGravity=false;part.workbenchLoose=true;part.pointerParked=true;var collider=part.GetComponent<Collider>();if(collider)collider.isTrigger=false;
                if(row>0&&!s.transform.Find("Parts riser "+row))
                {
                    var rack=new GameObject("Parts riser "+row).transform;rack.SetParent(s.transform,false);rack.position=new Vector3(-.81f,1.01f+row*.30f,-.18f+row*.32f);
                    WorkshopArt.Shape("Parts tread",PrimitiveType.Cube,rack,Vector3.zero,new Vector3(.98f,.022f,.27f),WorkshopArt.TealMat);
                    foreach(float x in new[]{-.43f,.43f})WorkshopArt.Shape("Riser support",PrimitiveType.Cube,rack,new Vector3(x,-row*.15f,0),new Vector3(.035f,row*.30f,.22f),WorkshopArt.InkMat);
                }
                WorkshopSpatialUI.InvalidateGeometry();return;
            }
        }
    }
}
