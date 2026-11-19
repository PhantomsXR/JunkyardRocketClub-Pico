using System;
using System.Threading;
namespace PhantomLab.Remote.Native
{
    // Feed compressed access units independently of Unity Update/render cadence.
    // The callback must not use Unity APIs. Dispose before closing decoder/transport.
    public sealed class NativeVideoFeed : IDisposable
    {
        readonly NativeTransport transport;readonly Thread thread;
        readonly Func<EncodedVideoFrame,int> submit;readonly Action<EncodedVideoFrame> accepted;
        volatile bool stopped;volatile string error;int fed,rejected;
        public string Error=>error;
        public int FedFrames=>Volatile.Read(ref fed);
        public int RejectedFrames=>Volatile.Read(ref rejected);
        public NativeVideoFeed(NativeTransport transport,EncodedVideoFrame first,Func<EncodedVideoFrame,int> submit,Action<EncodedVideoFrame> accepted)
        {
            this.transport=transport??throw new ArgumentNullException(nameof(transport));this.submit=submit??throw new ArgumentNullException(nameof(submit));this.accepted=accepted;
            thread=new Thread(()=>Run(first)){IsBackground=true,Name="PhantomLab decoder feed"};thread.Start();
        }
        void Run(EncodedVideoFrame first)
        {
            try
            {
                var frame=first;
                while(!stopped)
                {
                    if(frame==null&&!transport.TryRead(out frame)){transport.WaitForVideo(10);continue;}
                    int result=submit(frame);
                    if(result<0)throw new InvalidOperationException("Native decoder rejected the video frame.");
                    if(result>0){Interlocked.Increment(ref fed);accepted?.Invoke(frame);}else{Interlocked.Increment(ref rejected);transport.RequestKeyframe();}
                    frame=null;
                }
            }
            catch(Exception e){if(!stopped)error=e.Message;}
        }
        public void Dispose(){stopped=true;thread.Join();}
    }
}
