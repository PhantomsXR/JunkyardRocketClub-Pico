using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace JunkyardRocketClub
{
    [Serializable] public sealed class BlueprintPart { public string id,finGroup; public int slot; public bool freePose; public Vector3 position; public Quaternion rotation; }
    [Serializable] public sealed class ClubSave
    {
        public string gasId="air";
        public int version=1,coins,goals,recordBands,activeMission;
        public bool heightCatalogMigrated,tutorialSkipped,waterRocketHelpIntroduced;
        public bool xrTutorialCompleted,xrTutorialSkipped,xrFreeRoom;
        public int tutorialStep;
        public string tutorialFirstFlightId;public bool tutorialCompletionSeen;
        public List<BuildNode> buildNodes=new List<BuildNode>();
        public List<SavedDesign> library=new List<SavedDesign>();
        public int nozzleMode=1;
        public int selectedDesign;
        public SavedDesign[] designs=new SavedDesign[]{new SavedDesign(),new SavedDesign()};
        public List<WorkshopExhibit> exhibits=new List<WorkshopExhibit>();
        public float launchAngle;
        public List<string> completedMissions=new List<string>();
        public float best,water=.3f,seatLift;
        public float[] weatherBest=new float[4];
        public bool muted,xrMusicMuted,xrAmbienceMuted;
        public float uiScale=1;public bool uiLeftHanded,uiReduceMotion,uiHighContrast,uiReduceTransparency;public string heightDesignName;
        public List<string> owned=new List<string>(),settled=new List<string>();
        public List<BlueprintPart> blueprint=new List<BlueprintPart>();
        public string tape;
        public string liquid="water";
        public float launchPower=.65f;
        public int heightRulesVersion,heightGrantCount;
        public List<float> heightMilestones=new List<float>();
        public List<string> heightResearch=new List<string>();
        public string heightFocusGoal;
        public int clubProgressionVersion,legacyHeightAccess=-1;
        public string clubBadge;
        public List<ClubAchievementWork> clubWorks=new List<ClubAchievementWork>();
        public float preparedPressure;
        public int padLevel=1;
        public bool chemicalUnlocked;
        public int economyVersion,contractSequence;
        public string activeContract,sceneTheme="daylight";
        public List<string> storeOwned=new List<string>();
        public List<ClubPurchase> purchases=new List<ClubPurchase>();
        public List<ClubContract> contracts=new List<ClubContract>();
        public List<string> recentContracts=new List<string>();
        public List<string> completedContractKinds=new List<string>();
        public string wishedItem;
        public int inventoryVersion;
        public List<ClubMaterialStock> stock=new List<ClubMaterialStock>();
        public List<string> materialGrants=new List<string>();
        public ClubMaterialFlight pendingMaterials;
        public string inventoryNotice;
        public bool supportActive;
        public SavedDesign supportReturnDesign;
    }
    public sealed partial class ClubProgress
    {
        public static readonly float[] Targets={10,20,35,50,70,95,125,160};
        public ClubSave data;
        readonly string path;
        public string SavePath=>path;
        public bool HeightEconomy {get;}
        public ClubProgress(string savePath=null,bool heightEconomy=false)
        {
            HeightEconomy=heightEconomy;
            path=savePath??Path.Combine(Application.persistentDataPath,"club-save-v1.json");
            data=Read(path)??Read(path+".bak")??new ClubSave();
            NormalizeOptionalRecords();
            data.uiScale=float.IsFinite(data.uiScale)&&data.uiScale>0?Mathf.Clamp(data.uiScale,1,1.5f):1;
            data.coins=Mathf.Clamp(data.coins,0,100000);data.best=float.IsFinite(data.best)?Mathf.Clamp(data.best,0,1000000):0;
            data.goals=Mathf.Clamp(data.goals,0,Targets.Length);data.recordBands=Mathf.Clamp(data.recordBands,0,200);
            data.exhibits??=new List<WorkshopExhibit>();data.exhibits.RemoveAll(e=>e==null||e.report?.design==null);
            data.launchAngle=float.IsFinite(data.launchAngle)?Mathf.Clamp(data.launchAngle,0,15):0;
            data.completedMissions??=new List<string>();data.activeMission=NextMissionIndex;
            data.library??=new List<SavedDesign>();data.library.RemoveAll(d=>d==null);
            foreach(var d in data.library){d.nodes??=new List<BuildNode>();d.pieces??=new List<BlueprintPart>();if(string.IsNullOrEmpty(d.libraryId))d.libraryId=Guid.NewGuid().ToString("N");}
            data.buildNodes??=new List<BuildNode>();
            data.owned??=new List<string>();data.settled??=new List<string>();data.blueprint??=new List<BlueprintPart>();
            data.launchPower=Mathf.Clamp(data.launchPower<=0?.65f:data.launchPower,.45f,.85f);
            if(data.designs==null||data.designs.Length!=2)data.designs=new[]{new SavedDesign(),new SavedDesign()};
            for(int i=0;i<2;i++){data.designs[i]??=new SavedDesign();data.designs[i].pieces??=new List<BlueprintPart>();data.designs[i].nodes??=new List<BuildNode>();
                if(string.IsNullOrWhiteSpace(data.designs[i].name))data.designs[i].name="试验号";}
            data.selectedDesign=Mathf.Clamp(data.selectedDesign,0,1);
            data.nozzleMode=Mathf.Clamp(data.nozzleMode,0,2);
            data.padLevel=Mathf.Clamp(data.padLevel,1,4);
            if(HeightEconomy){HeightPartCatalog.Migrate(data);InitializeHeightCareer();}
            data.preparedPressure=float.IsFinite(data.preparedPressure)?Mathf.Clamp(data.preparedPressure,0,HeightCareerRules.Active.maximumPressure):0;
            data.water=Mathf.Clamp(data.water,0,.85f);data.seatLift=Mathf.Clamp(data.seatLift,0,.5f);
        }
        static ClubSave Read(string file)
        {
            try{if(!File.Exists(file))return null;var value=JsonUtility.FromJson<ClubSave>(File.ReadAllText(file));return value!=null&&value.version==1?value:null;}
            catch(Exception e) when(e is IOException||e is ArgumentException){return null;}
        }
        public int NextMissionIndex
        {get{for(int i=0;i<WorkshopMission.All.Length;i++)if(!data.completedMissions.Contains(WorkshopMission.All[i].id))return i;return WorkshopMission.All.Length-1;}}
        public bool CampaignCompleted=>Array.TrueForAll(WorkshopMission.All,m=>data.completedMissions.Contains(m.id));
        public void AdvanceCampaign(){data.activeMission=NextMissionIndex;Save();}
        public bool Owns(RocketPartDefinition part)=>part.starter||data.owned.Contains(part.id);
        public int UnlockPrice(RocketPartDefinition part)=>Mathf.Max(HeightEconomy?1:20,part.price);
        public bool Buy(RocketPartDefinition part)
        {
            if(HeightEconomy)return BuyMaterial(part.id,1);
            if(Owns(part))return true;
            if(HeightEconomy&&TemporaryEconomy)return false;
            int price=HeightEconomy?UnlockPrice(part):part.price;
            if((HeightEconomy?!HasPartAccess(part):data.goals<part.unlockGoal)||data.coins<price)return false;
            data.coins-=price;data.owned.Add(part.id);
            if(HeightEconomy)data.purchases.Add(new ClubPurchase{id="material:"+part.id,paid=price});
            Save();return true;
        }
        public int Settle(string flightId,float height,bool burst)
        {
            if(string.IsNullOrEmpty(flightId)||data.settled.Contains(flightId))return 0;
            data.settled.Add(flightId);if(data.settled.Count>64)data.settled.RemoveAt(0);
            int earned=!burst&&height>.5f?3:0;
            data.best=Mathf.Max(data.best,height);
            int band=Mathf.Clamp(Mathf.FloorToInt(data.best/5),0,200);
            earned+=Mathf.Max(0,band-data.recordBands)*4;data.recordBands=Mathf.Max(data.recordBands,band);
            while(data.goals<Targets.Length&&data.best>=Targets[data.goals]){earned+=70+data.goals*15;data.goals++;}
            data.coins+=earned;Save();return earned;
        }
        public int RewardMission(string flightId, string missionId, bool succeeded)
        {
            if(!succeeded||!data.settled.Contains(flightId)||data.completedMissions.Contains(missionId)||
                !Array.Exists(WorkshopMission.All,m=>m.id==missionId))return 0;
            data.completedMissions.Add(missionId);data.coins+=45;Save();return 45;
        }
        // Unity's inline JSON serialization recreates null records as empty
        // objects. Restore semantic absence before using transaction/job state.
        public void RestoreSnapshot(string json)
        {data=JsonUtility.FromJson<ClubSave>(json);NormalizeOptionalRecords();}
        void NormalizeOptionalRecords()
        {
            var pending=data.pendingMaterials;
            if(pending!=null&&string.IsNullOrEmpty(pending.flightId)&&(pending.items==null||pending.items.Count==0)&&pending.operating==0&&pending.purchasedCost==0&&pending.propellant==0&&!pending.support)data.pendingMaterials=null;
            if(data.contracts!=null)foreach(var contract in data.contracts)
                if(contract!=null&&contract.baseline!=null&&!contract.baseline.saved)
                {
                    contract.baseline=null;
                    if(contract.kind=="repeat"||contract.kind=="water"){contract.progress=0;contract.physicsVersion=0;}
                }
        }
        public bool Save()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));File.WriteAllText(path+".tmp",JsonUtility.ToJson(data,true));
                if(File.Exists(path))File.Replace(path+".tmp",path,path+".bak");else File.Move(path+".tmp",path);return true;
            }
            catch(Exception e) when(e is IOException||e is UnauthorizedAccessException){Debug.LogWarning("Club save could not be written: "+e.Message);return false;}
        }
    }
}
