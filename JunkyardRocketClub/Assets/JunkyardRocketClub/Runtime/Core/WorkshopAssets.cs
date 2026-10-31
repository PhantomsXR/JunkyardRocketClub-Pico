using System;
using UnityEngine;
namespace JunkyardRocketClub
{
    [CreateAssetMenu(menuName="Junkyard Rocket Club/Workshop assets")]
    public sealed class WorkshopAssets:ScriptableObject
    {
        [Serializable] public struct Entry {public string key;public UnityEngine.Object asset;}
        public Entry[] references;
        public RocketPartDefinition[] parts;
        public RocketLiquidDefinition[] liquids;
        public GameObject shopCardPrefab,partInfoPrefab,shelfPrefab;
        public GameObject assemblyInspectorPrefab;
        public Material assemblyOutlineMaterial;
        public GameObject environmentPrefab,benchPrefab,glovePrefab,partPrefab,buttonPrefab,launchButtonPrefab,dashboardPrefab;
        public UnityEngine.TextCore.Text.FontAsset uiFont;
        public Material skyMaterial;
        public UnityEngine.UIElements.VisualTreeAsset mobileUI;
        public UnityEngine.UIElements.StyleSheet mobileStyles;
        public UnityEngine.UIElements.PanelSettings mobilePanel;
        public UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset phonePipeline;
        public JunkyardRocketClub.Verification.HeightVerificationWorld matchWorld;
        public static WorkshopAssets Active {get;set;}
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset(){Active=null;}
        public static T Get<T>(string key) where T:UnityEngine.Object
        {
            if(!Active)throw new InvalidOperationException("Assign WorkshopAssets to the scene bootstrap.");
            foreach(var item in Active.references)if(item.key==key&&item.asset is T value)return value;
            throw new InvalidOperationException("Missing authored asset reference: "+key+" ("+typeof(T).Name+")");
        }
        public static RocketPartDefinition[] Parts()=>Active.parts;
    }
}
