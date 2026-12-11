using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
namespace JunkyardRocketClub
{
    // The MR shell hosts the shipped mobile pages, not a second implementation of
    // archive, settings, progression, ranking, or multiplayer transactions.
    public sealed partial class HeightWorkshopUI
    {
        bool sharedWindowsOnly,sharedRefreshing;
        public Action SharedTreeChanged;
        public Action SharedPageChanging;
        public bool SharedWindowsOnly=>sharedWindowsOnly;
        public bool SharedModalOpen=>modalOpen||CollectionOpen;
        public VisualElement SharedRoot=>root;
        public bool SharedTabletopWindow=>sharedWindowsOnly&&friends&&friends.Active&&!CollectionOpen&&
            (modalOpen?sharedTabletopModal:friends.InRoom||friends.Network.State?.phase==Multiplayer.HeightMatchPhase.Lobby||friends.Network.State?.phase==Multiplayer.HeightMatchPhase.Building);
        bool sharedTabletopModal;
        public bool SharedRoomOverview=>sharedWindowsOnly&&friends&&friends.Active&&(friends.InRoom||friends.Network.State?.phase==Multiplayer.HeightMatchPhase.Building);
        string nativeMemberKey;Multiplayer.HeightLanSession nativeMemberNetwork;
        string MemberViewKey=>friends&&friends.Active&&friends.Network.State!=null?friends.Network.State.round.ToString()+"/"+friends.Network.State.phase:"";
        public void UseNativeMemberControls(){nativeMemberNetwork=friends.Network;nativeMemberKey=MemberViewKey;}
        public bool NativeRoomPhases {get;set;}
        public bool SharedWindowOpen=>modalOpen||CollectionOpen||(!sharedWindowsOnly||!NativeRoomPhases||!NativeRoomPhaseVisible)&&(friends&&friends.Active&&!friends.Connecting&&friends.Network.State!=null&&!friends.AssemblySurface&&!SharedRoomOverview&&(nativeMemberNetwork!=friends.Network||nativeMemberKey!=MemberViewKey));
        bool NativeRoomPhaseVisible=>friends&&friends.Active&&friends.Network.State!=null&&
            (!friends.Network.Connected||Multiplayer.HeightMatchMRPhase.Native(friends.Network.State.phase));
        public void OpenSharedRoomMenu(){ShowFriendMenu();RefreshSharedWindows();}
        bool SharedFriendLayerVisible=>!SharedModalOpen&&!SharedRoomOverview&&SharedWindowOpen;
        public void SetupSharedWindows(HeightWorkshop workshop,UIDocument host,VisualElement container)
        {
            owner=workshop;owner.AttachSharedWindowUI(this);sharedWindowsOnly=true;xrWorkspace=true;
            document=host;settings=host.panelSettings;root=container;
            Resources.Load<VisualTreeAsset>("HeightWorkshop").CloneTree(root);hud=root.Q("height-hud");
            root.AddToClassList("xr-mobile-windows");
            foreach(string name in new[]{"HeightWorkshopStyles","WorkshopSettings","HeightFriendsStyles","HeightRankingStyles","LocaleStyles","XRUI/XRSharedWindows"})
            {var style=Resources.Load<StyleSheet>(name);if(style)root.styleSheets.Add(style);}
            root.style.unityFontDefinition=FontDefinition.FromSDFFont(ClubLocaleFonts.UI);
            WorkshopControlSkin.Apply(root,true);
            hud.AddToClassList("touch");hud.AddToClassList("compact");hud.AddToClassList("narrow");
            Show("modal-layer",false);
            var dismiss=root.Q<Button>("modal-dismiss");commands[dismiss]=CloseModal;ConfigureXRClickable(dismiss,CloseModal);
            thumbnails=gameObject.AddComponent<HeightBlueprintPreview>();thumbnails.Setup(S);
            collection=gameObject.AddComponent<HeightCollectionPanel>();collection.Setup(owner,root);
            SetupFriendsUI(owner.Friends);SetupRankings();SetRankingSource(owner.Rankings.Source);RankingChallengeRequested=owner.Rankings.Enter;
            ClubLocale.Changed+=OnLocaleChanged;
            HideSharedHUD();root.RegisterCallback<KeyDownEvent>(KeyDown,TrickleDown.TrickleDown);
        }
        public void OpenSharedWindow(string id)
        {
            if(sharedWindowsOnly&&friends&&friends.Active&&new[]{"collection-open","ranking-open","goal-open","club-journey","economy","economy-avatar","save-blueprint"}.Contains(id))return;
            if(modalOpen)CloseModal();if(CollectionOpen)collection.Close();
            switch(id)
            {
                case "collection-open":collection.Open();break;
                case "friends-open":OpenFriends();break;
                case "room-members":if(friends.Active)ShowFriendMembers();break;
                case "room-rules":if(friends.Active)ShowFriendRules();break;
                case "room-leave":if(friends.Active)LeaveFriends();break;
                case "room-details":if(friends.Active)ShowFriendBuildDetails();break;
                case "room-match-data":if(friends.Active&&friends.Network.State?.phase==Multiplayer.HeightMatchPhase.Complete)ShowFriendMatchData();break;
                case "ranking-open":OpenRankings();break;
                case "goal-open":OpenClubProgression(1);break;
                case "club-journey":OpenClubProgression(0);break;
                case "economy":OpenEconomy();break;
                case "economy-avatar":OpenEconomy(2);break;
                case "save-blueprint":collection.SaveCurrent();break;
                default:Settings();break;
            }
            RefreshSharedWindows();
        }
        public bool InvokeSharedRoomInvite()
        {
            if(!friends||!friends.Active||!friends.Network.Connected||string.IsNullOrWhiteSpace(friends.Network.Invite))return false;
            CopyFriendInvite();return true;
        }
        public void InvokeSharedRoomPrimary(){if(friends&&friends.Active)FriendPrimary();RefreshSharedWindows();}
        public void OpenSharedInformation(string title,string message){Information(title,message);RefreshSharedWindows();}
        public void OpenSharedConfirmation(string title,string message,string yes,Action accepted){Confirm(title,message,yes,accepted);RefreshSharedWindows();}
        public void CloseSharedWindows(){if(modalOpen)CloseModal();if(CollectionOpen)collection.Close();RefreshSharedWindows();}
        void HideSharedHUD()
        {
            foreach(var child in hud.Children())if(child.name!="modal-layer"&&child.name!="collection-panel"&&child.name!="friends-layer")child.style.display=DisplayStyle.None;
            root.Q("collection-panel").style.display=CollectionOpen&&!modalOpen?DisplayStyle.Flex:DisplayStyle.None;
            if(friendLayer!=null)friendLayer.style.display=SharedFriendLayerVisible?DisplayStyle.Flex:DisplayStyle.None;
        }
        void RefreshSharedWindows()
        {
            if(root==null||sharedRefreshing)return;sharedRefreshing=true;
            try
            {
                ApplyPreferences();
                // World scale already applies the accessibility zoom. The phone's
                // bounded-screen text enlargement must not zoom the MR page twice.
                hud.EnableInClassList("friends-large",false);
                RefreshFriends();HideSharedHUD();RefreshLayout();RefreshRankingLayout();
                ClubLocaleView.ApplyTree(root);FitFriendButtons();SharedTreeChanged?.Invoke();
            }
            finally{sharedRefreshing=false;}
        }
        void TickSharedWindows()
        {
            if(root==null)return;timer+=Time.unscaledDeltaTime;if(timer<.1f)return;timer=0;
            // Network discovery and match clocks keep the original mobile update path.
            if(SharedWindowOpen||friends&&friends.Active)RefreshSharedWindows();
        }
        void BuildSharedQualitySetting(VisualElement card)
        {
            SettingsChoice(card,"画质模式","头显保持 XR 刷新率，调整三维场景的渲染清晰度。","settings-quality",new[]{"清晰","省电"},UnityEngine.XR.XRSettings.eyeTextureResolutionScale>=.95f?0:1,
                i=>{UnityEngine.XR.XRSettings.eyeTextureResolutionScale=XRDisplayPolicy.EyeResolutionScale(i==0);PlayerPrefs.SetInt("JRC.XR.HighQuality",i==0?1:0);});
        }
    }
}
