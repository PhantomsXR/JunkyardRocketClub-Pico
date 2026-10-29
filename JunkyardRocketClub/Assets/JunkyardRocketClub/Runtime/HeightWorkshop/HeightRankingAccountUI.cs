using System;
using System.Threading;
using Unity.Services.Authentication;
using UnityEngine;
using UnityEngine.UIElements;
namespace JunkyardRocketClub
{
    public sealed partial class HeightWorkshopUI
    {
        CancellationTokenSource identityCancel;
        void CancelRankingIdentityFlow(){identityCancel?.Cancel();}
        async void OpenRankingAccount()
        {
            if(!owner.Rankings||owner.Rankings.IdentityBusy)return;
            if(owner.Rankings.Participating){S.Notify("退出挑战后可关联账号");return;}
            var body=OpenModal("排行榜账号");root.Q("modal-dialog").AddToClassList("ranking-account-dialog");
            var status=Label(body,"正在连接账号…","modal-copy");
            Label(body,"PC 和手机可使用同一排行榜身份。本地生涯和蓝图库分别保存在各自设备。","modal-copy");
            var receive=ActionButton(body,"在这台设备使用已有账号",BeginReceiveRankingAccount,"ranking-account-receive","secondary-button");
            var authorize=ActionButton(body,"关联一台新设备",OpenAuthorizeRankingAccount,"ranking-account-authorize","secondary-button");
            receive.SetEnabled(false);authorize.SetEnabled(false);
            ModalAction("返回排行榜",OpenRankings,"modal-close");
            try
            {
                await owner.Rankings.Source.EnsureReadyAsync();if(status.panel==null)return;
                ClubLocaleView.Set(status,"研究员 "+owner.Rankings.Source.PlayerId.Substring(Math.Max(0,owner.Rankings.Source.PlayerId.Length-5)).ToUpperInvariant()+" · 本设备已登录");
                receive.SetEnabled(true);authorize.SetEnabled(true);
            }
            catch{if(status.panel!=null)ClubLocaleView.Set(status,"暂时无法连接，可稍后重新打开。");}
        }
        void BeginReceiveRankingAccount()
        {
            Confirm("使用已有排行榜账号","这台设备会切换到另一台设备的排行榜身份。本地生涯与蓝图库会保留；本机原匿名身份的成绩不会合并。","生成关联码",ReceiveRankingAccount);
        }
        async void ReceiveRankingAccount()
        {
            if(owner.Rankings.IdentityBusy)return;
            var body=OpenModal("在原设备确认关联");root.Q("modal-dialog").AddToClassList("ranking-account-dialog");
            var text=Label(body,"正在生成关联码…","modal-copy");
            Label(body,"在原设备打开“俱乐部 → 账号 → 关联一台新设备”，输入这里的关联码。只在你自己的设备之间使用。","modal-copy");
            ModalAction("取消，保留本机账号",CloseModal,"modal-close");
            var cancel=new CancellationTokenSource();identityCancel=cancel;var auth=AuthenticationService.Instance;string previous=auth.Profile;bool linked=false;
            owner.Rankings.IdentityBusy=true;owner.Rankings.Source.Dispose();
            try
            {
                auth.SignOut();auth.SwitchProfile("jrc-link-"+Guid.NewGuid().ToString("N").Substring(0,12));
                var info=await auth.GenerateSignInCodeAsync(Application.isMobilePlatform?"手机设备":"PC 设备");cancel.Token.ThrowIfCancellationRequested();
                ClubLocaleView.Set(text,info.SignInCode+"\n等待原设备确认 · 关联码会自动过期");
                await auth.SignInWithCodeAsync(true,cancel.Token);cancel.Token.ThrowIfCancellationRequested();
                PlayerPrefs.SetString("JRC.OnlineProfile",auth.Profile);PlayerPrefs.Save();linked=true;
            }
            catch(OperationCanceledException){}
            catch{if(text.panel!=null)ClubLocaleView.Set(text,"关联码已过期或网络中断，请返回后重试。");}
            finally
            {
                if(!linked){try{auth.SignOut();auth.SwitchProfile(previous);await auth.SignInAnonymouslyAsync();}catch{}}
                if(identityCancel==cancel)identityCancel=null;cancel.Dispose();
                if(owner&&owner.Rankings){owner.Rankings.IdentityBusy=false;owner.Rankings.ReconnectSource();}
                if(linked&&this){CloseModal();OpenRankings();S.Notify("排行榜账号已关联");}
            }
        }
        void OpenAuthorizeRankingAccount()
        {
            var body=OpenModal("关联一台新设备");root.Q("modal-dialog").AddToClassList("ranking-account-dialog");
            Label(body,"先在新设备选择“使用已有账号”，然后把它显示的关联码输入这里。","modal-copy");
            var code=new TextField("关联码"){name="ranking-link-code",maxLength=12};body.Add(code);var status=Label(body,"","modal-copy");
            var next=ModalAction("检查设备",async()=>
            {
                string value=(code.value??"").Trim().ToUpperInvariant();if(value.Length<4){ClubLocaleView.Set(status,"请输入新设备上显示的关联码。");return;}
                try
                {
                    await owner.Rankings.Source.EnsureReadyAsync();var info=await AuthenticationService.Instance.GetSignInCodeInfoAsync(value);
                    Confirm("确认关联设备","将允许“"+(string.IsNullOrWhiteSpace(info.Identifier)?"新设备":info.Identifier)+"”使用你的排行榜身份。请核对关联码："+value,"确认关联",async()=>
                    {
                        try{await AuthenticationService.Instance.ConfirmCodeAsync(value);Information("设备已关联","新设备现可查看同一排行榜身份和成绩。本地生涯存档仍各自保留。");}
                        catch{Information("未能完成关联","关联码可能已过期，请在新设备重新生成后再试。");}
                    });
                }
                catch{if(status.panel!=null)ClubLocaleView.Set(status,"无法找到这个关联码，请检查拼写和有效期。");}
            },"ranking-link-check",true);
            ModalAction("返回",OpenRankingAccount,"modal-close");WorkshopControlSkin.Apply(body,Touch);
        }
    }
}
