using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using UnityEngine;
using UnityEngine.Rendering;
using CaptureBridge=UnityEngine.Rendering.CameraCaptureBridge;
using Stopwatch=System.Diagnostics.Stopwatch;

namespace XRObserver.Recording
{
    // The URP camera capture pass runs before screen-space UI composition.
    // No screen capture, UI visibility changes or second AR camera are required.
    [DisallowMultipleComponent]
    public class ObserverRecorder:MonoBehaviour
    {
        protected virtual string FilePrefix=>"XR-Observer";
        protected virtual string GalleryAlbum=>"XR Observer";
        public enum Phase { Idle,Starting,Recording,Finishing,Saving,Saved,Failed }
        public enum RecordingError { None,StartFailed,ProcessingTimeout,EncodingFailed,GalleryTimeout,GalleryFailed }
        public RecordingError Error{get;private set;}
        public int maximumShortEdge=720,maximumLongEdge=1280,captureFramesPerSecond=30;
        public int CapturesQueued{get;private set;}
        public int SkippedCaptureOpportunities{get;private set;}
        public int GpuReadbacksPending=>readbacks;
        public int EncodedVideoFrames{get;private set;}
        public Phase State{get;private set;}
        public bool Busy=>State is Phase.Starting or Phase.Recording or Phase.Finishing or Phase.Saving;
        public string Failure{get;private set;}
        public string LastPath{get;private set;}
        public bool SavePending{get;private set;}
        protected Camera view;protected RenderTexture target;protected Writer writer;protected bool pending;bool registered,destroyed;double started,next,finishingAt;int stopFrame;float savedAt;
        sealed class CaptureSlot {public RenderTexture output;public bool pending,retired;}
        CaptureSlot[] captures;int readbacks;
        readonly AudioTimeline audio=new AudioTimeline();int sampleRate;
        public static Vector2Int CaptureSize(int width,int height)=>CaptureSize(width,height,720,1280);
        public static Vector2Int CaptureSize(int width,int height,int shortEdge,int longEdge)
        {
            float scale=Math.Min(1f,Math.Clamp(shortEdge,2,1080)/(float)Math.Max(1,Math.Min(width,height)));
            scale=Math.Min(scale,Math.Clamp(longEdge,2,1920)/(float)Math.Max(1,Math.Max(width,height)));
            return new Vector2Int(Math.Max(2,(int)(width*scale)/2*2),Math.Max(2,(int)(height*scale)/2*2));
        }
        public void Begin(Camera camera)
        {
            if(Busy||saveInFlight)return;Failure=null;Error=RecordingError.None;SavePending=false;LastPath=null;CapturesQueued=SkippedCaptureOpportunities=EncodedVideoFrames=0;
            try
            {
                if(!camera||!SystemInfo.supportsAsyncGPUReadback)throw new InvalidOperationException("设备暂不支持录像");
                view=camera;sampleRate=AudioSettings.outputSampleRate;var size=CaptureSize(camera.pixelWidth,camera.pixelHeight,maximumShortEdge,maximumLongEdge);
                // Async GPU readback takes several render frames. Three independent
                // targets keep capture running while earlier reads are in flight.
                captures=new CaptureSlot[3];
                for(int i=0;i<captures.Length;i++)
                {
                    var output=new RenderTexture(size.x,size.y,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB){name="Observer video without UI "+i,antiAliasing=1,useDynamicScale=false};
                    captures[i]=new CaptureSlot{output=output};
                    if(!output.Create())throw new IOException("无法创建录像画面");
                }
                target=captures[0].output;
                string folder=Path.Combine(Application.persistentDataPath,"Highlights");Directory.CreateDirectory(folder);
                string path=Path.Combine(folder,FilePrefix+"-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N").Substring(0,6)+".mp4");
                writer=new Writer(path,size.x,size.y,audio);State=Phase.Starting;
                Debug.Log($"Observer recording begin: {size.x}x{size.y}, {path}");
            }
            catch(Exception e){Fail(RecordingError.StartFailed,e.Message);ReleaseTarget();}
        }
        public void Stop()
        {
            if(State is not (Phase.Starting or Phase.Recording))return;
            stopFrame=State==Phase.Recording?Math.Max(0,(int)Math.Ceiling((Time.unscaledTimeAsDouble-started)*30)-1):-1;
            Debug.Log($"Observer recording stop: timeline={stopFrame+1}, encoded={writer?.Frames}, pictures={writer?.VideoFrames}, gpuPending={pending}");
            Unregister();State=Phase.Finishing;finishingAt=Time.realtimeSinceStartupAsDouble;if(!pending)writer?.Finish(stopFrame);
        }
        protected void Update()
        {
            if(writer!=null)
            {
                if(!writer.Done&&((State==Phase.Starting&&writer.SecondsWithoutProgress>45)||
                    (State==Phase.Finishing&&(writer.SecondsWithoutProgress>45||
                        Time.realtimeSinceStartupAsDouble-finishingAt>60||
                        (pending&&Time.realtimeSinceStartupAsDouble-finishingAt>10)))))
                {
                    // A lost GPU callback or stalled native codec must not leave the
                    // only recording control disabled forever. Late callbacks own
                    // their old render target and cannot affect the next recording.
                    var stalled=writer;writer=null;stalled.Abort("Observer recording timed out");Unregister();
                    RetireTargets();
                    Fail(RecordingError.ProcessingTimeout,"录像处理超时，请重试");return;
                }
                if(State==Phase.Starting&&writer.Ready)
                {
                    audio.Reset();started=Time.unscaledTimeAsDouble;next=started;
                    CaptureBridge.AddCaptureAction(view,Capture);registered=true;State=Phase.Recording;
                }
                if(writer.Done)
                {
                    var finished=writer;EncodedVideoFrames=finished.VideoFrames;writer=null;Unregister();RetireTargets();
                    if(finished.Error!=null)Fail(RecordingError.EncodingFailed,"录像失败");
                    else if(finished.Frames==0)State=Phase.Idle;
                    else{LastPath=finished.Path;SavePending=true;Save();}
                    if(finished.Error!=null)Debug.LogWarning("Observer recording: "+finished.Error);
                }
            }
            if(State==Phase.Saving&&Time.realtimeSinceStartupAsDouble-savingAt>60)
                Fail(RecordingError.GalleryTimeout,"保存超时，请重试"); // Keep the completed MP4 and coalesce retries with the running save.
            if(State==Phase.Saved&&Time.unscaledTime-savedAt>2.5f)State=Phase.Idle;
        }
        void Capture(RenderTargetIdentifier source,CommandBuffer commands)
        {
            if(State!=Phase.Recording||writer==null||Time.unscaledTimeAsDouble<next)return;
            if(writer.Backlogged){SkippedCaptureOpportunities++;return;}
            CaptureSlot slot=null;foreach(var available in captures)if(!available.pending){slot=available;break;}
            if(slot==null){SkippedCaptureOpportunities++;return;}
            double now=Time.unscaledTimeAsDouble;int frame=(int)((now-started)*30);int rate=Math.Clamp(captureFramesPerSecond,1,30);next=started+(Math.Floor((now-started)*rate)+1)/rate;
            CapturesQueued++;
            slot.pending=true;readbacks++;pending=true;var current=writer;var output=slot.output;
            commands.Blit(source,output);
            commands.RequestAsyncReadback(output,0,TextureFormat.RGBA32,request=>
            {
                slot.pending=false;
                if(slot.retired||current!=writer){ReleaseTarget(output);return;}
                readbacks--;pending=readbacks>0;
                try
                {
                    if(request.hasError)throw new IOException("GPU video readback failed");
                    current.EnqueueReadback(frame,request.GetData<byte>());
                }
                catch(Exception e){current.Abort(e.Message);Unregister();State=Phase.Finishing;finishingAt=Time.realtimeSinceStartupAsDouble;}
                if((State==Phase.Finishing||destroyed)&&!pending)current.Finish(stopFrame);
                if(destroyed)ReleaseTarget();
            });
        }
        public void Save()
        {
            if(!SavePending||string.IsNullOrEmpty(LastPath)||State==Phase.Saving)return;State=Phase.Saving;
            savingAt=Time.realtimeSinceStartupAsDouble;
            lock(saveGate){if(saveInFlight)return;saveInFlight=true;}
            string path=LastPath,album=GalleryAlbum;
#if UNITY_ANDROID && !UNITY_EDITOR
            Debug.Log("Observer gallery save: "+path);
            try
            {
            ThreadPool.QueueUserWorkItem(_=>
            {
                string problem=null;bool attached=false;
                try
                {
                    if(AndroidJNI.AttachCurrentThread()!=0)throw new IOException("Cannot attach gallery worker to Android");attached=true;
                    using(var unity=new AndroidJavaClass("com.unity3d.player.UnityPlayer"))using(var activity=unity.GetStatic<AndroidJavaObject>("currentActivity"))using(var gallery=new AndroidJavaClass("com.phantomlab.xrobserver.recording.ObserverGallery"))
                        if(string.IsNullOrEmpty(gallery.CallStatic<string>("save",activity,path,album)))throw new IOException("Gallery did not return a saved video");
                }
                catch(Exception e){problem=e.Message;}
                finally
                {
                    try{if(attached)AndroidJNI.DetachCurrentThread();}
                    catch(Exception){} // Cleanup must not lose the completed gallery result.
                    finally{lock(saveGate){saveError=problem;saveFinished=true;}}
                }
            });
            }
            catch(Exception e){lock(saveGate)saveInFlight=false;Saved(false,e.Message);}
#elif UNITY_IOS && !UNITY_EDITOR
            try{ObserverPhotoLibrary.Save(path,result=>{lock(saveGate){saveError=result.Saved?null:result.detail??result.status;saveFinished=true;}});}
            catch(Exception e){lock(saveGate)saveInFlight=false;Saved(false,e.Message);}
#else
            lock(saveGate)saveInFlight=false;Saved(true,null);
#endif
        }
        readonly object saveGate=new object();bool saveFinished,saveInFlight;string saveError;
        double savingAt;
        protected void LateUpdate(){lock(saveGate){if(!saveFinished)return;saveFinished=false;saveInFlight=false;Saved(saveError==null,saveError);}}
        void Saved(bool success,string error)
        {SavePending=!success;if(success){Failure=null;Error=RecordingError.None;State=Phase.Saved;savedAt=Time.unscaledTime;Debug.Log("Observer gallery saved: "+LastPath);}else{Fail(RecordingError.GalleryFailed,"保存失败");Debug.LogWarning("Observer gallery: "+error);}}
        void Fail(RecordingError error,string message){Error=error;Failure=message;State=Phase.Failed;}
        void Unregister(){if(!registered)return;CaptureBridge.RemoveCaptureAction(view,Capture);registered=false;}
        static void ReleaseTarget(RenderTexture output){if(!output)return;output.Release();Destroy(output);}
        void RetireTargets()
        {
            if(captures!=null)foreach(var slot in captures)
            {
                if(slot==null)continue;slot.retired=true;
                if(!slot.pending)ReleaseTarget(slot.output);
            }
            captures=null;target=null;readbacks=0;pending=false;
        }
        void ReleaseTarget(){if(!pending)RetireTargets();}
        protected void OnAudioFilterRead(float[] data,int channels){if(State==Phase.Recording||State==Phase.Finishing)audio.Append(data,channels,sampleRate);}
        protected void OnApplicationPause(bool paused){if(paused)Stop();}
        protected void OnDisable()=>Stop();
        protected void OnDestroy(){destroyed=true;Stop();Unregister();if(!pending)ReleaseTarget();}

