using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UIElements;
namespace JunkyardRocketClub
{
    public sealed partial class XRToolkitWorkshopUI
    {
        Surface assemblyGoal;LineRenderer goalTether;Material goalLineMaterial;Label goalStatus,goalMass;VisualElement goalStatusDot;
        readonly Vector3[] goalLine=new Vector3[25];
        public Surface AssemblyGoalTip=>assemblyGoal;
        public LineRenderer AssemblyGoalTether=>goalTether;
        public string AssemblyStatusText=>AssemblyCondition(out _);
        string AssemblyCondition(out XRUIColorRole colour)
        {
            colour=XRUIColorRole.WindowMuted;
            if(!S.bottle)return "缺瓶体 · 从材料取用";
            if(!S.HasCustomNozzle)return "缺喷嘴 · 装到瓶口";
            if(!Club.Build.Preflight(out var error))
            {
                colour=XRUIColorRole.PressureWarning;
                if(error.Contains("顶部已有头锥"))return "顶部接口冲突";
                if(error.Contains("额外喷嘴"))return "拆下串联瓶的额外喷嘴";
                return error.Split('，','。','\n')[0];
            }
            if(Club.Mass>HeightCareerRules.Active.maximumMass)
            {colour=XRUIColorRole.PressureWarning;return "超重 · 需减轻 "+((Club.Mass-HeightCareerRules.Active.maximumMass)*1000).ToString("F0")+" g";}
            if(Club.Rankings&&Club.Rankings.Participating&&S.BuildCost>Club.Rankings.Challenge.budget)
            {colour=XRUIColorRole.PressureWarning;return "超出挑战预算";}
            if(Club.CanAddPower)
            {
                if(S.fill<=.01f)return "待加液体";
                if(Club.PreparedPressure<12)return "待加压";
                if(Club.PreparedPressure>Club.WeakestBottle*1.23f){colour=XRUIColorRole.PressureDanger;return "压力危险 · 可能爆裂";}
                if(Club.PreparedPressure>Club.WeakestBottle){colour=XRUIColorRole.PressureWarning;return "压力偏高 · 留意结构";}
                return FreeRoomActive?"可放置火箭":"可送上发射台";
            }
            return "组装就绪 · 可准备动力";
        }
        string CompactBenchHint()
        {
            if(AvatarEditing||TutorialActive)return "";
            if(RoomMode)
            {
                var f=Club.Friends;if(!string.IsNullOrEmpty(f.BusyError))return f.BusyError;
                if(f.Network.State?.phase==Multiplayer.HeightMatchPhase.Computing||f.Network.State?.phase==Multiplayer.HeightMatchPhase.Buffering)return "正在准备共同发射";
                if(f.Network.State?.phase!=Multiplayer.HeightMatchPhase.Building)return "";
                return f.LimitedMaterials?"材料剩余 "+f.MaterialsRemaining:"预算 "+S.BuildCost+" / "+f.Budget;
            }
            if(S.phase==SessionPhase.Flying)return "飞行中";
            if(S.phase==SessionPhase.Result)return "试飞完成 · 返回改配";
            if(S.phase==SessionPhase.Countdown)return "倒计时 · 轻触圆环取消";
            if(S.IsTransferring)return "传送中";
            if(Table.Spatial.Held)
            {
                if(Table.Spatial.Materials.IsOverRecycle(Table.Spatial.Held))return "松手回收";
                if(Table.Spatial.Sockets.Count==0)return "先装瓶体或连接件";
                return Table.Spatial.BottlePlacementHint??Table.Spatial.FinPlacementHint??(Table.Spatial.SocketReady?"已对齐 · 松手安装":"靠近亮色接口");
            }
            return "";
        }
        void CreateAssemblyGoal()
        {
            assemblyGoal=NewSurface("assembly-goal-tip",new Vector2(320,172));assemblyGoal.Passive=true;assemblyGoal.Root.AddToClassList("assembly-goal-tip");
            TooltipShell(assemblyGoal,"assembly-goal-tag",true);
            Label Copy(string id,string text,int size,Vector2 at,Vector2 dimensions,bool muted=false,XRUIColorRole? ink=null)
            {var label=Text(assemblyGoal.Root,id,text,size,muted,ink);Absolute(label,at,dimensions);label.style.marginTop=label.style.marginBottom=0;label.style.whiteSpace=WhiteSpace.Normal;label.style.overflow=Overflow.Hidden;return label;}
            Copy("assembly-goal-title","",19,new Vector2(18,14),new Vector2(284,30)).style.unityFontStyleAndWeight=FontStyle.Bold;
            Copy("assembly-goal-conditions","",16,new Vector2(18,51),new Vector2(284,42),ink:XRUIColorRole.PressureWarning);
            goalStatus=Copy("assembly-status","",16,new Vector2(18,104),new Vector2(284,24));
            goalMass=Copy("assembly-mass","",16,new Vector2(18,138),new Vector2(268,24),true);
            SetInputReady(assemblyGoal,false);Show(assemblyGoal,false);
            var go=new GameObject("Current goal · assembly disk tether");go.layer=2;go.transform.SetParent(transform,false);goalTether=go.AddComponent<LineRenderer>();goalLineMaterial=new Material(Shader.Find("Universal Render Pipeline/Unlit"));goalTether.sharedMaterial=goalLineMaterial;goalTether.useWorldSpace=true;goalTether.positionCount=goalLine.Length;goalTether.startWidth=goalTether.endWidth=.0007f;goalTether.numCapVertices=4;goalTether.shadowCastingMode=ShadowCastingMode.Off;goalTether.receiveShadows=false;goalTether.enabled=false;
        }
        void RefreshAssemblyGoal()
        {
            if(assemblyGoal==null)CreateAssemblyGoal();
            bool awaitingFlight=!RoomMode&&(S.phase==SessionPhase.Flying||S.phase==SessionPhase.Countdown||S.phase==SessionPhase.Result&&!ResultReady);
            bool visible=!CarryingRoomRocket&&!TutorialActive&&!RoomMode&&!AvatarEditing&&Table.Layout.gameObject.activeInHierarchy&&(Club.CanAssemble||Club.CanAddPower||awaitingFlight)&&(DesktopUIVisible||awaitingFlight)&&!WindowFocused&&!PopoverOpen&&!ArchiveOpen&&!S.IsTransferring&&!approachTarget;
            Show(assemblyGoal,visible);goalTether.enabled=visible;if(!visible)return;
            var goal=HeightExperimentGoals.Current(S.progress);Set("assembly-goal-title",goal.title);Set("assembly-goal-conditions",goal.CompactRequirements);
            var condition=AssemblyCondition(out var statusColour);
            if(awaitingFlight)condition=S.phase==SessionPhase.Flying?"飞行中":S.phase==SessionPhase.Countdown?"即将发射":"正在结算";
            Set("assembly-status",condition);Paint(goalStatus,statusColour,0);
            if(goalStatusDot!=null)Paint(goalStatusDot,statusColour==XRUIColorRole.WindowMuted?XRUIColorRole.WindowIcon:statusColour,1);
            float mass=Club.Mass;string weight=!S.bottle?"起飞质量 —":"起飞质量 "+(mass*1000).ToString("F0")+" g";
            bool limit=goal.research!=null&&goal.research.maxMass<1000;
            if(S.bottle&&limit)weight+=" · 目标≤"+(goal.research.maxMass*1000).ToString("F0")+" g";
            Set("assembly-mass",weight);Paint(goalMass,S.bottle&&limit&&mass>goal.research.maxMass?XRUIColorRole.PressureWarning:XRUIColorRole.WindowMuted,0);
            goalLineMaterial.SetColor("_BaseColor",Colour(XRUIColorRole.WindowIcon));PositionAssemblyGoal();
        }
        Pose GoalPose(float scale)
        {
            var frame=Table.Layout.playSpaceAnchor;float radius=XRToolkitRing.TabletopRadius(scale),halfWidth=(assemblyGoal?.Size.x??320)*.32f*.82f*scale/1000;
            float workspace=XRDisplayPolicy.WorkspaceScale;
            var center=ringSurface.Transform.position+frame.rotation*new Vector3(-radius-.035f*workspace-halfWidth,.13f*workspace,.055f*workspace);
            return new Pose(center,UserFacingRotation(center));
        }
        void PositionWallet()
        {
            if(walletSurface==null||!walletSurface.Visible)return;
            float scale=PresentationScale;var pose=GoalPose(scale);
            // Match the goal card's 18px content inset; leave a 16px gap below
            // its bottom edge. Both poses use the same facing and scale.
            var size=assemblyGoal?.Size??new Vector2(320,172);
            var offset=new Vector3((-size.x*.5f+18+walletSurface.Size.x*.5f-8)/500,(-size.y*.5f-16-walletSurface.Size.y*.5f+10)/500,0);
            walletSurface.Transform.localScale=Vector3.one*.32f*.82f*scale;
            walletSurface.Transform.SetPositionAndRotation(pose.position+pose.rotation*(offset*(.32f*.82f*scale)),pose.rotation);
        }
        void PositionAssemblyGoal()
        {
            if(assemblyGoal==null||!assemblyGoal.Visible||!goalTether)return;
            float scale=PresentationScale;assemblyGoal.Transform.localScale=Vector3.one*.32f*.82f*scale;
            var frame=Table.Layout.playSpaceAnchor;var pose=GoalPose(scale);assemblyGoal.Transform.SetPositionAndRotation(pose.position,pose.rotation);
            var anchor=ringSurface.Transform.position-frame.right*(XRToolkitRing.VisualRadius*.00064f*scale)+Vector3.up*.001f;
            var hook=assemblyGoal.Transform.TransformPoint(new Vector3((assemblyGoal.Size.x*.5f-18)/500,(18-assemblyGoal.Size.y*.5f)/500,0));
            for(int i=0;i<goalLine.Length;i++){float t=i/(float)(goalLine.Length-1);goalLine[i]=Vector3.Lerp(anchor,hook,t)-Vector3.up*(Mathf.Sin(t*Mathf.PI)*.009f);}
            goalTether.SetPositions(goalLine);
        }
        void DisposeAssemblyGoal(){if(goalTether)Destroy(goalTether.gameObject);if(goalLineMaterial)Destroy(goalLineMaterial);}
    }
}
