using System;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

namespace JunkyardRocketClub
{
    [CreateAssetMenu(menuName="Junkyard Rocket Club/XR Avatar Catalog")]
    public sealed class XRAvatarCatalog:ScriptableObject
    {
        [Serializable]public sealed class Entry
        {
            [Tooltip("Stable lowercase ID: a-z, 0-9, hyphen or underscore; maximum 32 characters.")]
            public string id;
            public string title,description;
            public GameObject prefab;
            public Texture2D portrait;
            public Texture2D thumbnail;
        }
        public Entry[] entries=Array.Empty<Entry>();
        static XRAvatarCatalog cached;
        static Task preparing;
        public static Task PrepareAsync()=>cached?Task.CompletedTask:preparing==null||preparing.IsCompleted?preparing=LoadAsync():preparing;
        static async Task LoadAsync()
        {
            if(cached)return;var request=Resources.LoadAsync<XRAvatarCatalog>("XRAvatars/Catalog");
            while(!request.isDone)await Task.Yield();if(!cached)cached=request.asset as XRAvatarCatalog;
        }
        public static XRAvatarCatalog Active=>cached?cached:cached=Resources.Load<XRAvatarCatalog>("XRAvatars/Catalog");
        public Entry Resolve(string id)=>entries.FirstOrDefault(e=>e!=null&&e.id==id&&e.prefab)??entries.FirstOrDefault(e=>e!=null&&e.prefab);
        // Cosmetic IDs are bounded data, never asset paths or URLs supplied by a peer.
        public static bool ValidId(string id)=>string.IsNullOrEmpty(id)||id.Length<=32&&id.All(c=>c>='a'&&c<='z'||c>='0'&&c<='9'||c=='-'||c=='_');
    }
    public static class XRAvatarSelection
    {
        public static Func<ClubProgress> Wallet;
        public const string PreferenceKey="JRC.XR.Avatar";
        public const string RecipeKey="JRC.XR.AvatarRecipe";
        public static XRAvatarRecipe Recipe
        {
            get{if(!XRAvatarParts.Active||!PlayerPrefs.HasKey(RecipeKey))return null;try{var value=JsonUtility.FromJson<XRAvatarRecipe>(PlayerPrefs.GetString(RecipeKey));return value!=null&&value.Valid()?XRAvatarParts.Active.Normalize(value):null;}catch(ArgumentException){return null;}}
        }
        public static bool Save(XRAvatarRecipe value)
        {
            if(value==null||!value.Valid()||!XRAvatarParts.Active)return false;var normalized=XRAvatarParts.Active.Normalize(value);
            var wallet=Wallet?.Invoke();if(wallet!=null&&!wallet.CanEquipAvatar(normalized))return false;
            PlayerPrefs.SetString(RecipeKey,JsonUtility.ToJson(normalized));PlayerPrefs.SetString(PreferenceKey,"crew");PlayerPrefs.Save();return true;
        }
        public static string Id=>XRAvatarCatalog.Active?.Resolve(PlayerPrefs.GetString(PreferenceKey,""))?.id??"";
        public static bool Select(string id)
        {
            var catalog=XRAvatarCatalog.Active;var entry=catalog?catalog.entries.FirstOrDefault(e=>e!=null&&e.id==id&&e.prefab):null;
            if(entry==null||Wallet?.Invoke() is ClubProgress wallet&&!wallet.OwnsPreset(id))return false;PlayerPrefs.DeleteKey(RecipeKey);PlayerPrefs.SetString(PreferenceKey,entry.id);PlayerPrefs.Save();return true;
        }
    }
}
