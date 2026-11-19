using UnityEngine;
using UnityEngine.UIElements;
namespace JunkyardRocketClub
{
    public sealed partial class XRToolkitWorkshopUI
    {
        ClubProgress walletProfile;int walletBalance,walletFrom,walletSpent;float walletSpentAt=-10;
        Label walletDelta;
        public int DisplayedWalletBalance {get;private set;}
        public bool WalletSpending=>Time.unscaledTime-walletSpentAt<.85f;
        void TickWalletFeedback(bool playSpendingSound=true)
        {
            var profile=Club.PermanentProgress;int coins=profile.data.coins;
            if(walletProfile!=profile){walletProfile=profile;walletBalance=walletFrom=coins;walletSpentAt=-10;}
            if(coins!=walletBalance)
            {
                if(coins<walletBalance&&!TutorialActive&&!RoomMode)
                {walletFrom=DisplayedWalletBalance;walletSpent=walletBalance-coins;walletSpentAt=Time.unscaledTime;if(playSpendingSound)S.feedback.UIAudio("ui-spend");}
                walletBalance=coins;
            }
            float elapsed=Time.unscaledTime-walletSpentAt;
            float t=Mathf.Clamp01(elapsed/.5f);t=S.progress.data.uiReduceMotion?1:1-Mathf.Pow(1-t,3);
            DisplayedWalletBalance=WalletSpending?Mathf.RoundToInt(Mathf.Lerp(walletFrom,coins,t)):coins;
            Set("points-label",DisplayedWalletBalance.ToString());
            var balance=mobileSurface?.Root.Q<Label>("economy-balance");
            if(balance!=null)balance.text="金币 "+DisplayedWalletBalance;
            if(walletDelta==null)return;
            var host=WindowFocused?balance:walletSurface?.Root;
            if(!WalletSpending||host==null){walletDelta.style.display=DisplayStyle.None;return;}
            if(walletDelta.parent!=host)host.Add(walletDelta);
            walletDelta.text="−"+walletSpent;walletDelta.style.display=DisplayStyle.Flex;
            walletDelta.style.position=Position.Absolute;walletDelta.style.left=host==balance?160:140;
            walletDelta.style.top=(host==balance?0:20)-(S.progress.data.uiReduceMotion?0:Mathf.Clamp01(elapsed/.85f)*10);
            walletDelta.style.opacity=Mathf.Clamp01((.85f-elapsed)/.3f);
        }
    }
}
