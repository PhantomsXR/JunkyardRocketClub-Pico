using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
namespace JunkyardRocketClub.Multiplayer
{
    // Serialized TLS writes drain off Unity's frame loop. Burst capture must retain
    // every 20 ms frame; only genuinely stale, unsent speech may be discarded.
    public sealed class HeightVoiceSendQueue:IDisposable
    {
        sealed class Packet
        {public string source,json;public readonly TaskCompletionSource<bool> done=new(TaskCreationOptions.RunContinuationsAsynchronously);}
        readonly object gate=new();readonly LinkedList<Packet> pending=new();readonly Func<string,Task> write;readonly Action sent;
        readonly int perSourceLimit;bool running,closed;int dropped;string failure;
        public HeightVoiceSendQueue(Func<string,Task> transport,Action onSent=null,int framesPerSource=8)
        {write=transport??throw new ArgumentNullException(nameof(transport));sent=onSent;perSourceLimit=Math.Max(1,framesPerSource);}
        public int Dropped=>Volatile.Read(ref dropped);public string Failure=>Volatile.Read(ref failure);
        public int Pending {get{lock(gate)return pending.Count;}}
        public Task Enqueue(string source,string json)
        {
            var packet=new Packet{source=source??"authority",json=json};
            lock(gate)
            {
                if(closed)return Task.CompletedTask;
                int count=0;LinkedListNode<Packet> oldest=null;
                for(var node=pending.First;node!=null;node=node.Next)if(node.Value.source==packet.source){count++;oldest??=node;}
                if(count>=perSourceLimit&&oldest!=null){pending.Remove(oldest);oldest.Value.done.TrySetResult(false);Interlocked.Increment(ref dropped);}
                if(pending.Count>=32){var stale=pending.First;pending.RemoveFirst();stale.Value.done.TrySetResult(false);Interlocked.Increment(ref dropped);}
                pending.AddLast(packet);if(!running){running=true;_ = Task.Run(Drain);}
            }
            return packet.done.Task;
        }
        async Task Drain()
        {
            while(true)
            {
                Packet packet;
                lock(gate){if(closed||pending.Count==0){running=false;return;}packet=pending.First.Value;pending.RemoveFirst();}
                try{await write(packet.json).ConfigureAwait(false);sent?.Invoke();packet.done.TrySetResult(true);}
                catch(Exception error) when(error is IOException||error is ObjectDisposedException||error is System.Security.Authentication.AuthenticationException||error is OperationCanceledException)
                {Volatile.Write(ref failure,error.Message);packet.done.TrySetResult(false);Dispose();return;}
            }
        }
        public void ClearPending(){lock(gate){foreach(var packet in pending)packet.done.TrySetResult(false);pending.Clear();}}
        public void Dispose(){lock(gate){closed=true;ClearPending();}}
    }
}
