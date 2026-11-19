using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using UnityEngine;

namespace PhantomLab.Remote
{
    [Serializable]
    public sealed class RemoteOffer
    {
        public int version=RemoteWire.Version,port;
        public string name,fingerprint;
        [NonSerialized] public string address;
        [NonSerialized] public double seen;
        public string Invite=>new RemoteInvite(address,port,fingerprint).ToString();
    }
    // Stateless UDP discovery only. A discovered fingerprint needs first-use
    // user verification or an already trusted invite before pairing.
    public sealed class RemoteDiscovery : IDisposable
    {
        const int DiscoveryPort=47772;
        static readonly byte[] Query=Encoding.ASCII.GetBytes("PHANTOMLAB-XR-REMOTE/1?");
        readonly UdpClient udp;
        readonly Dictionary<string,RemoteOffer> offers=new Dictionary<string,RemoteOffer>();
        readonly RemoteOffer published;
        public IEnumerable<RemoteOffer> Offers=>offers.Values;
        double nextQuery,replyWindow;int replies;
        public string Error {get;private set;}
#if UNITY_ANDROID && !UNITY_EDITOR
        AndroidJavaObject multicast;
#endif
        public RemoteDiscovery(RemoteOffer published=null)
        {
            this.published=published;
            udp=new UdpClient(AddressFamily.InterNetwork);udp.EnableBroadcast=true;
            try{udp.Client.Bind(new IPEndPoint(IPAddress.Any,published==null?0:DiscoveryPort));udp.Client.Blocking=false;}
            catch{udp.Dispose();throw;}
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using var player=new AndroidJavaClass("com.unity3d.player.UnityPlayer");using var activity=player.GetStatic<AndroidJavaObject>("currentActivity");
                using var context=activity.Call<AndroidJavaObject>("getApplicationContext");using var wifi=context.Call<AndroidJavaObject>("getSystemService","wifi");
                multicast=wifi.Call<AndroidJavaObject>("createMulticastLock","PhantomLab.Remote.Discovery");multicast.Call("setReferenceCounted",false);multicast.Call("acquire");
            }
            catch(Exception e){Error=e.Message;}
#endif
        }
        public void Tick(double now)
        {
            if(published==null&&now>=nextQuery)
            {
                nextQuery=now+1;
                try{udp.Send(Query,Query.Length,new IPEndPoint(IPAddress.Broadcast,DiscoveryPort));}
                catch(SocketException e){Error=e.Message;}
            }
            for(int i=0;i<24&&udp.Available>0;i++)
            {
                IPEndPoint sender=new IPEndPoint(IPAddress.Any,0);byte[] bytes;
                try{bytes=udp.Receive(ref sender);}catch(SocketException){break;}
                if(bytes.Length>768)continue;
                if(published!=null)
                {
                    if(bytes.Length!=Query.Length||Encoding.ASCII.GetString(bytes)!=Encoding.ASCII.GetString(Query))continue;
                    if(now-replyWindow>1){replyWindow=now;replies=0;}if(++replies>20)continue;
                    var reply=Encoding.UTF8.GetBytes(JsonUtility.ToJson(published));udp.Send(reply,reply.Length,sender);
                }
                else
                {
                    try
                    {
                        var offer=JsonUtility.FromJson<RemoteOffer>(Encoding.UTF8.GetString(bytes));
                        if(offer==null||offer.version!=RemoteWire.Version||string.IsNullOrWhiteSpace(offer.name)||offer.name.Length>64)continue;
                        offer.address=sender.Address.ToString();_=new RemoteInvite(offer.address,offer.port,offer.fingerprint);
                        if(offers.Count>=24&&!offers.ContainsKey(offer.fingerprint))continue;
                        offer.seen=now;offers[offer.fingerprint]=offer;
                    }
                    catch(Exception e)when(e is ArgumentException||e is FormatException){}
                }
            }
            var expired=new List<string>();foreach(var pair in offers)if(now-pair.Value.seen>4)expired.Add(pair.Key);foreach(var key in expired)offers.Remove(key);
        }
        public void Dispose()
        {
            udp.Dispose();offers.Clear();
#if UNITY_ANDROID && !UNITY_EDITOR
            if(multicast!=null){multicast.Call("release");multicast.Dispose();multicast=null;}
#endif
        }
    }
}
