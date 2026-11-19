using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using UnityEngine;
namespace JunkyardRocketClub.Multiplayer
{
    public sealed class HeightLanOffer
    {
        public string roomId,name,address,pin,version;public int port;public HeightMatchMode mode;public bool compatible,hasPassword;
        public string Invite=>HeightLanSession.MakeInvite(address,port,pin);
    }
    internal interface IHeightDnsBackend:IDisposable
    {void Browse();void Publish(string name,int port,Dictionary<string,string> values);void StopPublish();void Tick();}
    // Discovery is an untrusted address book. TLS still checks the advertised full pin;
    // the actual room handshake remains authoritative for version, capacity and phase.
    public sealed class HeightLanDiscovery:IDisposable
    {
        public const string ServiceType="_jrcparty._tcp";
        public string DnsType {get;}
        readonly Dictionary<string,HeightLanOffer> offers=new Dictionary<string,HeightLanOffer>();
        IHeightDnsBackend backend;bool disposed;public string Error {get;private set;}public int Rejected {get;private set;}
        public string Signature {get;}
        public IReadOnlyList<HeightLanOffer> Rooms=>offers.Values.GroupBy(o=>o.roomId).Select(g=>g.First()).OrderBy(o=>o.name,StringComparer.Ordinal).Take(24).ToArray();
        public event Action Changed;
        public HeightLanDiscovery(string signature)
        {
            Signature=signature;DnsType=ServiceType;
#if UNITY_EDITOR_OSX || UNITY_STANDALONE_OSX || (UNITY_IOS && !UNITY_EDITOR)
            backend=new HeightAppleDns(this);
#elif UNITY_ANDROID && !UNITY_EDITOR
            backend=new HeightAndroidDns(this);
#elif UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
            backend=new HeightWindowsDns(this);
#endif
        }
        public void Browse(){try{if(backend==null){Fail("此平台暂不支持自动发现，请粘贴邀请地址加入");return;}backend.Browse();}catch(Exception e) when(e is DllNotFoundException||e is EntryPointNotFoundException||e is InvalidOperationException){Fail(e.Message);}}
        public void Publish(string name,string roomId,int port,string pin,bool hasPassword=false,HeightMatchMode mode=HeightMatchMode.ClassicBudget)
        {
            var values=new Dictionary<string,string>{{"v","1"},{"room",roomId},{"name",name},{"pin",pin},{"sig",Signature}};
            values.Add("locked",hasPassword?"1":"0");values.Add("mode",((int)mode).ToString());
            try{backend?.Publish("JRC-"+roomId,port,values);}catch(Exception e) when(e is DllNotFoundException||e is EntryPointNotFoundException||e is InvalidOperationException){Fail(e.Message);}
        }
        public void StopPublish()=>backend?.StopPublish();
        public void Tick(){if(!disposed)backend?.Tick();}
        internal void Ready(){if(disposed)return;Error=null;Changed?.Invoke();}
        internal void Fail(string reason){if(disposed)return;Error=reason;Changed?.Invoke();}
        internal void Remove(string key){if(!disposed&&offers.Remove(key))Changed?.Invoke();}
        internal void Found(string key,string address,int port,Dictionary<string,string> values)
        {
            if(disposed)return;
            if(!TryOffer(address,port,values,Signature,out var offer)){Rejected++;return;}
            if(offers.Count>=64&&!offers.ContainsKey(key))return;
            offers[key]=offer;Error=null;Changed?.Invoke();
        }
        public static bool TryOffer(string address,int port,Dictionary<string,string> values,string signature,out HeightLanOffer offer)
        {
            offer=null;if(values==null||values.Count>12||!values.TryGetValue("v",out var v)||v!="1"||port<1||port>65535||!IPAddress.TryParse(address,out var ip)||ip.AddressFamily!=AddressFamily.InterNetwork)return false;
            var b=ip.GetAddressBytes();if(!(b[0]==10||b[0]==192&&b[1]==168||b[0]==172&&b[1]>=16&&b[1]<=31||b[0]==169&&b[1]==254))return false;
            bool Hex(string key,int size)=>values.TryGetValue(key,out var s)&&s!=null&&s.Length==size&&s.All(c=>c>='0'&&c<='9'||c>='a'&&c<='f');
            if(!Hex("pin",64)||!Hex("sig",64)||!Hex("room",32)||!values.TryGetValue("name",out var name)||string.IsNullOrWhiteSpace(name)||name.Length>24||name.Any(char.IsControl))return false;
            if(values.TryGetValue("locked",out var locked)&&locked!="0"&&locked!="1")return false;
            var mode=HeightMatchMode.ClassicBudget;if(values.TryGetValue("mode",out var modeText)&&(!int.TryParse(modeText,out var modeInt)||!HeightMatchModes.Valid(mode=(HeightMatchMode)modeInt)))return false;
            offer=new HeightLanOffer{mode=mode,roomId=values["room"],name=name,address=address,port=port,pin=values["pin"],version=values["sig"],compatible=values["sig"]==signature,hasPassword=locked=="1"};return true;
        }
        internal static byte[] Txt(Dictionary<string,string> values)
        {var bytes=new List<byte>();foreach(var pair in values){var text=Encoding.UTF8.GetBytes(pair.Key+"="+pair.Value);if(text.Length>255)throw new InvalidOperationException("发现信息过长");bytes.Add((byte)text.Length);bytes.AddRange(text);}return bytes.ToArray();}
        internal static Dictionary<string,string> ReadTxt(byte[] bytes)
        {
            var values=new Dictionary<string,string>();if(bytes.Length>1300)return values;
            for(int at=0;at<bytes.Length;){int size=bytes[at++];if(size==0||at+size>bytes.Length)return new Dictionary<string,string>();var s=Encoding.UTF8.GetString(bytes,at,size);at+=size;int eq=s.IndexOf('=');if(eq<1||values.ContainsKey(s.Substring(0,eq))||values.Count>=12)return new Dictionary<string,string>();values.Add(s.Substring(0,eq),s.Substring(eq+1));}return values;
        }
        public void Dispose(){if(disposed)return;disposed=true;backend?.Dispose();backend=null;offers.Clear();Changed=null;}
    }
}
