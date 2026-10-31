using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
namespace JunkyardRocketClub
{
    // Presentation-only resources. Gameplay definitions and canonical blueprints stay untouched.
    public static class ClubLocale
    {
        public const string PreferenceKey="JRC.InterfaceLanguage";
        public static readonly string[] Codes={"zh-Hans","zh-Hant","en","ja","ko","fr","de","es","pt-BR","it","ru","id"};
        public static readonly string[] NativeNames={"简体中文","繁體中文","English","日本語","한국어","Français","Deutsch","Español","Português (Brasil)","Italiano","Русский","Bahasa Indonesia"};
        [Serializable] public sealed class Entry {public string key,source,value;}
        [Serializable] public sealed class Table {public string code;public Entry[] entries;}
        sealed class Node {public readonly Dictionary<char,Node> next=new Dictionary<char,Node>();public string value;}
        sealed class Template {public Regex match;public string value;public int count;}
        static string code;static Dictionary<string,string> values,keys;static Node trie;
        static List<Template> templates;static readonly Dictionary<string,string> cache=new Dictionary<string,string>();
        public static event Action Changed;
        public static string Code {get{Ensure();return code;}}
        public static string Preference=>PlayerPrefs.GetString(PreferenceKey,"system");
        public static bool IsCjk=>Code=="zh-Hans"||Code=="zh-Hant"||Code=="ja"||Code=="ko";
        public static CultureInfo Culture {get{try{return CultureInfo.GetCultureInfo(Code);}catch{return CultureInfo.InvariantCulture;}}}
        public static int Generation {get;private set;}
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset(){code=null;values=null;keys=null;trie=null;templates=null;cache.Clear();Changed=null;Generation=0;}
        public static string ResolveSystem(string language)
        {
            switch(language)
            {
                case "ChineseTraditional":return "zh-Hant";
                case "Chinese":case "ChineseSimplified":return "zh-Hans";
                case "Japanese":return "ja";case "Korean":return "ko";case "French":return "fr";case "German":return "de";
                case "Spanish":return "es";case "Portuguese":return "pt-BR";case "Italian":return "it";case "Russian":return "ru";case "Indonesian":return "id";
                default:return "en";
            }
        }
        static void Ensure(){if(code==null)Load(Preference=="system"?ResolveSystem(Application.systemLanguage.ToString()):Preference);}
        public static void Select(string choice,bool persist=true)
        {
            if(choice!="system"&&!Codes.Contains(choice))throw new ArgumentException("Unsupported interface locale");
            if(persist){PlayerPrefs.SetString(PreferenceKey,choice);PlayerPrefs.Save();}
            Load(choice=="system"?ResolveSystem(Application.systemLanguage.ToString()):choice);Generation++;Changed?.Invoke();
        }
        static void Load(string requested)
        {
            code=Codes.Contains(requested)?requested:"en";values=new Dictionary<string,string>();keys=new Dictionary<string,string>();trie=new Node();templates=new List<Template>();cache.Clear();
            var english=Resources.Load<TextAsset>("Localization/en");var chosen=Resources.Load<TextAsset>("Localization/"+code);
            void Read(TextAsset asset)
            {
                if(!asset)return;var table=JsonUtility.FromJson<Table>(asset.text);
                foreach(var e in table.entries){if(string.IsNullOrEmpty(e.value))continue;values[e.source]=e.value;keys[e.key]=e.value;}
            }
            Read(english);Read(chosen);Read(Resources.Load<TextAsset>("Localization/Extra/en"));Read(Resources.Load<TextAsset>("Localization/Extra/"+code));
            Read(Resources.Load<TextAsset>("Localization/Friends/en"));Read(Resources.Load<TextAsset>("Localization/Friends/"+code));
            Read(Resources.Load<TextAsset>("Localization/FriendsModes/en"));Read(Resources.Load<TextAsset>("Localization/FriendsModes/"+code));
            foreach(var item in values)
            {
                if(item.Key.Length==0)continue;
                var matches=Regex.Matches(item.Key,@"\{(\d+)\}");
                if(matches.Count>0)
                {
                    string pattern=Regex.Escape(item.Key);int count=0;
                    foreach(Match m in matches){int n=int.Parse(m.Groups[1].Value);count=Math.Max(count,n+1);pattern=pattern.Replace(Regex.Escape(m.Value),"(?<p"+n+">.+?)");}
                    templates.Add(new Template{match=new Regex("^"+pattern+"$",RegexOptions.CultureInvariant),value=item.Value,count=count});continue;
                }
                var node=trie;foreach(char c in item.Key){if(!node.next.TryGetValue(c,out var next)){next=new Node();node.next[c]=next;}node=next;}node.value=item.Value;
            }
        }
        // Protect authored player text through composed UI strings, without touching its save data.
        public static string Raw(string text)=>"\uE000"+Convert.ToBase64String(Encoding.UTF8.GetBytes(text??""))+"\uE001";
        public static string Get(string key,params object[] args)
        {Ensure();var text=keys.TryGetValue(key,out var value)?value:values.TryGetValue(key,out value)?value:key;return args.Length==0?text:string.Format(Culture,text,args);}
        public static string Translate(string source)
        {
            if(string.IsNullOrEmpty(source))return source??"";Ensure();
            if(source.IndexOf('\uE000')>=0)
            {
                var output=new StringBuilder();int start=0;
                while(start<source.Length)
                {
                    int open=source.IndexOf('\uE000',start);if(open<0){output.Append(Translate(source.Substring(start)));break;}
                    output.Append(Translate(source.Substring(start,open-start)));int close=source.IndexOf('\uE001',open+1);if(close<0){output.Append(source.Substring(open));break;}
                    output.Append(Encoding.UTF8.GetString(Convert.FromBase64String(source.Substring(open+1,close-open-1))));start=close+1;
                }
                return output.ToString();
            }
            if(code=="zh-Hans")return source;
            if(cache.TryGetValue(source,out var cached))return cached;
            string result;
            if(values.TryGetValue(source,out result))return Remember(source,result);
            foreach(var template in templates)
            {
                var match=template.match.Match(source);if(!match.Success)continue;
                var args=new object[template.count];for(int i=0;i<args.Length;i++)args[i]=match.Groups["p"+i].Value;
                try{return Remember(source,string.Format(Culture,template.value,args));}catch(FormatException){break;}
            }
            var builder=new StringBuilder();
            // Legacy display strings concatenate measured values. A longest-match adapter lets
            // them use the same stable catalog without rewriting physics / saved report data.
            for(int i=0;i<source.Length;)
            {
                if(source[i]=='<'){int end=source.IndexOf('>',i);if(end>=i){builder.Append(source,i,end-i+1);i=end+1;continue;}}
                var node=trie;string best=null;int endAt=i;
                for(int j=i;j<source.Length&&node.next.TryGetValue(source[j],out node);j++)if(node.value!=null){best=node.value;endAt=j+1;}
                if(best!=null){builder.Append(best);i=endAt;}else builder.Append(source[i++]);
            }
            result=builder.ToString();return Remember(source,result);
        }
        static string Remember(string source,string value){if(cache.Count>=4096)cache.Clear();cache[source]=value;return value;}
        public static int LoadedEntryCount {get{Ensure();return values.Count;}}
    }
}
