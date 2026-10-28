using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace JunkyardRocketClub
{
    // Native vector artwork keeps the approved line icons sharp at every interface scale.
    public sealed class HeightIcon:VisualElement
    {
        readonly string kind;Color lastColor;
        public HeightIcon(string icon){kind=icon;pickingMode=PickingMode.Ignore;AddToClassList("club-icon");generateVisualContent+=Draw;}
        public void RefreshColor(){var color=resolvedStyle.color;if(color!=lastColor){lastColor=color;MarkDirtyRepaint();}}
        void Draw(MeshGenerationContext context)
        {
            var p=context.painter2D;float scale=Mathf.Min(contentRect.width,contentRect.height)/24;
            if(scale<=0)return;Vector2 Point(float x,float y)=>new Vector2((contentRect.width-24*scale)*.5f+x*scale,(contentRect.height-24*scale)*.5f+y*scale);
            p.strokeColor=resolvedStyle.color;p.lineWidth=1.55f*scale;p.lineCap=LineCap.Round;p.lineJoin=LineJoin.Round;
            void Line(params float[] points){p.BeginPath();p.MoveTo(Point(points[0],points[1]));for(int i=2;i<points.Length;i+=2)p.LineTo(Point(points[i],points[i+1]));p.Stroke();}
            void Circle(float x,float y,float radius)
            {
                float k=radius*.5522848f;p.BeginPath();p.MoveTo(Point(x+radius,y));p.BezierCurveTo(Point(x+radius,y+k),Point(x+k,y+radius),Point(x,y+radius));p.BezierCurveTo(Point(x-k,y+radius),Point(x-radius,y+k),Point(x-radius,y));p.BezierCurveTo(Point(x-radius,y-k),Point(x-k,y-radius),Point(x,y-radius));p.BezierCurveTo(Point(x+k,y-radius),Point(x+radius,y-k),Point(x+radius,y));p.Stroke();
            }
            switch(kind)
            {
                case "Bottle":Line(9,3,15,3,15,7,18,11,18,21,6,21,6,11,9,7,9,3);Line(7,13,17,13);break;
                case "Nose":Line(12,3,21,21,3,21,12,3);Line(7,17,17,17);break;
                case "Fin":Line(5,3,20,19,20,21,5,21,5,3);Line(6,16,15,16);break;
                case "Connector":Line(3,7,3,18);Line(21,7,21,18);Line(7,5,7,20);Line(17,5,17,20);Line(3,10,21,10);Line(3,15,21,15);break;
                case "Nozzle":Line(5,4,19,4,19,9,14,14,14,21,10,21,10,14,5,9,5,4);Line(5,8,19,8);break;
                case "Tape":Circle(12,12,9);Circle(12,12,5);break;
                case "Weight":Line(9,5,15,5,15,9,19,21,5,21,9,9,9,5);break;
                case "Utility":Line(14,2,5,13,11,13,9,22,20,9,13,9,14,2);break;
                case "undo":Line(9,5,4,10,9,15);Line(5,10,14,10,18,12,19,16,17,20,12,21);break;
                case "redo":Line(15,5,20,10,15,15);Line(19,10,10,10,6,12,5,16,7,20,12,21);break;
                case "camera":Line(3,7,7,7,9,4,15,4,17,7,21,7,21,20,3,20,3,7);Circle(12,13,4);break;
                case "book":Line(12,5,8,3,3,3,3,20,8,20,12,22,16,20,21,20,21,3,16,3,12,5,12,22);break;
                case "settings":for(int i=0;i<8;i++){float angle=i*Mathf.PI/4;Line(12+Mathf.Cos(angle)*7,12+Mathf.Sin(angle)*7,12+Mathf.Cos(angle)*10,12+Mathf.Sin(angle)*10);}Circle(12,12,7);Circle(12,12,3);break;
                case "help":Circle(12,12,9);Line(9,8,10,6,14,6,16,8,16,10,12,13,12,15);Circle(12,18,.5f);break;
                case "coin":Circle(12,12,9);Circle(12,12,6);break;
                case "check":Line(5,12,10,17,20,6);break;
                case "lock":Line(6,10,18,10,18,21,6,21,6,10);Line(8,10,8,6,10,3,14,3,16,6,16,10);break;
            }
        }
    }
    public sealed class HeightPaperShape:VisualElement
    {
        public HeightPaperShape()
        {
            pickingMode=PickingMode.Ignore;AddToClassList("paper-art");style.position=Position.Absolute;style.left=style.right=style.top=style.bottom=0;
            generateVisualContent+=ctx=>
            {
                float w=contentRect.width,h=contentRect.height;var p=ctx.painter2D;
                p.fillColor=new Color(0,0,0,.12f);p.BeginPath();p.MoveTo(new Vector2(0,8));p.LineTo(new Vector2(w,4));p.LineTo(new Vector2(w-2,h+3));p.LineTo(new Vector2(3,h+7));p.ClosePath();p.Fill();
                p.fillColor=new Color(241/255f,230/255f,205/255f);p.BeginPath();p.MoveTo(new Vector2(0,4));p.LineTo(new Vector2(w,0));p.LineTo(new Vector2(w-2,h-4));p.LineTo(new Vector2(3,h));p.ClosePath();p.Fill();
            };
        }
    }
    public sealed class HeightSceneShade:VisualElement
    {
        Rect focus;bool dimAll;
        public HeightSceneShade(){pickingMode=PickingMode.Ignore;style.backgroundColor=Color.clear;generateVisualContent+=Draw;RegisterCallback<GeometryChangedEvent>(_=>MarkDirtyRepaint());}
        public void SetFocus(Rect area,bool uniform)
        {if(focus==area&&dimAll==uniform)return;focus=area;dimAll=uniform;MarkDirtyRepaint();}
        void Draw(MeshGenerationContext context)
        {
            float w=contentRect.width,h=contentRect.height;if(w<1||h<1)return;
            if(dimAll)
            {var p=context.painter2D;p.fillColor=new Color(.02f,.07f,.09f,.65f);p.BeginPath();p.MoveTo(Vector2.zero);p.LineTo(new Vector2(w,0));p.LineTo(new Vector2(w,h));p.LineTo(new Vector2(0,h));p.ClosePath();p.Fill();return;}
            const int sides=64;float[] sizes={0,.65f,1,1.4f,2,5};byte[] opacity={0,0,65,140,195,215};
            var mesh=context.Allocate(sides*sizes.Length,sides*(sizes.Length-1)*6);
            var centre=new Vector2(focus.center.x*w,(1-focus.center.y)*h);float rx=Mathf.Max(90,focus.width*w*.40f),ry=Mathf.Max(90,focus.height*h*.53f);
            for(int ring=0;ring<sizes.Length;ring++)for(int i=0;i<sides;i++)
            {float a=i*Mathf.PI*2/sides;var pos=new Vector3(Mathf.Clamp(centre.x+Mathf.Cos(a)*rx*sizes[ring],0,w),Mathf.Clamp(centre.y+Mathf.Sin(a)*ry*sizes[ring],0,h),Vertex.nearZ);mesh.SetNextVertex(new Vertex{position=pos,tint=new Color32(5,18,23,opacity[ring]),uv=Vector2.zero});}
            for(int ring=0;ring<sizes.Length-1;ring++)for(int i=0;i<sides;i++)
            {int a=ring*sides+i,b=ring*sides+(i+1)%sides,c=a+sides,d=b+sides;mesh.SetNextIndex((ushort)a);mesh.SetNextIndex((ushort)c);mesh.SetNextIndex((ushort)b);mesh.SetNextIndex((ushort)b);mesh.SetNextIndex((ushort)c);mesh.SetNextIndex((ushort)d);}
        }
    }
    public sealed partial class HeightWorkshopUI
    {
        HeightSceneShade sceneShade;
        void SetupArtwork()
        {
            var previous=root.Q("scene-shade");int at=previous.parent.IndexOf(previous);var parent=previous.parent;previous.RemoveFromHierarchy();sceneShade=new HeightSceneShade{name="scene-shade"};parent.Insert(at,sceneShade);
            foreach(var button in root.Q("categories").Children())if(button is Button b){b.Add(new HeightIcon(b.userData.ToString()));b.AddToClassList("category-art");}
            void Icon(string name,string symbol,string caption)
            {var b=root.Q<Button>(name);b.text=caption;b.tooltip=caption.Length>0?caption:symbol=="settings"?"选项":"";b.Add(new HeightIcon(symbol));b.AddToClassList("icon-button");}
            Icon("undo","undo","撤销");Icon("redo","redo","重做");Icon("camera-reset","camera","视角");Icon("collection-open","book","蓝图库");Icon("settings-open","help","");
            root.Q("settings-open").tooltip="帮助与设置";
            root.Q("points").Add(new HeightIcon("coin"));
            root.Q("goal-note").Insert(0,new HeightPaperShape());
            var tape=new VisualElement{pickingMode=PickingMode.Ignore};tape.AddToClassList("paper-tape");root.Q("object-name").Add(tape);
        }
        void ConfirmClear()=>Confirm("清空这次装配？","零件会归还，已购买的材料永久保留。这次清空可以撤销。","清空工作架",()=>{S.ResetDesign();CancelSelection();});
    }
}
