using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace JunkyardRocketClub
{
    public sealed class HeightPartCatalog:MonoBehaviour
    {
        [Serializable] sealed class Catalog {public int version;public Entry[] parts;}
        [Serializable] sealed class Entry
        {
            public string id,title,source,description;public PartKind kind;public ModuleAbility ability;
            public float mass,capacity,drag,strength,finArea,nozzleArea,height,width=1,impulse,auxiliaryThrust,auxiliaryDuration,connectionLoad=10000;
            public int price,buildCost,unlockGoal;public bool starter;
        }
        readonly List<RocketPartDefinition> generated=new List<RocketPartDefinition>();
        static readonly string[] legacy={"B02","B04","N01","F01","F02","P01","P03","R01","B07","B05","B06","B08","N02","N03","N04","F03","F05","F06","F04","P02","P04","W01","W02","R02"};
        public static string MigrateId(string id)
        {if(!string.IsNullOrEmpty(id)&&id.Length>=2&&int.TryParse(id.Substring(0,2),out int n)&&n>0&&n<=legacy.Length)return legacy[n-1];return id;}
        public RocketPartDefinition[] Load(RocketPartDefinition[] source)
        {
            var json=JsonUtility.FromJson<Catalog>(Resources.Load<TextAsset>("HeightParts").text);
            if(json.version!=1||json.parts.Length!=32||json.parts.Select(p=>p.id).Distinct().Count()!=32)throw new InvalidOperationException("Expected 32 distinct height parts");
            foreach(var e in json.parts)
            {
                var template=source.FirstOrDefault(p=>p.id.StartsWith(e.source));var d=template?Instantiate(template):ScriptableObject.CreateInstance<RocketPartDefinition>();
                d.name=d.id=e.id;d.title=e.title;d.kind=e.kind;d.ability=e.ability;d.description=e.description;d.mass=e.mass;d.capacity=e.capacity;d.drag=e.drag;d.strength=e.strength;d.finArea=e.finArea;d.nozzleArea=e.nozzleArea;d.height=e.height;
                d.impulse=e.impulse;d.auxiliaryThrust=e.auxiliaryThrust;d.auxiliaryDuration=e.auxiliaryDuration;d.connectionLoad=e.connectionLoad;
                d.price=e.price;d.buildCost=e.buildCost;d.unlockGoal=e.unlockGoal;d.starter=e.starter;
                d.visualScale=new Vector3(e.width,template&&e.kind==PartKind.Bottle&&e.height>0?e.height/Mathf.Max(.01f,template.height):1,e.width);
                if(d.kind==PartKind.Connector||d.kind==PartKind.Utility){d.visualPrefab=null;d.previewImage=Icon(d);}
                generated.Add(d);
            }
            return generated.ToArray();
        }
        static Texture2D Icon(RocketPartDefinition d)
        {
            var t=new Texture2D(96,96);var pixels=new Color[96*96];
            for(int y=0;y<96;y++)for(int x=0;x<96;x++)
            {
                bool ink=d.ability==ModuleAbility.Balloon?Mathf.Pow((x-48)/26f,2)+Mathf.Pow((y-57)/30f,2)<1||(Mathf.Abs(x-48)<2&&y<30):
                    d.ability==ModuleAbility.Spring?y>14&&y<82&&Mathf.Abs(x-(48+Mathf.Sin(y*.45f)*25))<4:
                    d.ability==ModuleAbility.Parallel?Mathf.Abs(y-48)<6&&x>12&&x<84||Mathf.Abs(x-20)<6&&y>25&&y<72||Mathf.Abs(x-76)<6&&y>25&&y<72:
                    Mathf.Abs(x-48)<25&&Mathf.Abs(y-48)<12;
                pixels[y*96+x]=ink?(d.ability==ModuleAbility.Separation?WorkshopArt.Orange:WorkshopArt.Teal):new Color(.9f,.9f,.82f);
            }
            t.SetPixels(pixels);t.Apply();return t;
        }
        public static void Migrate(ClubSave save)
        {
            save.buildNodes??=new List<BuildNode>();save.library??=new List<SavedDesign>();
            if(save.heightCatalogMigrated)return;
            foreach(var p in save.blueprint)p.id=MigrateId(p.id);save.tape=MigrateId(save.tape);
            save.owned=save.owned.Select(MigrateId).Distinct().ToList();
            foreach(var design in save.designs.Concat(save.library))if(design!=null)
            {foreach(var p in design.pieces)p.id=MigrateId(p.id);design.tape=MigrateId(design.tape);}
            if(save.settled.Count>0)save.tutorialStep=6;
            save.heightCatalogMigrated=true;
        }
        void OnDestroy(){foreach(var d in generated){if(d.kind==PartKind.Connector||d.kind==PartKind.Utility)Destroy(d.previewImage);Destroy(d);}}
    }
}
