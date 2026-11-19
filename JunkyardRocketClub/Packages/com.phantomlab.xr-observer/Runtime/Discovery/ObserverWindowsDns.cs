using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
using System.Threading;
namespace XRObserver.Discovery
{
    // Native Windows 10+ DNS-SD; no Bonjour installation or custom multicast protocol.
    // The OS invokes callbacks on worker threads. Only immutable DTOs enter Unity's thread.
    internal sealed class ObserverWindowsDns:IObserverDnsBackend
    {
        [StructLayout(LayoutKind.Sequential)]struct Cancel{public IntPtr reserved;}
        [StructLayout(LayoutKind.Sequential)]struct Query{public uint version,nic;public IntPtr name,callback,context;}
        [StructLayout(LayoutKind.Sequential)]struct Registration{public uint version,nic;public IntPtr instance,callback,context,credentials;public int unicast;}
        [StructLayout(LayoutKind.Sequential)]struct Instance{public IntPtr name,host,ipv4,ipv6;public ushort port,priority,weight;public uint count;public IntPtr keys,values;public uint nic;}
        [UnmanagedFunctionPointer(CallingConvention.Winapi)]delegate void BrowseCallback(uint status,IntPtr context,IntPtr records);
        [UnmanagedFunctionPointer(CallingConvention.Winapi)]delegate void CompleteCallback(uint status,IntPtr context,IntPtr instance);
        [DllImport("dnsapi.dll")]static extern uint DnsServiceBrowse(IntPtr request,ref Cancel cancel);
        [DllImport("dnsapi.dll")]static extern uint DnsServiceBrowseCancel(ref Cancel cancel);
        [DllImport("dnsapi.dll")]static extern uint DnsServiceResolve(IntPtr request,ref Cancel cancel);
        [DllImport("dnsapi.dll")]static extern uint DnsServiceResolveCancel(ref Cancel cancel);
        [DllImport("dnsapi.dll")]static extern uint DnsServiceRegister(IntPtr request,ref Cancel cancel);
        [DllImport("dnsapi.dll")]static extern uint DnsServiceRegisterCancel(ref Cancel cancel);
        [DllImport("dnsapi.dll")]static extern uint DnsServiceDeRegister(IntPtr request,IntPtr reserved);
        [DllImport("dnsapi.dll",CharSet=CharSet.Unicode)]static extern IntPtr DnsServiceConstructInstance(string name,string host,IntPtr ipv4,IntPtr ipv6,ushort port,ushort priority,ushort weight,uint count,[MarshalAs(UnmanagedType.LPArray,ArraySubType=UnmanagedType.LPWStr)]string[] keys,[MarshalAs(UnmanagedType.LPArray,ArraySubType=UnmanagedType.LPWStr)]string[] values);
        [DllImport("dnsapi.dll")]static extern void DnsServiceFreeInstance(IntPtr instance);
        [DllImport("dnsapi.dll")]static extern void DnsRecordListFree(IntPtr records,int type);
        enum Kind{Browse,Resolve,Register,Deregister}
        sealed class Op{public ObserverWindowsDns owner;public IntPtr id,query,instance,request;public string key;public Kind kind;public Cancel cancel;public volatile bool registered,stop;public int unregistering,freed;}
        sealed class Event{public string key,address;public int port;public Dictionary<string,string> values;public bool remove,ready;}
        static long counter;static readonly ConcurrentDictionary<IntPtr,Op> ops=new ConcurrentDictionary<IntPtr,Op>();
        static readonly BrowseCallback browseCallback=OnBrowse;static readonly CompleteCallback resolveCallback=OnResolve,registerCallback=OnRegister;
        readonly ConcurrentQueue<Event> events=new ConcurrentQueue<Event>();readonly ConcurrentQueue<string> errors=new ConcurrentQueue<string>();
        readonly ConcurrentDictionary<IntPtr,Op> own=new ConcurrentDictionary<IntPtr,Op>();readonly HashSet<string> services=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        readonly ObserverDiscovery sink;Op publisher;volatile bool disposed;bool browsing;
        string Suffix=>"."+sink.DnsType+".local";
        public ObserverWindowsDns(ObserverDiscovery target){sink=target;}
#if UNITY_EDITOR
        static ObserverWindowsDns(){UnityEditor.AssemblyReloadEvents.beforeAssemblyReload+=()=>{foreach(var owner in ops.Values.Select(o=>o.owner).Distinct().ToArray())owner.Dispose();var until=DateTime.UtcNow.AddSeconds(1);while(!ops.IsEmpty&&DateTime.UtcNow<until)Thread.Sleep(5);};}
#endif
        Op New(Kind kind,string key){var op=new Op{owner=this,kind=kind,key=key,id=new IntPtr(Interlocked.Increment(ref counter))};ops[op.id]=op;own[op.id]=op;return op;}
        static bool Pending(uint status)=>status==0||status==9506;
        static void Free(Op op){if(Interlocked.Exchange(ref op.freed,1)!=0)return;ops.TryRemove(op.id,out _);op.owner.own.TryRemove(op.id,out _);if(op.query!=IntPtr.Zero){Marshal.FreeHGlobal(op.query);op.query=IntPtr.Zero;}if(op.request!=IntPtr.Zero){Marshal.FreeHGlobal(op.request);op.request=IntPtr.Zero;}if(op.instance!=IntPtr.Zero){DnsServiceFreeInstance(op.instance);op.instance=IntPtr.Zero;}}
        static IntPtr RequestBuffer<T>(Op op,T request)where T:struct{if(op.request==IntPtr.Zero)op.request=Marshal.AllocHGlobal(Marshal.SizeOf<T>());Marshal.StructureToPtr(request,op.request,false);return op.request;}
        void Fail(uint status){if(errors.Count<8)errors.Enqueue("Windows 自动发现不可用（"+status+"），可使用邀请地址");}
        void Enqueue(Event e){if(!disposed&&events.Count<128)events.Enqueue(e);}
        public void Browse()
        {
            if(browsing)return;browsing=true;var op=New(Kind.Browse,"browse");op.query=Marshal.StringToHGlobalUni(sink.DnsType+".local");
            var q=new Query{version=1,name=op.query,callback=Marshal.GetFunctionPointerForDelegate(browseCallback),context=op.id};uint status=DnsServiceBrowse(RequestBuffer(op,q),ref op.cancel);if(!Pending(status)){Free(op);Fail(status);}
        }
        void Resolve(string name)
        {
            var op=New(Kind.Resolve,name);op.query=Marshal.StringToHGlobalUni(name);var q=new Query{version=1,name=op.query,callback=Marshal.GetFunctionPointerForDelegate(resolveCallback),context=op.id};uint status=DnsServiceResolve(RequestBuffer(op,q),ref op.cancel);if(!Pending(status)){Free(op);services.Remove(name);}
        }
        [AOT.MonoPInvokeCallback(typeof(BrowseCallback))]static void OnBrowse(uint status,IntPtr context,IntPtr records)
        {
            try
            {
                if(!ops.TryGetValue(context,out var op))return;if(status!=0){if(status!=995&&!op.owner.disposed)op.owner.Fail(status);Free(op);return;}if(op.owner.disposed)return;
                var at=records;int offset=IntPtr.Size*2+16;
                for(int i=0;i<64&&at!=IntPtr.Zero;i++)
                {
                    var next=Marshal.ReadIntPtr(at);ushort type=unchecked((ushort)Marshal.ReadInt16(at,IntPtr.Size*2));
                    if(type==12){string name=Marshal.PtrToStringUni(Marshal.ReadIntPtr(at,offset));if(name!=null&&name.Length<=240&&name.TrimEnd('.').EndsWith(op.owner.Suffix,StringComparison.OrdinalIgnoreCase))op.owner.Enqueue(new Event{key=name,remove=Marshal.ReadInt32(at,IntPtr.Size*2+8)==0});}
                    if(next==at)break;at=next;
                }
            }
            finally{if(records!=IntPtr.Zero)DnsRecordListFree(records,1);}
        }
        [AOT.MonoPInvokeCallback(typeof(CompleteCallback))]static void OnResolve(uint status,IntPtr context,IntPtr data)
        {
            try
            {
                if(!ops.TryGetValue(context,out var op))return;
                try
                {
                    if(status!=0||data==IntPtr.Zero||op.owner.disposed)return;var value=Marshal.PtrToStructure<Instance>(data);if(value.ipv4==IntPtr.Zero||value.count>12)return;
                    var bytes=new byte[4];Marshal.Copy(value.ipv4,bytes,0,4);var values=new Dictionary<string,string>();
                    for(int i=0;i<value.count;i++){string k=Marshal.PtrToStringUni(Marshal.ReadIntPtr(value.keys,i*IntPtr.Size)),v=Marshal.PtrToStringUni(Marshal.ReadIntPtr(value.values,i*IntPtr.Size));if(k!=null&&v!=null&&k.Length<32&&v.Length<=255&&!values.ContainsKey(k))values.Add(k,v);}
                    op.owner.Enqueue(new Event{key=op.key,address=new IPAddress(bytes).ToString(),port=value.port,values=values});
                }
                finally{Free(op);}
            }
            finally{if(data!=IntPtr.Zero)DnsServiceFreeInstance(data);}
        }
        public void Publish(string name,int port,Dictionary<string,string> values)
        {
            StopPublish();var op=New(Kind.Register,name);publisher=op;IntPtr ip=Marshal.AllocHGlobal(4);
            try{Marshal.Copy(IPAddress.Parse(XRObserver.Transport.ObserverInvite.LocalAddress()).GetAddressBytes(),0,ip,4);op.instance=DnsServiceConstructInstance(name+Suffix,Dns.GetHostName().Replace('.','-')+".local",ip,IntPtr.Zero,(ushort)port,0,0,(uint)values.Count,values.Keys.ToArray(),values.Values.ToArray());}finally{Marshal.FreeHGlobal(ip);}
            if(op.instance==IntPtr.Zero){Free(op);Fail(8);return;}var request=Request(op);uint status=DnsServiceRegister(RequestBuffer(op,request),ref op.cancel);if(!Pending(status)){Free(op);Fail(status);}
        }
        static Registration Request(Op op)=>new Registration{version=1,instance=op.instance,callback=Marshal.GetFunctionPointerForDelegate(registerCallback),context=op.id};
        static void Unregister(Op op)
        {if(Interlocked.Exchange(ref op.unregistering,1)!=0)return;op.kind=Kind.Deregister;var request=Request(op);uint status=DnsServiceDeRegister(RequestBuffer(op,request),IntPtr.Zero);if(!Pending(status))Free(op);}
        [AOT.MonoPInvokeCallback(typeof(CompleteCallback))]static void OnRegister(uint status,IntPtr context,IntPtr data)
        {
            IntPtr original=ops.TryGetValue(context,out var stored)?stored.instance:IntPtr.Zero;
            try
            {
                if(!ops.TryGetValue(context,out var op))return;
                if(op.kind==Kind.Deregister||status!=0){if(status!=0&&!op.stop&&!op.owner.disposed)op.owner.Fail(status);Free(op);return;}
                op.registered=true;op.owner.Enqueue(new Event{ready=true});if(op.stop||op.owner.disposed)Unregister(op);
            }
            finally{if(data!=IntPtr.Zero&&data!=original)DnsServiceFreeInstance(data);}
        }
        public void StopPublish(){var op=publisher;publisher=null;if(op==null||!ops.ContainsKey(op.id))return;op.stop=true;if(op.registered)Unregister(op);else DnsServiceRegisterCancel(ref op.cancel);}
        public void Tick()
        {
            for(int i=0;i<16&&events.TryDequeue(out var e);i++)
            {
                if(e.ready){sink.Ready();}
                else if(e.remove){services.Remove(e.key);sink.Remove(e.key);}
                else if(e.values!=null){if(services.Contains(e.key))sink.Found(e.key,e.address,e.port,e.values);}
                else if(services.Count<32&&services.Add(e.key))Resolve(e.key);
            }
            if(errors.TryDequeue(out var error))sink.Fail(error);
        }
        public void Dispose()
        {
            if(disposed)return;disposed=true;StopPublish();
            foreach(var op in own.Values.ToArray()){if(op.kind==Kind.Browse)DnsServiceBrowseCancel(ref op.cancel);else if(op.kind==Kind.Resolve)DnsServiceResolveCancel(ref op.cancel);}
            // Native async cancellation owns the final callback and releases its request buffers.
            while(events.TryDequeue(out _)){}services.Clear();
        }
    }
}
