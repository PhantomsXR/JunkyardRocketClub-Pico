using System.Collections.Generic;
using UnityEngine;
namespace JunkyardRocketClub
{
    // Geometry and hit testing share the same axes, pivot and radius on every input platform.
    public sealed class WorkshopAssemblyGizmo:MonoBehaviour
    {
        WorkshopAssemblyInspection owner;readonly List<LineRenderer> lines=new List<LineRenderer>();
        readonly Color[] colors={new Color(.94f,.35f,.27f),new Color(.40f,.82f,.48f),new Color(.28f,.65f,.94f)};
        const float Radius=.115f;int handle=-1;Plane dragPlane;Vector3 hitStart,startPosition,pivot,startVector,rotationAxis,rotationCenter;Quaternion startRotation;
        Vector2 startScreen;float lastAngle,turn;
        readonly WorkshopSpatialUI spatial=new WorkshopSpatialUI();
        readonly TMPro.TextMeshPro[] labels=new TMPro.TextMeshPro[3];
        public bool Dragging=>handle>=0;
        public bool Visible=>owner&&owner.IsOpen&&owner.Selected&&(owner.IsAdjusting||owner.Mode==AssemblyInspectionMode.Loose);
        Camera View=>owner.session.rig.view;
        public void Setup(WorkshopAssemblyInspection value)
        {
            owner=value;
            for(int i=0;i<3;i++)
            {
                var label=new GameObject("Axis "+"XYZ"[i]).AddComponent<TMPro.TextMeshPro>();label.transform.SetParent(transform,false);
                label.font=WorkshopAssets.Get<TMPro.TMP_FontAsset>("Fonts/ClubChinese");ClubLocaleView.Set(label,"XYZ"[i].ToString());label.fontSize=.20f;label.color=colors[i];label.alignment=TMPro.TextAlignmentOptions.Center;label.rectTransform.sizeDelta=new Vector2(.035f,.03f);labels[i]=label;label.gameObject.SetActive(false);
            }
        }
        public Vector3 Pivot
        {
            get{if(owner.Precise)return owner.Selected.transform.TransformPoint(owner.RootPivot?Vector3.zero:owner.Selected.GetComponent<BoxCollider>().center);
                var b=WorkshopArt.VisualBounds(owner.Selected.Visual.gameObject);return b.center-View.transform.forward*(b.extents.magnitude+.025f);}
        }
        Quaternion Frame=>owner.Axes==1?owner.Selected.transform.rotation:owner.Axes==2?Quaternion.identity:owner.session.bottle.transform.rotation;
        Vector3 Axis(int n)=>Frame*(n==0?Vector3.right:n==1?Vector3.up:Vector3.forward);
        Vector2 Screen(Vector3 p)=>View.WorldToScreenPoint(p);
        float SegmentDistance(Vector2 p,Vector2 a,Vector2 b)
        {var d=b-a;float t=d.sqrMagnitude<.001f?0:Mathf.Clamp01(Vector2.Dot(p-a,d)/d.sqrMagnitude);return Vector2.Distance(p,a+d*t);}
        public bool BeginDrag(Ray ray)
        {
            if(!Visible||Dragging)return false;var screen=Screen(ray.GetPoint(1));float best=18*Mathf.Max(.75f,UnityEngine.Screen.height/750f);int selected=-1;
            var center=Pivot;bool rotate=owner.Rotating;
            if(!owner.Precise)
            {
                var bounds=WorkshopArt.VisualBounds(owner.Selected.Visual.gameObject);var rect=WorkshopSpatialUI.Project(View,bounds,out _,out _);
                var pixel=View.WorldToViewportPoint(ray.GetPoint(1));rect.xMin-=.018f;rect.xMax+=.018f;rect.yMin-=.025f;rect.yMax+=.025f;
                bool inside=rect.Contains(pixel)||Vector2.Distance(screen,Screen(center))<Vector2.Distance(Screen(center),Screen(center+View.transform.right*Radius));
                float targetDepth=Vector3.Dot(center-ray.origin,ray.direction);
                if(inside&&spatial.Visible(View,ray,targetDepth,transform,owner.Selected.transform))selected=3;
            }
            else for(int axis=0;axis<3;axis++)
            {
                var direction=Axis(axis);float d=float.MaxValue;
                if(rotate)
                {
                    var u=Axis((axis+1)%3);var v=Axis((axis+2)%3);
                    for(int i=0;i<64;i++){float a=i*Mathf.PI/32,b=(i+1)*Mathf.PI/32;var at=center+(u*Mathf.Cos(a)+v*Mathf.Sin(a))*Radius;var next=center+(u*Mathf.Cos(b)+v*Mathf.Sin(b))*Radius;
                        float candidate=SegmentDistance(screen,Screen(at),Screen(next));if(candidate<best&&spatial.Visible(View,new Ray(View.transform.position,at-View.transform.position),Vector3.Distance(at,View.transform.position),transform))d=Mathf.Min(d,candidate);}
                }
                else {var at=center+direction*Radius;d=SegmentDistance(screen,Screen(center+direction*.028f),Screen(at));if(!spatial.Visible(View,new Ray(View.transform.position,at-View.transform.position),Vector3.Distance(at,View.transform.position),transform))d=float.MaxValue;}
                if(d<best){best=d;selected=axis;}
            }
            if(owner.Precise&&!rotate)for(int n=0;n<3;n++)
            {var c=center+(Axis((n+1)%3)+Axis((n+2)%3))*.039f;float d=Vector2.Distance(screen,Screen(c));if(d<best){best=d;selected=4+n;}}
            float centerDistance=Vector2.Distance(screen,Screen(center));
            if(owner.Precise&&selected<0&&centerDistance<Vector2.Distance(Screen(center),Screen(center+View.transform.right*Radius))*.72f&&spatial.Visible(View,ray,Vector3.Dot(center-ray.origin,ray.direction),transform))selected=3;
            if(selected<0)return false;
            handle=selected;pivot=center;startPosition=owner.Selected.transform.position;startRotation=owner.Selected.transform.rotation;startScreen=screen;turn=lastAngle=0;
            rotationCenter=owner.Precise?pivot:startPosition;
            rotationAxis=handle<3?Axis(handle):View.transform.forward;
            var normal=rotate?rotationAxis:handle<3?Vector3.Cross(Axis(handle),Vector3.Cross(View.transform.forward,Axis(handle))).normalized:handle>3?Axis(handle-4):View.transform.forward;
            if(normal.sqrMagnitude<.01f)normal=View.transform.up;
            dragPlane=new Plane(normal,pivot);if(!dragPlane.Raycast(ray,out float distance)){handle=-1;return false;}
            hitStart=ray.GetPoint(distance);startVector=(hitStart-pivot).normalized;
            if(!owner.EnsurePoseTransaction()){handle=-1;return false;}return true;
        }
        Vector3 Trackball(Vector2 screen)
        {
            float radius=Mathf.Max(20,Vector2.Distance(Screen(pivot),Screen(pivot+View.transform.right*Radius)));
            Vector2 p=(screen-Screen(pivot))/radius;float z=Mathf.Sqrt(Mathf.Max(0,1-Mathf.Min(1,p.sqrMagnitude)));
            // Unity's camera forward points into the scene; the grabbed hemisphere faces the viewer.
            return new Vector3(p.x,p.y,-z).normalized;
        }
        public void Drag(Ray ray)
        {
            if(!Dragging||!owner.Selected)return;
            var position=startPosition;var rotation=startRotation;
            if(owner.Rotating)
            {
                Quaternion delta;
                if(handle==3)
                {var local=Quaternion.FromToRotation(Trackball(startScreen),Trackball(Screen(ray.GetPoint(1))));delta=View.transform.rotation*local*Quaternion.Inverse(View.transform.rotation);owner.Readout="自由旋转";}
                else
                {
                    if(!dragPlane.Raycast(ray,out float t))return;var direction=(ray.GetPoint(t)-pivot).normalized;
                    float angle=Vector3.SignedAngle(startVector,direction,rotationAxis);turn+=Mathf.DeltaAngle(lastAngle,angle);lastAngle=angle;
                    float degrees=owner.Snap?Mathf.Round(turn/5)*5:turn;delta=Quaternion.AngleAxis(degrees,rotationAxis);owner.Readout="XYZ"[handle]+"  "+degrees.ToString("F1")+"°";
                }
                rotation=delta*startRotation;position=rotationCenter+delta*(startPosition-rotationCenter);
            }
            else
            {
                if(!dragPlane.Raycast(ray,out float t))return;var delta=ray.GetPoint(t)-hitStart;
                if(handle<3)delta=Vector3.Project(delta,rotationAxis);
                if(owner.Snap){delta.x=Mathf.Round(delta.x/.005f)*.005f;delta.y=Mathf.Round(delta.y/.005f)*.005f;delta.z=Mathf.Round(delta.z/.005f)*.005f;}
                position+=delta;owner.Readout=(delta.magnitude*100).ToString("F1")+" cm";
            }
            if(owner.Selected.attached)
            {
                var bottle=owner.session.bottle;var local=bottle.transform.InverseTransformPoint(position);
                if(!owner.Precise&&!owner.Rotating)
                {
                    var kind=owner.Selected.definition.kind;
                    if(kind==PartKind.Nose||kind==PartKind.Nozzle)
                    {var mount=Vector3.up*(kind==PartKind.Nose?bottle.definition.height*.5f:-bottle.definition.height*.5f-.03f);local=mount+Vector3.ClampMagnitude(local-mount,.045f);}
                    else
                    {var radial=new Vector2(local.x,local.z);if(radial.sqrMagnitude<.00001f)radial=Vector2.up;radial=radial.normalized*.075f;local=new Vector3(radial.x,Mathf.Clamp(local.y,-.40f*bottle.definition.height,.30f*bottle.definition.height),radial.y);}
                }
                owner.session.PreviewAssemblyPose(local,Quaternion.Inverse(bottle.transform.rotation)*rotation);
            }
            else {owner.Selected.transform.SetPositionAndRotation(position,rotation);owner.Selected.body.position=position;owner.Selected.body.rotation=rotation;}
            owner.RefreshPanel(false);
        }
        public void EndDrag()
        {
            if(!Dragging)return;bool changed=owner.Selected&&(Vector3.Distance(owner.Selected.transform.position,startPosition)>.0005f||Quaternion.Angle(owner.Selected.transform.rotation,startRotation)>.1f);
            handle=-1;owner.FinishManipulation(changed);
        }
        public void CancelDrag()
        {
            if(Dragging&&owner.Selected)
            {
                if(owner.Selected.attached)owner.session.PreviewAssemblyPose(owner.session.bottle.transform.InverseTransformPoint(startPosition),Quaternion.Inverse(owner.session.bottle.transform.rotation)*startRotation);
                else {owner.Selected.transform.SetPositionAndRotation(startPosition,startRotation);owner.Selected.body.position=startPosition;owner.Selected.body.rotation=startRotation;}
            }
            if(Dragging){owner.session.EndAssemblyPose(true);owner.session.EndLoosePose(true);}handle=-1;
        }
        LineRenderer Line(int index,Color color)
        {
            while(lines.Count<=index){var line=WorkshopArt.Line("Transform affordance",transform,new[]{Vector3.zero,Vector3.zero},color,.0022f);line.useWorldSpace=true;lines.Add(line);}
            var result=lines[index];result.enabled=true;result.sharedMaterial.color=color;return result;
        }
        void LateUpdate()
        {
            foreach(var line in lines)line.enabled=false;foreach(var label in labels)if(label)label.gameObject.SetActive(Visible);if(!Visible)return;var center=Pivot;int count=0;bool rotate=owner.Rotating;
            foreach(var label in labels)label.gameObject.SetActive(Visible&&owner.Precise);
            if(owner.Precise)for(int axis=0;axis<3;axis++)
            {
                var color=handle==axis?new Color(1,.75f,.25f):colors[axis];var line=Line(count++,color);
                labels[axis].transform.position=center+Axis(rotate?(axis+1)%3:axis)*Radius*1.22f;labels[axis].transform.rotation=View.transform.rotation;
                if(rotate)
                {
                    line.positionCount=65;var u=Axis((axis+1)%3);var v=Axis((axis+2)%3);
                    for(int i=0;i<=64;i++){float a=i*Mathf.PI/32;line.SetPosition(i,center+(u*Mathf.Cos(a)+v*Mathf.Sin(a))*Radius);}
                }
                else
                {
                    line.positionCount=2;line.SetPosition(0,center);line.SetPosition(1,center+Axis(axis)*Radius);
                    var end=center+Axis(axis)*Radius;var wing=Axis((axis+1)%3)*.009f;
                    var arrow=Line(count++,color);arrow.positionCount=3;arrow.SetPositions(new[]{end-Axis(axis)*.022f+wing,end,end-Axis(axis)*.022f-wing});
                    var u=Axis((axis+1)%3);var v=Axis((axis+2)%3);var square=Line(count++,handle==axis+4?new Color(1,.75f,.25f):colors[axis]);square.positionCount=5;
                    square.SetPositions(new[]{center+u*.025f+v*.025f,center+u*.052f+v*.025f,center+u*.052f+v*.052f,center+u*.025f+v*.052f,center+u*.025f+v*.025f});
                }
            }
            var outline=Line(count++,new Color(.96f,.88f,.65f));outline.positionCount=65;float size=rotate?Radius*1.1f:owner.Precise?.012f:.045f;
            for(int i=0;i<=64;i++){float a=i*Mathf.PI/32;outline.SetPosition(i,center+(View.transform.right*Mathf.Cos(a)+View.transform.up*Mathf.Sin(a))*size);}
        }
        void OnDestroy(){foreach(var line in lines)if(line&&line.sharedMaterial)Destroy(line.sharedMaterial);}
    }
}