        // Four seconds of timestamped mono game output. Never requests a microphone.
        // Missing/overwritten samples become silence instead of shifting the timeline.
        public sealed class AudioTimeline
        {
            readonly object gate=new object();readonly float[] samples=new float[48000*4];long written;double position;
            public void Reset(){lock(gate){written=0;position=0;Array.Clear(samples,0,samples.Length);}}
            public void Append(float[] data,int channels,int rate)
            {
                if(channels<1||rate<1)return;int frames=data.Length/channels;
                lock(gate)
                {
                    while(position<frames)
                    {
                        int a=(int)position,b=Math.Min(a+1,frames-1);float t=(float)(position-a),value=0;
                        for(int c=0;c<channels;c++)value+=data[a*channels+c]*(1-t)+data[b*channels+c]*t;
                        samples[written++%samples.Length]=value/channels;position+=rate/48000d;
                    }
                    position-=frames;
                }
            }
            public void Read(int frame,float[] output)
            {lock(gate){long at=(long)frame*1600;for(int i=0;i<output.Length;i++){long n=at+i;output[i]=n>=Math.Max(0,written-samples.Length)&&n<written?samples[n%samples.Length]:0;}}}
        }
        public sealed class Writer
        {
            struct Packet{public int frame;public byte[] rgba;public bool pooled;}
            readonly object gate=new object();readonly Queue<Packet> packets=new Queue<Packet>();readonly Queue<byte[]> buffers=new Queue<byte[]>();readonly AudioTimeline audio;readonly int width,height;readonly SynchronizationContext main;
            bool finishing;int last,newest=-1;string aborted;public readonly string Path;
            long progress=Stopwatch.GetTimestamp();
            public double SecondsWithoutProgress=>(Stopwatch.GetTimestamp()-Interlocked.Read(ref progress))/(double)Stopwatch.Frequency;
            void Progress()=>Interlocked.Exchange(ref progress,Stopwatch.GetTimestamp());
            public volatile bool Ready,Done;public string Error{get;private set;}public int Frames{get;private set;}public int VideoFrames{get;private set;}
            public bool Backlogged{get{lock(gate)return packets.Count>=2;}}
            public Writer(string path,int w,int h,AudioTimeline sound)
            {Path=path;width=w;height=h;audio=sound;main=SynchronizationContext.Current;new Thread(Run){IsBackground=true,Name="Observer video encoder"}.Start();}
            public void Enqueue(int frame,byte[] rgba)
            {Enqueue(new Packet{frame=frame,rgba=rgba});}
            public void EnqueueReadback(int frame,Unity.Collections.NativeArray<byte> pixels)
            {
                byte[] buffer;lock(gate){if(finishing||aborted!=null||buffers.Count==0)return;buffer=buffers.Dequeue();}
                pixels.CopyTo(buffer);Enqueue(new Packet{frame=frame,rgba=buffer,pooled=true});
            }
            void Return(Packet packet){if(packet.pooled)lock(gate)buffers.Enqueue(packet.rgba);}
            void Enqueue(Packet packet)
            {lock(gate){if(finishing||aborted!=null||packet.frame<=newest){Return(packet);return;}newest=packet.frame;if(packets.Count>=2)Return(packets.Dequeue());packets.Enqueue(packet);Monitor.Pulse(gate);}}
            public void Finish(int frame){lock(gate){last=frame;finishing=true;Monitor.Pulse(gate);}}
            public void Abort(string reason){lock(gate){aborted=reason;Monitor.Pulse(gate);}}
            void Run()
            {
                string temporary=System.IO.Path.ChangeExtension(Path,"partial.mp4");Packet previous=default;var mono=new float[1600];
#if UNITY_ANDROID && !UNITY_EDITOR
                bool attached=false;
#endif
                try
                {
#if UNITY_ANDROID && !UNITY_EDITOR
                    if(AndroidJNI.AttachCurrentThread()!=0)throw new IOException("Cannot attach video worker to Android");attached=true;
#endif
                    lock(gate)for(int i=0;i<4;i++)buffers.Enqueue(new byte[width*height*4]);
                    using(var encoder=new RawEncoder(temporary,width,height,main))
                    {
                        Progress();Ready=true;
                        for(;;)
                        {
                            Packet packet=default;bool has;
                            lock(gate)
                            {
                                while(packets.Count==0&&!finishing&&aborted==null)Monitor.Wait(gate);
                                if(aborted!=null)throw new IOException(aborted);
                                has=packets.Count>0;if(has)packet=packets.Dequeue();
                            }
                            int end=has?packet.frame:last;
                            if(previous.rgba==null&&has){previous=packet;packet.pooled=false;}
                            if(previous.rgba!=null)while(Frames<=end)
                            {
                                lock(gate)if(aborted!=null)throw new IOException(aborted);
                                if(has&&Frames==packet.frame&&previous.rgba!=packet.rgba){Return(previous);previous=packet;packet.pooled=false;}
                                bool picture=true;
#if UNITY_ANDROID && !UNITY_EDITOR
                                // Audio keeps every tick; video timestamps hold the
                                // previous picture until a captured picture changes.
                                // The final picture pins the exact stop duration.
                                picture=Frames==0||(has&&Frames==packet.frame)||(!has&&Frames==last);
#endif
                                audio.Read(Frames,mono);var until=DateTime.UtcNow.AddSeconds(30);
                                while(!encoder.TryFrame(previous.rgba,mono,Frames,picture)){if(DateTime.UtcNow>until)throw new IOException("Video encoder stalled");Thread.Sleep(3);}
                                if(picture)VideoFrames++;
                                Frames++;Progress();
                            }
                            if(has)Return(packet);
                            if(!has)break;
                        }
                        if(Frames>0)encoder.Complete();
                    }
                    lock(gate)
                    {
                        if(aborted!=null)throw new IOException(aborted);
                        if(Frames>0)File.Move(temporary,Path);
                    }
                    Debug.Log($"Observer recording complete: timeline={Frames}, pictures={VideoFrames}, {Path}");
                }
                catch(Exception e){Error=e.ToString();}
                finally
                {
                    try
                    {
                        Return(previous);lock(gate)while(packets.Count>0)Return(packets.Dequeue());
                        if(File.Exists(temporary))File.Delete(temporary);
#if UNITY_ANDROID && !UNITY_EDITOR
                        if(attached)AndroidJNI.DetachCurrentThread();
#endif
                    }
                    catch(Exception e){if(Error==null)Error=e.ToString();}
                    finally{Done=true;}
                }
            }
        }
        sealed class RawEncoder:IDisposable
        {
#if UNITY_EDITOR
            UnityEditor.Media.MediaEncoder encoder;readonly int width,height;readonly SynchronizationContext main;
            public RawEncoder(string path,int w,int h,SynchronizationContext context)
            {
                width=w;height=h;main=context;
                OnMain(()=>encoder=new UnityEditor.Media.MediaEncoder(path,new UnityEditor.Media.VideoTrackEncoderAttributes(new UnityEditor.Media.H264EncoderAttributes{gopSize=30,numConsecutiveBFrames=0,profile=UnityEditor.VideoEncodingProfile.H264High}){frameRate=new UnityEditor.Media.MediaRational(30),width=(uint)w,height=(uint)h,includeAlpha=false,targetBitRate=6000000},new UnityEditor.Media.AudioTrackAttributes{sampleRate=new UnityEditor.Media.MediaRational(48000),channelCount=1,language=""}));
            }
            void OnMain(Action action){Exception error=null;main.Send(_=>{try{action();}catch(Exception e){error=e;}},null);if(error!=null)throw error;}
            public bool TryFrame(byte[] rgba,float[] mono,int frame,bool picture)
            {
                OnMain(()=>{
                using(var pixels=new Unity.Collections.NativeArray<byte>(rgba,Unity.Collections.Allocator.Temp))if(!encoder.AddFrame(width,height,0,TextureFormat.RGBA32,pixels))throw new IOException("Video frame rejected");
                using(var sound=new Unity.Collections.NativeArray<float>(mono,Unity.Collections.Allocator.Temp))if(!encoder.AddSamples(sound))throw new IOException("Video audio rejected");});return true;
            }
            public void Complete(){}
            public void Dispose()=>OnMain(()=>encoder.Dispose());
#else
            readonly ObserverNativeVideo encoder;bool completed;
            public RawEncoder(string path,int w,int h,SynchronizationContext context){encoder=new ObserverNativeVideo(path,w,h);}
            public bool TryFrame(byte[] rgba,float[] mono,int frame,bool picture)
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                if(picture)return encoder.TryRawFrameAt(rgba,mono,frame);
                encoder.RawAudioFrame(mono);return true;
#else
                return encoder.TryRawFrame(rgba,mono);
#endif
            }
            public void Complete()
            {
                encoder.Complete();var until=DateTime.UtcNow.AddSeconds(35);
                while(!encoder.Completed){if(DateTime.UtcNow>until)throw new IOException("Video finalization stalled");Thread.Sleep(10);}completed=true;
            }
            public void Dispose(){if(completed)encoder.Dispose();else encoder.Cancel();}
#endif
        }
    }
}
