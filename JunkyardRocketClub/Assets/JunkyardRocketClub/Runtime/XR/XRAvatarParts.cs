using System;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

namespace JunkyardRocketClub
{
    [Serializable]public sealed class XRAvatarRecipe
    {
        public int version=1;
        public string head="h01",hair="hair01",beard="none",outfit="flight",gloves="flight",accessory="none",palette="original";
        public bool Valid()=>version==1&&new[]{head,hair,beard,outfit,gloves,accessory,palette}.All(XRAvatarCatalog.ValidId);
        public XRAvatarRecipe Copy()=>new(){version=version,head=head,hair=hair,beard=beard,outfit=outfit,gloves=gloves,accessory=accessory,palette=palette};
        public string Key=>string.Join("/",head,hair,beard,outfit,gloves,accessory,palette);
    }
    [CreateAssetMenu(menuName="Junkyard Rocket Club/XR Avatar Parts")]
    public sealed class XRAvatarParts:ScriptableObject
    {
        public enum Kind{Head,Hair,Beard,Outfit,Gloves,Accessory,Palette}
        [Serializable]public sealed class Bone
        {public string name,parent;public Vector3 position,scale=Vector3.one;public Quaternion rotation=Quaternion.identity;}
        [Serializable]public sealed class Skin
        {public Mesh mesh;public Material material;public Bone[] bones,hierarchy;}
        [Serializable]public sealed class Variant
        {public string head;public Skin[] skins;}
        [Serializable]public sealed class Part
        {public string id,title;public Kind kind;public Variant[] variants=Array.Empty<Variant>();public Color colour=Color.white;public float tint;public bool hidesHair;}
        public Part[] parts=Array.Empty<Part>();
        static XRAvatarParts cached;
        static Task preparing;
        public static Task PrepareAsync()=>cached?Task.CompletedTask:preparing==null||preparing.IsCompleted?preparing=LoadAsync():preparing;
        static async Task LoadAsync()
        {
            if(cached)return;var request=Resources.LoadAsync<XRAvatarParts>("XRAvatars/Parts");
            while(!request.isDone)await Task.Yield();if(!cached&&request.asset is XRAvatarParts source)Initialize(source);
        }
        static XRAvatarParts Initialize(XRAvatarParts source)
        {
            cached=Instantiate(source);cached.hideFlags=HideFlags.DontSave;
            var additions=ClubEconomyRules.Active.shop.Where(i=>i.kind=="avatar"&&i.avatarKind==(int)Kind.Palette&&!cached.parts.Any(p=>p.kind==Kind.Palette&&p.id==i.target))
                .Select(i=>new Part{id=i.target,title=i.title,kind=Kind.Palette,colour=new Color(i.r,i.g,i.b),tint=.7f});
            cached.parts=cached.parts.Concat(additions).ToArray();return cached;
        }
        public static XRAvatarParts Active
        {
            get
            {
                if(cached)return cached;
                var source=Resources.Load<XRAvatarParts>("XRAvatars/Parts");if(!source)return null;
                return Initialize(source);
            }
        }
        public Part Find(Kind kind,string id)=>parts.FirstOrDefault(p=>p.kind==kind&&p.id==id);
        public Part[] Choices(Kind kind)=>parts.Where(p=>p.kind==kind).ToArray();
        public XRAvatarRecipe Normalize(XRAvatarRecipe value)
        {
            var r=value?.Copy()??new XRAvatarRecipe();r.version=1;
            string Safe(Kind kind,string id)=>Find(kind,id)?.id??parts.First(p=>p.kind==kind).id;
            r.head=Safe(Kind.Head,r.head);r.hair=Safe(Kind.Hair,r.hair);r.beard=Safe(Kind.Beard,r.beard);r.outfit=Safe(Kind.Outfit,r.outfit);r.gloves=Safe(Kind.Gloves,r.gloves);r.accessory=Safe(Kind.Accessory,r.accessory);r.palette=Safe(Kind.Palette,r.palette);return r;
        }
    }
}
