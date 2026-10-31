using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace JunkyardRocketClub.Multiplayer
{
    // Versioned friend-match rules. Never spends ClubProgress.Coins or writes ranked scores.
    public static class HeightMatchRules
    {
        public const string Version="friends-room-v6";
        public const int Gold=100,MaxBodies=3,MaxInstances=24,MaxDepth=6,Rounds=3;
        public static readonly string[] Pool={"B01","B02","B03","B07","N01","N02","F01","F02","F03","F05","P01","P02","P03","R01","R02","J01","J02","J03","U03","U04"};
        public static double BuildSeconds(int round)=>round==1?180:120;
        public static int Quantize(float height)
        {if(!float.IsFinite(height)||height<0||height>100000)throw new ArgumentOutOfRangeException(nameof(height));return (int)Math.Round(height*10,MidpointRounding.AwayFromZero);}
        public static int Points(int players,int place)
        {var table=players==2?new[]{3,1}:players==3?new[]{5,3,1}:players==4?new[]{5,3,2,1}:throw new ArgumentOutOfRangeException(nameof(players));return place>=1&&place<=table.Length?table[place-1]:0;}
        public static string Hash(string text)
        {using(var h=System.Security.Cryptography.SHA256.Create())return BitConverter.ToString(h.ComputeHash(System.Text.Encoding.UTF8.GetBytes(text))).Replace("-","").ToLowerInvariant();}
        public static bool Allows(RocketPartDefinition part)=>part&&Pool.Contains(part.id);
        static bool Finite(Quaternion q)=>float.IsFinite(q.x)&&float.IsFinite(q.y)&&float.IsFinite(q.z)&&float.IsFinite(q.w);
        public static bool Validate(SavedDesign d,RocketPartDefinition[] catalog,out string error,out int cost,int budget=Gold)
        {
            error="";cost=0;
            if(d==null||!d.saved||d.version!=1||d.pieces==null||d.nodes==null||d.pieces.Count<2||d.name==null||d.name.Length>48)return Reject(out error,"蓝图缺失或版本不兼容");
            if(d.pieces.Count+d.nodes.Count+(string.IsNullOrEmpty(d.tape)?0:1)>MaxInstances)return Reject(out error,"最多安装 24 件部件，包含主瓶和每片尾翼");
            if(d.liquid!="water"||d.gasId!="air"||!float.IsFinite(d.fill)||d.fill<.1f||d.fill>.7f||!float.IsFinite(d.preparedPressure)||Mathf.Abs(d.preparedPressure-48)>.05f||!float.IsFinite(d.power)||Mathf.Abs(d.power-.65f)>.001f||d.nozzleMode!=1||!float.IsFinite(d.launchAngle)||d.launchAngle<0||d.launchAngle>15)return Reject(out error,"本场使用水和空气，10%–70% 液量及自动安全充气");
            if(catalog==null||Pool.Any(id=>!catalog.Any(p=>p&&p.id==id)))return Reject(out error,"本机材料版本不完整");
            var lookup=catalog.Where(p=>p).ToDictionary(p=>p.id);var core=new List<RocketPartDefinition>();
            foreach(var p in d.pieces)
            {
                if(p==null||!lookup.TryGetValue(p.id??"",out var def)||!Allows(def)||def.kind==PartKind.Tape||def.kind>=PartKind.Connector||!float.IsFinite(p.position.sqrMagnitude)||!Finite(p.rotation))return Reject(out error,"含有未开放或无效的主结构部件");
                cost+=def.buildCost;core.Add(def);
            }
            if(core.Count(p=>p.kind==PartKind.Bottle)!=1||core.Count(p=>p.kind==PartKind.Nose)>1||core.Count(p=>p.kind==PartKind.Nozzle)>1)return Reject(out error,"主结构必须只有一个主瓶、至多一个头锥和喷口");
            var root=core.First(p=>p.kind==PartKind.Bottle);
            var slots=new HashSet<int>();
            for(int i=0;i<d.pieces.Count;i++)if(core[i].kind==PartKind.Fin)
            {
                var p=d.pieces[i];float norm=p.rotation.x*p.rotation.x+p.rotation.y*p.rotation.y+p.rotation.z*p.rotation.z+p.rotation.w*p.rotation.w;float radius=new Vector2(p.position.x,p.position.z).magnitude;
                if(!p.freePose||p.slot<0||p.slot>99||!slots.Add(p.slot)||radius<.025f||radius>.16f||p.position.y< -root.height*.4f-.001f||p.position.y>root.height*.26f+.001f||norm<.99f||norm>1.01f)return Reject(out error,"尾翼位置、姿态或实例编号无效");
            }
            if(!string.IsNullOrEmpty(d.tape)){if(!lookup.TryGetValue(d.tape,out var tape)||!Allows(tape)||tape.kind!=PartKind.Tape)return Reject(out error,"胶带未开放");cost+=tape.buildCost;}
            if(!HeightBuildGraph.Validate(d.nodes,root,catalog,out var graphError))return Reject(out error,graphError);
            if(d.nodes.Any(n=>!lookup.ContainsKey(n.definitionId)||!Allows(lookup[n.definitionId])))return Reject(out error,"子结构含未开放部件");
            cost+=d.nodes.Sum(n=>lookup[n.definitionId].buildCost);
            if(cost<=0||cost>budget)return Reject(out error,"超过本轮 "+budget+" 金币预算");
            if(1+d.nodes.Count(n=>lookup[n.definitionId].kind==PartKind.Bottle)>MaxBodies)return Reject(out error,"本场最多三个瓶体");
            var map=d.nodes.ToDictionary(n=>n.instanceId);
            foreach(var n in d.nodes)
            {int depth=1;var parent=n.parentId;while(parent!="root"){depth++;parent=map[parent].parentId;}if(depth>MaxDepth)return Reject(out error,"结构超过六层");}
            if(core.Any(p=>p.kind==PartKind.Nose)&&d.nodes.Any(n=>n.parentId=="root"&&n.socket=="top"))return Reject(out error,"主瓶顶部接口已被占用");
            if(core.Any(p=>p.kind==PartKind.Nozzle)&&d.nodes.Any(n=>n.parentId=="root"&&n.socket=="bottom"))return Reject(out error,"主瓶喷口接口已被占用");
            if(!core.Any(p=>p.kind==PartKind.Nozzle)&&!d.nodes.Any(n=>n.parentId=="root"&&lookup[n.definitionId].kind==PartKind.Nozzle))return Reject(out error,"缺少主喷口");
            if(!string.IsNullOrEmpty(d.tape)&&d.nodes.Any(n=>n.parentId=="root"&&n.definitionId==d.tape))return Reject(out error,"主瓶胶带重复计入");
            if(core.Count(p=>p.kind==PartKind.Fin)+d.nodes.Count(n=>n.parentId=="root"&&lookup[n.definitionId].kind==PartKind.Fin)>4)return Reject(out error,"每个瓶体最多四片尾翼");
            foreach(var b in d.nodes.Where(n=>lookup[n.definitionId].kind==PartKind.Bottle))
            {
                bool reservoir=true;string parent=b.parentId;
                while(parent!="root"){var a=map[parent];if(lookup[a.definitionId].ability==ModuleAbility.Parallel)reservoir=false;parent=a.parentId;}
                int nozzles=d.nodes.Count(n=>n.parentId==b.instanceId&&lookup[n.definitionId].kind==PartKind.Nozzle);
                if(reservoir?nozzles!=0:nozzles!=1)return Reject(out error,reservoir?"串联储压瓶共用主喷口":"并联瓶必须安装一个喷口");
            }
            return true;
        }
        static bool Reject(out string error,string message){error=message;return false;}
        public static SavedDesign Starter(RocketPartDefinition[] catalog)
        {
            var d=new SavedDesign{name="一起向上",saved=true,fill=.35f,preparedPressure=48,tape="R01",gasId="air",liquid="water",power=.65f,nozzleMode=1};
            d.pieces.Add(new BlueprintPart{id="B02",slot=-1});d.pieces.Add(new BlueprintPart{id="N01",slot=0});d.pieces.Add(new BlueprintPart{id="P02",slot=1});
            var bottle=catalog.First(p=>p.id=="B02");
            for(int i=0;i<3;i++){float a=i*120;d.pieces.Add(new BlueprintPart{id="F01",slot=10+i,freePose=true,position=Quaternion.Euler(0,a,0)*new Vector3(.067f,-bottle.height*.25f,0),rotation=Quaternion.Euler(0,a,0)});}
            return d;
        }
    }
}
