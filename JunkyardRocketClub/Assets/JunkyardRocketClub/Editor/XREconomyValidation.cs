#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        [MenuItem("Junkyard Rocket Club/Validation/Economy V3 native XR (no build)")]
        public static void ValidateEconomy()
        {SessionState.SetBool("JRC.XR.EconomyOnly",true);ValidateToolkitUI("economy-v2-native");}
        static async Task VerifyEconomy(WorkshopSession s,XRToolkitWorkshopUI ui,Func<string,Task> tap,Action<bool,string> check)
        {
            string folder=Path.GetFullPath("../Design/SuppliesV1/MR");Directory.CreateDirectory(folder);
            string path=Path.Combine(Path.GetTempPath(),"jrc-economy-ui-"+Guid.NewGuid().ToString("N"),"height-career.json");
            var wallet=new ClubProgress(path,true);wallet.data.tutorialSkipped=true;wallet.data.waterRocketHelpIntroduced=true;wallet.data.uiReduceMotion=true;s.progress=wallet;s.bestHeight=0;s.ReloadFlightReports();
            var club=s.heightWorkshop;var appearance=club.GetComponent<ClubSceneAppearance>();
            string pref=PlayerPrefs.GetString(XRAvatarSelection.PreferenceKey,""),recipe=PlayerPrefs.GetString(XRAvatarSelection.RecipeKey,"");
            bool hasPref=PlayerPrefs.HasKey(XRAvatarSelection.PreferenceKey),hasRecipe=PlayerPrefs.HasKey(XRAvatarSelection.RecipeKey);
            void Capture(string name){CaptureUsabilityDetail(s,name,ui.Popup.Transform.position,-ui.Popup.Transform.forward*.43f,folder,60);}
            try
            {
                check(XRAvatarSelection.Save(new XRAvatarRecipe()),"Default appearance remains freely equipable for a new career");
                await tap("points");await Frames(8);check(ui.Popup.Root.Q("economy-balance")!=null&&ui.Popup.Root.Query<Button>().ToList().Count(b=>b.name.StartsWith("contract-select-"))==3,"Wallet tile opens the shared native commission board with three choices");Capture("01-commissions");
                var repeat=wallet.data.contracts.First(c=>c.kind=="repeat");await tap("contract-select-"+repeat.id);check(wallet.SelectedContract.kind=="repeat","Native commission selection saves the selected experiment");
                await tap("economy-tab-1");check(ui.Popup.Root.Q<Button>("economy-material-B06")!=null,"High-capacity material is visible at zero best height");Capture("02-materials");
                await tap("economy-tab-2");await tap("economy-item-palette:gold");int money=wallet.data.coins;await tap("economy-wish-add");
                check(wallet.data.wishedItem=="palette:gold"&&wallet.data.coins==money&&ui.Popup.Root.Q("economy-wish")!=null,"Adding a cosmetic goal displays its remaining cost without spending coins");
                // A funded, isolated fixture exercises purchase UI without changing real savings.
                wallet.data.coins=1000;await tap("economy-item-palette:gold");await tap("economy-buy");await tap("modal-confirm");
                check(wallet.data.coins==880&&wallet.OwnsStoreItem("palette:gold"),"Native confirmation buys a permanent palette from the personal wallet exactly once");
                await tap("economy-item-palette:gold");await tap("economy-preview-avatar");await Frames(16);check(ui.AvatarEditing&&ui.AvatarStage?.Avatar&&ui.AvatarStage.Avatar.Assembly.Recipe.palette=="gold","Store preview opens the current modular tabletop avatar renderer");
                CaptureUsabilityDetail(s,"03-avatar-preview",s.Tabletop.Layout.assemblyAnchor.position+Vector3.up*.13f,s.Tabletop.Layout.playSpaceAnchor.rotation*new Vector3(.17f,.20f,-.48f),folder,60);
                await tap("primary");check(XRAvatarSelection.Recipe.palette=="gold"&&wallet.data.coins==880,"Equipping an owned cosmetic saves its recipe without another purchase");
                await tap("points");await tap("economy-tab-3");await tap("economy-item-scene:dusk");await tap("economy-preview-scene");await Frames(20);
                check(appearance.AppliedTheme=="dusk"&&!wallet.OwnsTheme("dusk"),"Scene preview changes presentation without granting ownership");Capture("04-scene-preview");
                await tap("modal-close");await Frames(20);check(appearance.AppliedTheme=="daylight","Leaving preview restores the equipped scene");
                await tap("economy-item-scene:dusk");await tap("economy-buy");await tap("modal-confirm");await Frames(20);
                check(wallet.data.coins==430&&wallet.data.sceneTheme=="dusk"&&appearance.AppliedTheme=="dusk","Confirmed scene purchase persists and equips the selected lighting theme");Capture("05-scene-owned");
                await tap("modal-close");await Frames(10);
                RocketPartDefinition D(string id)=>s.shop.catalog.First(p=>p.id==id);
                s.ClearAssembly();check(club.Install(D("B02"),1)&&club.Install(D("P01"),1)&&club.Install(D("F01"),3)&&club.Install(D("N01"),1),"Starter materials still build a complete real rocket after spending on cosmetics");
                s.Tabletop.Workspace.Controller.CancelSelection();ui.Refresh();await Frames(10);
                async Task Launch()
                {
                    if(club.CanAssemble)club.Advance();
                    await Until(()=>club.CanAddPower,"Economy preparation",10);club.SetFill(.3f);club.SetPressure(48);club.Advance();
                    if(ui.Popup?.Root.Q<Button>("modal-confirm")!=null)await tap("modal-confirm");
                    await Until(()=>s.phase==SessionPhase.Flying||s.phase==SessionPhase.Result,"Economy real launch",20);
                    await Until(()=>s.phase==SessionPhase.Result&&ui.ResultReady,"Economy real flight settlement",100);await Frames(16);
                }
                money=wallet.data.coins;await Launch();var first=s.LastReport;
                check(ClubProgress.ValidEconomyFlight(first)&&first.earnedCoins==0&&wallet.data.coins==money-first.materials.operating-first.materials.purchasedCost,"Actual scene physics settles one operating fee and physical material returns into the isolated career");
                check(wallet.SelectedContract.progress==1&&first.economyReward.contractProgress==1,"Actual flight records the first step on the selected recurring commission");
                club.RetrySame();await Until(()=>club.CanAddPower&&!s.IsTransferring,"Prepare repeat experiment",12);await Launch();
                check(s.LastReport.earnedCoins==24&&s.LastReport.economyReward.contract==24&&wallet.data.coins==money-first.materials.operating-first.materials.purchasedCost-s.LastReport.materials.operating-s.LastReport.materials.purchasedCost+24,"A second actual unchanged flight completes the commission and pays the configured reward");
                check(s.LastReport.missionSucceeded&&wallet.Owns(D("J01")),"Completed experiment status and its basic connector reward agree with settlement");
                await Frames(10);var output=JsonUtility.ToJson(s.LastReport,true);File.WriteAllText(Path.Combine(folder,"real-flight.json"),output);
                CaptureUsabilityDetail(s,"06-real-settlement",ui.Result.Transform.position,-ui.Result.Transform.forward*.46f,folder,60);
                int settled=wallet.data.coins;check(wallet.SettleEconomy(s.LastReport,s.shop.catalog)==0&&wallet.data.coins==settled,"Reopening the actual result cannot duplicate its reward");
                wallet.Save();var reopened=new ClubProgress(wallet.SavePath,true);check(reopened.OwnsStoreItem("palette:gold")&&reopened.OwnsTheme("dusk")&&reopened.data.coins==wallet.data.coins,"Actual purchases, scene choice, and earned money survive reopening the save");
                club.RetrySame();await Until(()=>s.CanEdit&&!s.IsTransferring,"Native support return to bench",12);await Frames(24);wallet.data.coins=0;
                await tap("points");await tap("support-start");await Frames(12);
                check(wallet.SupportActive&&HeightWorkshop.SupportDesignMatches(s.CaptureDesign()),"Native fingertip starts a fixed sponsored kit without adding personal stock");
                check(!club.SelectGas("helium")&&s.gasId=="air","A sponsored support kit cannot switch to paid experimental gas");
                CaptureUsabilityDetail(s,"07-support-kit",s.Tabletop.Layout.assemblyAnchor.position+Vector3.up*.13f,s.Tabletop.Layout.playSpaceAnchor.rotation*new Vector3(.17f,.20f,-.48f),folder,60);
                await tap("points");await tap("support-end");check(!wallet.SupportActive,"Native fingertip returns the loan kit and restores the earlier blueprint");
                wallet.data.coins=20;await tap("points");await tap("recovery-starter");await tap("modal-confirm");await Frames(12);
                check(wallet.data.coins==20&&s.CaptureDesign().nodes.Any(n=>n.definitionId=="U06"),"Native fingertip loads the researched recovery blueprint without charging a design fee");
                CaptureUsabilityDetail(s,"08-recovery-starter",s.Tabletop.Layout.assemblyAnchor.position+Vector3.up*.13f,s.Tabletop.Layout.playSpaceAnchor.rotation*new Vector3(.17f,.20f,-.48f),folder,60);
                await tap("points");await tap("economy-tab-1");
                foreach(string id in new[]{"R04","U08"}){await tap("economy-material-"+id);await tap("economy-buy");await tap("modal-confirm");}
                check(wallet.data.coins==16&&wallet.StockCount("R04")==1&&wallet.StockCount("U08")==1,"Native fingertip purchases both functional consumables at physical unit prices");
                await tap("modal-close");var paidDesign=HeightWorkshop.RecoveryStarterDesign(s.shop.catalog);paidDesign.tape="R04";paidDesign.gasId="helium";
                paidDesign.nodes.Add(new BuildNode{instanceId="native-impact-pad",definitionId="U08",parentId="root",socket="body"});
                check(s.RestoreDesign(paidDesign),"Native workshop restores the actual bought consumable assembly");
                club.Advance();await Frames(8);club.SetPressure(48);club.Advance();await Frames(12);
                check(ui.Popup?.Root.Query<Label>().ToList().Any(l=>l.text.Contains("推进剂 1"))==true,"Native world-space confirmation displays the real propellant price");
                CaptureUsabilityDetail(s,"09-supply-quote",ui.Popup.Transform.position,-ui.Popup.Transform.forward*.46f,folder,60);
                await tap("modal-close");check(wallet.data.coins==16&&wallet.StockCount("R04")==1&&wallet.StockCount("U08")==1&&wallet.data.pendingMaterials==null,"Native cancellation preserves both owned consumables and the gas wallet");
                await tap("points");await tap("contract-refresh");check(wallet.data.coins==16&&wallet.data.contracts.Count>=3,"Native fingertip refreshes unstarted objectives without spending career money");await tap("modal-close");
                var host=new GameObject("Economy theme host").AddComponent<JunkyardRocketClub.Multiplayer.HeightLanSession>();
                var guest=new GameObject("Economy theme guest").AddComponent<JunkyardRocketClub.Multiplayer.HeightLanSession>();
                try
                {
                    host.Configure(s.shop.catalog,WorkshopAssets.Active.matchWorld);guest.Configure(s.shop.catalog,WorkshopAssets.Active.matchWorld);
                    await host.Host("主题房主");await Until(()=>host.Connected,"Theme host TLS connection",15);
                    var invite=new Uri(host.Invite);string local=JunkyardRocketClub.Multiplayer.HeightLanSession.MakeInvite("127.0.0.1",invite.Port,invite.AbsolutePath.Trim('/'));
                    await guest.Join(local,"主题访客");await Until(()=>guest.Connected,"Theme guest TLS connection",15);
                    check(host.SetSceneTheme("dusk"),"Room authority accepts the host scene selection");
                    await Until(()=>guest.State?.sceneTheme=="dusk","Theme snapshot over real TLS",8);
                    check(guest.State.sceneTheme=="dusk"&&host.State.roomId==guest.State.roomId,"A real TLS guest receives the same scene theme in the authoritative room snapshot");
                }
                finally{host.Dispose();guest.Dispose();UnityEngine.Object.Destroy(host.gameObject);UnityEngine.Object.Destroy(guest.gameObject);}
            }
            finally
            {
                if(hasPref)PlayerPrefs.SetString(XRAvatarSelection.PreferenceKey,pref);else PlayerPrefs.DeleteKey(XRAvatarSelection.PreferenceKey);
                if(hasRecipe)PlayerPrefs.SetString(XRAvatarSelection.RecipeKey,recipe);else PlayerPrefs.DeleteKey(XRAvatarSelection.RecipeKey);PlayerPrefs.Save();
                appearance.EndPreview();
            }
        }
    }
}
#endif
