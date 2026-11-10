using System;
using System.Linq;
using UnityEngine;

namespace JunkyardRocketClub
{
    public sealed partial class HeightWorkshop
    {
        bool changingSupport;
        public bool SelectGas(string gas)
        {
            if(!CanAddPower||!RocketGasDefinition.Known(gas)||session.progress.SupportActive&&gas!="air")return false;
            if(session.gasId==gas)return true;session.BeginDesignEdit();ResetAirCharge();session.gasId=gas;session.SaveBlueprint();return true;
        }
        void ReviewMaterialLaunch(Action launch)
        {
            // Consume a just-finished result/preparation transition before opening
            // a financial dialog; its normal cleanup must not dismiss the quote.
            var toolkit=XRUI?.Toolkit;if(toolkit!=null)toolkit.Refresh();
            var progress=session.progress;var quote=progress.QuoteMaterials(session.CaptureMaterialManifest());
            if(!quote.validSupplies){session.Notify("动力设置无效，请重新准备。");return;}
            if(progress.HasPermanentWallet&&progress.data.coins<quote.Total)
            {session.Notify("还差 "+(quote.Total-progress.data.coins)+" 金币");if(UI)UI.OpenEconomy();else toolkit?.OpenUtility("points");return;}
            void Accept(){session.ApproveMaterialQuote(quote);launch();}
            if(quote.NeedsConfirmation)
            {
                if(toolkit!=null)
                {
                    string message="本次 "+quote.Total+" 金币\n余额 "+progress.data.coins+" → "+(progress.data.coins-quote.Total);
                    toolkit.Confirm("发射费用",message,Accept,"确认发射");
                }
                else if(UI)UI.ConfirmMaterialLaunch(quote,Accept);
                else session.Notify("缺少材料，需先确认补料费用；本次未发射或扣费。");
            }
            else Accept();
        }
        public static SavedDesign SupportDesign(RocketPartDefinition[] catalog)
        {
            var design=Multiplayer.HeightMatchRules.Starter(catalog);design.name="社团支援套件";design.fill=.3f;design.tape="";
            design.pieces.First(p=>p.id=="P02").id="P01";return design;
        }
        public static SavedDesign RecoveryStarterDesign(RocketPartDefinition[] catalog)
        {
            var design=SupportDesign(catalog);design.name="基础回收方案";
            design.nodes.Add(new BuildNode{instanceId="recovery-device",definitionId="U06",parentId="root",socket="body"});return design;
        }
        public bool LoadRecoveryStarter()
        {
            var wallet=session.progress;
            if(!session.CanEdit||!wallet.HasPermanentWallet||wallet.SupportActive)return false;
            if(Step==HeightStep.Power)Back();if(!session.CanChangeMission)return false;
            // An unfamiliar streamer is purchased only through the explicit UI
            // confirmation. Other missing physical items are quoted at takeoff.
            if(!wallet.Owns(session.shop.catalog.First(p=>p.id=="U06"))&&!wallet.BuyMaterial("U06",1))return false;
            if(!session.RestoreDesign(RecoveryStarterDesign(session.shop.catalog)))return false;
            wallet.EnsureContracts();var basic=wallet.data.contracts.Where(c=>c.kind=="repeat"||c.kind=="budget"||c.kind=="single").OrderByDescending(c=>c.progress).First();
            wallet.SelectContract(basic.id);session.Notify("已装配基础回收方案；补料在发射前逐项确认。完成两次试飞领取当前基础委托。");UI?.Refresh();return true;
        }
        public static bool SupportDesignMatches(SavedDesign design)
        {
            if(design?.saved!=true||design.nodes?.Count!=0||design.pieces?.Count!=6||design.liquid!="water"||design.gasId!="air"||
                Mathf.Abs(design.fill-.3f)>.001f||Mathf.Abs(design.preparedPressure-48)>.05f||Mathf.Abs(design.launchAngle)>.001f||
                Mathf.Abs(design.power-.65f)>.001f||design.nozzleMode!=1||!string.IsNullOrEmpty(design.tape))return false;
            if(design.pieces.Count(p=>p.id=="B02")!=1||design.pieces.Count(p=>p.id=="N01")!=1||design.pieces.Count(p=>p.id=="P01")!=1||design.pieces.Count(p=>p.id=="F01")!=3)return false;
            var fins=design.pieces.Where(p=>p.id=="F01").ToArray();
            for(int i=0;i<3;i++)
            {
                float angle=i*120;var p=fins.FirstOrDefault(p=>p.slot==10+i);
                if(p==null||!p.freePose||Vector3.Distance(p.position,Quaternion.Euler(0,angle,0)*new Vector3(.067f,-.36f*.25f,0))>.001f||Quaternion.Angle(p.rotation,Quaternion.Euler(0,angle,0))>.1f)return false;
            }
            return true;
        }
        public bool StartSupportTask()
        {
            if(!session.CanEdit||!session.progress.CanStartSupport)return false;
            var original=session.CaptureDesign();if(!session.progress.BeginSupport(original))return false;
            changingSupport=true;Step=HeightStep.Assembly;
            try
            {
                session.ClearAssembly();
                if(!session.RestoreDesign(SupportDesign(session.shop.catalog)))
                {session.progress.EndSupport();if(original.saved)session.RestoreDesign(original);return false;}
            }
            finally{changingSupport=false;}
            session.ResetDesignHistory();
            Step=HeightStep.Power;session.fill=.3f;session.gasId="air";session.launchAngle=0;session.nozzleMode=1;session.launchPower=.65f;PreparedPressure=48;
            session.SaveBlueprint();session.Notify("支援任务 · 固定借用套件飞过 5 m，每次合格 +4 金币；不叠加普通委托。");UI?.Refresh();return true;
        }
        public bool EndSupportTask()
        {
            if(!session.progress.SupportActive||!session.CanEdit)return false;
            var original=session.progress.EndSupport();if(original==null)return false;
            session.ClearAssembly();Step=HeightStep.Assembly;if(original.saved)session.RestoreDesign(original);
            session.ResetDesignHistory();
            session.SaveBlueprint();session.Notify("已归还支援套件，恢复原来的蓝图。金币面板可换用基础回收方案，补料后继续委托。");UI?.Refresh();return true;
        }
    }
    public sealed partial class HeightWorkshopUI
    {
        public void ConfirmMaterialLaunch(ClubMaterialQuote quote,Action accept)
        {Confirm("发射费用","本次 "+quote.Total+" 金币\n余额 "+S.progress.data.coins+" → "+(S.progress.data.coins-quote.Total),"确认发射",accept);}
    }
}
