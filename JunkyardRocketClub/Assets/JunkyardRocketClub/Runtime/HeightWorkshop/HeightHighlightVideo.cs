using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
namespace JunkyardRocketClub
{
    public interface IHeightHighlightVideo:IDisposable
    {void Frame(Texture2D texture,float[] mono);}
    public interface IHeightHighlightAsyncVideo:IHeightHighlightVideo
    {
        bool TryFrame(Texture2D texture,float[] mono);
        void Complete();
        bool Completed {get;}
    }
    public static class HeightHighlightVideo
    {
#if UNITY_EDITOR
        public static Func<string,int,int,IHeightHighlightVideo> EditorOpen;
#endif
        public static string Extension
        {
            get{
#if UNITY_EDITOR || UNITY_IOS || UNITY_ANDROID
                return ".mp4";
#else
                return ".avi";
#endif
            }
        }
        public static IHeightHighlightVideo Open(string path,int width,int height)
        {
#if UNITY_EDITOR
            if(EditorOpen!=null)return EditorOpen(path,width,height);
            return new EditorVideo(path,width,height);
#elif UNITY_IOS || UNITY_ANDROID
            return new HeightHighlightNativeVideo(path,width,height);
#else
            return new HeightHighlightAVI(path,width,height);
#endif
        }
#if UNITY_EDITOR
        sealed class EditorVideo:IHeightHighlightVideo
        {
            readonly UnityEditor.Media.MediaEncoder encoder;
            bool disposed;
            public EditorVideo(string path,int width,int height)
            {encoder=new UnityEditor.Media.MediaEncoder(path,new UnityEditor.Media.VideoTrackEncoderAttributes(new UnityEditor.Media.H264EncoderAttributes{gopSize=30,numConsecutiveBFrames=2,profile=UnityEditor.VideoEncodingProfile.H264High}){frameRate=new UnityEditor.Media.MediaRational(30),width=(uint)width,height=(uint)height,includeAlpha=false,targetBitRate=15000000},new UnityEditor.Media.AudioTrackAttributes{sampleRate=new UnityEditor.Media.MediaRational(48000),channelCount=1,language=""});}
            public void Frame(Texture2D texture,float[] mono)
            {encoder.AddFrame(texture);using(var samples=new Unity.Collections.NativeArray<float>(mono,Unity.Collections.Allocator.Temp))encoder.AddSamples(samples);}
            public void Dispose(){if(disposed)return;disposed=true;encoder.Dispose();}
        }
#endif
    }
    // Portable desktop fallback: bounded MJPEG + mono PCM, interleaved AVI with an index.
    public sealed class HeightHighlightAVI:IHeightHighlightVideo
    {
        readonly BinaryWriter writer;readonly List<(string id,int offset,int size)> index=new List<(string,int,int)>();
        readonly long movie,totalFrames,videoLength,audioLength;int frames,samples;bool disposed;
        void Four(string s)=>writer.Write(Encoding.ASCII.GetBytes(s));
        long Begin(string id){Four(id);long at=writer.BaseStream.Position;writer.Write(0);return at;}
        void End(long at){long end=writer.BaseStream.Position;writer.BaseStream.Position=at;writer.Write(checked((int)(end-at-4)));writer.BaseStream.Position=end;}
        void Patch(long at,int value){long p=writer.BaseStream.Position;writer.BaseStream.Position=at;writer.Write(value);writer.BaseStream.Position=p;}
        public HeightHighlightAVI(string path,int width,int height)
        {
            writer=new BinaryWriter(File.Create(path));Four("RIFF");writer.Write(0);Four("AVI ");long header=Begin("LIST");Four("hdrl");long avih=Begin("avih");writer.Write(33333);writer.Write(width*height*30);writer.Write(0);writer.Write(0x10);totalFrames=writer.BaseStream.Position;writer.Write(0);writer.Write(0);writer.Write(2);writer.Write(width*height*3);writer.Write(width);writer.Write(height);for(int i=0;i<4;i++)writer.Write(0);End(avih);
            long stream=Begin("LIST");Four("strl");long strh=Begin("strh");Four("vids");Four("MJPG");writer.Write(0);writer.Write((short)0);writer.Write((short)0);writer.Write(0);writer.Write(1);writer.Write(30);writer.Write(0);videoLength=writer.BaseStream.Position;writer.Write(0);writer.Write(width*height*3);writer.Write(-1);writer.Write(0);writer.Write((short)0);writer.Write((short)0);writer.Write((short)width);writer.Write((short)height);End(strh);long strf=Begin("strf");writer.Write(40);writer.Write(width);writer.Write(height);writer.Write((short)1);writer.Write((short)24);Four("MJPG");writer.Write(width*height*3);for(int i=0;i<4;i++)writer.Write(0);End(strf);End(stream);
            stream=Begin("LIST");Four("strl");strh=Begin("strh");Four("auds");writer.Write(0);writer.Write(0);writer.Write((short)0);writer.Write((short)0);writer.Write(0);writer.Write(2);writer.Write(96000);writer.Write(0);audioLength=writer.BaseStream.Position;writer.Write(0);writer.Write(3200);writer.Write(-1);writer.Write(2);for(int i=0;i<4;i++)writer.Write((short)0);End(strh);strf=Begin("strf");writer.Write((short)1);writer.Write((short)1);writer.Write(48000);writer.Write(96000);writer.Write((short)2);writer.Write((short)16);End(strf);End(stream);End(header);movie=Begin("LIST");Four("movi");
        }
        void Chunk(string id,byte[] data){int offset=checked((int)(writer.BaseStream.Position-movie-4));Four(id);writer.Write(data.Length);writer.Write(data);if((data.Length&1)!=0)writer.Write((byte)0);index.Add((id,offset,data.Length));}
        public void Frame(Texture2D texture,float[] mono)
        {Chunk("00dc",texture.EncodeToJPG(82));var data=new byte[mono.Length*2];for(int i=0;i<mono.Length;i++){short v=(short)(Mathf.Clamp(mono[i],-1,1)*32767);data[i*2]=(byte)v;data[i*2+1]=(byte)(v>>8);}Chunk("01wb",data);frames++;samples+=mono.Length;}
        public void Dispose()
        {if(disposed)return;disposed=true;try{End(movie);long list=Begin("idx1");foreach(var item in index){Four(item.id);writer.Write(item.id=="00dc"?0x10:0);writer.Write(item.offset);writer.Write(item.size);}End(list);Patch(totalFrames,frames);Patch(videoLength,frames);Patch(audioLength,samples);Patch(4,checked((int)writer.BaseStream.Length-8));}finally{writer.Dispose();}}
    }
}
