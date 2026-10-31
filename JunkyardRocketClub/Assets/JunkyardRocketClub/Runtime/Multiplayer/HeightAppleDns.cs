#if UNITY_EDITOR_OSX || UNITY_STANDALONE_OSX || (UNITY_IOS && !UNITY_EDITOR)
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
namespace JunkyardRocketClub.Multiplayer
{
    // System Bonjour owns mDNS packets and platform permissions. Nonblocking polling only
    // processes daemon IPC that's already readable; callbacks always run on the Unity thread.
    internal sealed class HeightAppleDns:IHeightDnsBackend
    {
#if UNITY_IOS && !UNITY_EDITOR
        const string Lib="__Internal";
#else
        const string Lib="/usr/lib/libSystem.B.dylib";
#endif
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]delegate void BrowseReply(IntPtr sd,uint flags,uint nic,int error,string name,string type,string domain,IntPtr context);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]delegate void ResolveReply(IntPtr sd,uint flags,uint nic,int error,string full,string host,ushort port,ushort length,IntPtr txt,IntPtr context);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]delegate void AddressReply(IntPtr sd,uint flags,uint nic,int error,string host,IntPtr address,uint ttl,IntPtr context);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]delegate void RegisterReply(IntPtr sd,uint flags,int error,string name,string type,string domain,IntPtr context);
        [StructLayout(LayoutKind.Sequential)]struct PollFd{public int fd;public short events,revents;}
        [DllImport(Lib)]static extern int poll([In,Out]PollFd[] fds,uint count,int timeout);
        [DllImport(Lib)]static extern int DNSServiceBrowse(out IntPtr sd,uint flags,uint nic,string type,string domain,BrowseReply callback,IntPtr context);
        [DllImport(Lib)]static extern int DNSServiceResolve(out IntPtr sd,uint flags,uint nic,string name,string type,string domain,ResolveReply callback,IntPtr context);
        [DllImport(Lib)]static extern int DNSServiceGetAddrInfo(out IntPtr sd,uint flags,uint nic,uint protocol,string host,AddressReply callback,IntPtr context);
        [DllImport(Lib)]static extern int DNSServiceRegister(out IntPtr sd,uint flags,uint nic,string name,string type,string domain,string host,ushort port,ushort length,byte[] txt,RegisterReply callback,IntPtr context);
        [DllImport(Lib)]static extern int DNSServiceRefSockFD(IntPtr sd);
        [DllImport(Lib)]static extern int DNSServiceProcessResult(IntPtr sd);
        [DllImport(Lib)]static extern void DNSServiceRefDeallocate(IntPtr sd);
        sealed class Job{public HeightAppleDns owner;public IntPtr sd;public string key;public int port;public Dictionary<string,string> values;public bool done;}
        static int next;static readonly Dictionary<IntPtr,Job> jobs=new Dictionary<IntPtr,Job>();
        static readonly BrowseReply browse=OnBrowse;static readonly ResolveReply resolve=OnResolve;static readonly AddressReply address=OnAddress;static readonly RegisterReply register=OnRegister;
        readonly HeightLanDiscovery sink;readonly HashSet<IntPtr> owned=new HashSet<IntPtr>();IntPtr publisher,browser;bool disposed;
        public HeightAppleDns(HeightLanDiscovery owner){sink=owner;}
        IntPtr Add(Job job){var id=new IntPtr(++next);job.owner=this;jobs.Add(id,job);owned.Add(id);return id;}
        static bool Get(IntPtr context,out Job job)=>jobs.TryGetValue(context,out job)&&!job.owner.disposed;
        void Check(int error){if(error!=0)sink.Fail(error==-65570?"局域网权限未开启，请在系统设置中允许访问本地网络":"自动发现不可用（Bonjour "+error+"），可使用邀请地址");}
        void Free(IntPtr key){if(!jobs.TryGetValue(key,out var job))return;if(job.sd!=IntPtr.Zero)DNSServiceRefDeallocate(job.sd);jobs.Remove(key);owned.Remove(key);}
        public void Browse(){if(browser!=IntPtr.Zero)return;browser=Add(new Job{key="browse"});int error=DNSServiceBrowse(out jobs[browser].sd,0,0,HeightLanDiscovery.ServiceType,"local.",browse,browser);if(error!=0){Check(error);Free(browser);browser=IntPtr.Zero;}}
        public void Publish(string name,int port,Dictionary<string,string> values)
        {StopPublish();publisher=Add(new Job{key="publish"});byte[] txt=HeightLanDiscovery.Txt(values);int error=DNSServiceRegister(out jobs[publisher].sd,0,0,name,HeightLanDiscovery.ServiceType,"local.",null,unchecked((ushort)System.Net.IPAddress.HostToNetworkOrder((short)port)),(ushort)txt.Length,txt,register,publisher);if(error!=0){Check(error);Free(publisher);publisher=IntPtr.Zero;}}
        public void StopPublish(){if(publisher!=IntPtr.Zero){Free(publisher);publisher=IntPtr.Zero;}}
        [AOT.MonoPInvokeCallback(typeof(RegisterReply))]static void OnRegister(IntPtr sd,uint flags,int error,string name,string type,string domain,IntPtr context){if(Get(context,out var job)){if(error==0)job.owner.sink.Ready();else job.owner.Check(error);}}
        [AOT.MonoPInvokeCallback(typeof(BrowseReply))]static void OnBrowse(IntPtr sd,uint flags,uint nic,int error,string name,string type,string domain,IntPtr context)
        {
            if(!Get(context,out var job))return;var owner=job.owner;if(error!=0){owner.Check(error);return;}string key=nic+"/"+name;
            if((flags&2)==0){owner.sink.Remove(key);foreach(var id in owner.owned.ToArray())if(jobs[id].key==key)jobs[id].done=true;return;}
            if(owner.owned.Count>=50||owner.owned.Any(id=>jobs[id].key==key))return;
            var id2=owner.Add(new Job{key=key});int e=DNSServiceResolve(out jobs[id2].sd,0,nic,name,type,domain,resolve,id2);if(e!=0){owner.Check(e);jobs[id2].done=true;}
        }
        [AOT.MonoPInvokeCallback(typeof(ResolveReply))]static void OnResolve(IntPtr sd,uint flags,uint nic,int error,string full,string host,ushort port,ushort length,IntPtr txt,IntPtr context)
        {
            if(!Get(context,out var job))return;job.done=true;var owner=job.owner;if(error!=0){owner.Check(error);return;}if(length>1300||host==null||!host.EndsWith(".local.",StringComparison.OrdinalIgnoreCase))return;
            var bytes=new byte[length];if(length>0)Marshal.Copy(txt,bytes,0,length);var id=owner.Add(new Job{key=job.key,values=HeightLanDiscovery.ReadTxt(bytes),port=unchecked((ushort)System.Net.IPAddress.NetworkToHostOrder((short)port))});
            int e=DNSServiceGetAddrInfo(out jobs[id].sd,0,nic,1,host,address,id);if(e!=0){owner.Check(e);jobs[id].done=true;}
        }
        [AOT.MonoPInvokeCallback(typeof(AddressReply))]static void OnAddress(IntPtr sd,uint flags,uint nic,int error,string host,IntPtr address,uint ttl,IntPtr context)
        {
            if(!Get(context,out var job))return;if(error!=0){job.owner.Check(error);return;}if((flags&2)==0||ttl==0){job.owner.sink.Remove(job.key);return;}
            // Darwin sockaddr_in: byte length, byte family, two-byte port, four-byte IPv4.
            if(address==IntPtr.Zero||Marshal.ReadByte(address,1)!=2)return;var bytes=new byte[4];Marshal.Copy(IntPtr.Add(address,4),bytes,0,4);job.owner.sink.Found(job.key,new System.Net.IPAddress(bytes).ToString(),job.port,job.values);
        }
        public void Tick()
        {
            foreach(var id in owned.ToArray())
            {
                if(!jobs.TryGetValue(id,out var job))continue;if(job.done){Free(id);continue;}if(job.sd==IntPtr.Zero)continue;
                var fds=new[]{new PollFd{fd=DNSServiceRefSockFD(job.sd),events=1}};
                if(fds[0].fd>=0&&poll(fds,1,0)>0&&fds[0].revents!=0){int e=DNSServiceProcessResult(job.sd);if(e!=0){Check(e);job.done=true;}}
            }
        }
        public void Dispose(){if(disposed)return;disposed=true;foreach(var id in owned.ToArray())Free(id);publisher=browser=IntPtr.Zero;}
    }
}
#endif
