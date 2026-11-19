#if UNITY_ANDROID && !UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;
namespace JunkyardRocketClub.Multiplayer
{
    internal sealed class HeightAndroidDns:IHeightDnsBackend
    {
        [Serializable]sealed class Event{public string kind,key,address,error,v,room,name,pin,sig;public int port;}
        readonly HeightLanDiscovery sink;AndroidJavaObject native;
        public HeightAndroidDns(HeightLanDiscovery target)
        {sink=target;using(var player=new AndroidJavaClass("com.unity3d.player.UnityPlayer"))using(var activity=player.GetStatic<AndroidJavaObject>("currentActivity"))native=new AndroidJavaObject("com.jrc.friends.LocalRooms",activity,target.DnsType+".");}
        public void Browse(){try{native.Call("browse");}catch(AndroidJavaException){sink.Fail("无法搜索局域网，请检查网络与本地网络权限");}}
        public void Publish(string name,int port,Dictionary<string,string> v){try{native.Call("publish",name,port,v["room"],v["name"],v["pin"],v["sig"]);}catch(AndroidJavaException){sink.Fail("房间自动发现发布失败，仍可使用邀请地址");}}
        public void StopPublish()=>native?.Call("stopPublish");
        public void Tick()
        {
            for(int i=0;i<12;i++)
            {string text=native?.Call<string>("poll");if(string.IsNullOrEmpty(text))break;var e=JsonUtility.FromJson<Event>(text);if(e.kind=="ready")sink.Ready();else if(e.kind=="remove")sink.Remove(e.key);else if(e.kind=="error")sink.Fail(e.error);else if(e.kind=="found")sink.Found(e.key,e.address,e.port,new Dictionary<string,string>{{"v",e.v??""},{"room",e.room??""},{"name",e.name??""},{"pin",e.pin??""},{"sig",e.sig??""}});}
        }
        public void Dispose(){if(native==null)return;native.Call("close");native.Dispose();native=null;}
    }
}
#endif
