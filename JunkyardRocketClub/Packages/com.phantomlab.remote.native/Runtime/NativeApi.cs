using System;
using System.Runtime.InteropServices;
using System.Text;
namespace PhantomLab.Remote.Native
{
    internal static class NativeApi
    {
        internal static void Issue(int eventId,IntPtr data)
        {
            using var command=new UnityEngine.Rendering.CommandBuffer();
            command.IssuePluginEventAndData(plr_render_event(),eventId,data);
            UnityEngine.Graphics.ExecuteCommandBuffer(command);
        }
        internal const int Abi=1;
        const string Library="PhantomLabRemoteNative";
        [DllImport(Library)]internal static extern int plr_abi();
        [DllImport(Library)]internal static extern int plr_features();
        [DllImport(Library)]internal static extern IntPtr plr_srtp_create(byte[] key,int size,uint ssrc,int sending);
        [DllImport(Library)]internal static extern int plr_srtp_transform(IntPtr context,byte[] bytes,ref int length,int capacity,int rtcp);
        [DllImport(Library)]internal static extern void plr_srtp_destroy(IntPtr context);
        [DllImport(Library)]internal static extern IntPtr plr_encoder_create(int width,int height,int fps,int bitrate);
        [DllImport(Library)]internal static extern void plr_encoder_close(IntPtr context);
        [DllImport(Library)]internal static extern void plr_encoder_early_commit(IntPtr context,int enabled);
        [DllImport(Library)]internal static extern void plr_encoder_keyframe(IntPtr context);
        [DllImport(Library)]internal static extern IntPtr plr_encoder_submission(IntPtr context,IntPtr texture,long pts,uint id);
        [DllImport(Library)]internal static extern int plr_encoder_read_timed(IntPtr context,byte[] bytes,int capacity,out int length,out long pts,out uint id,out int keyframe,out EncoderTiming timing);
        [DllImport(Library)]internal static extern int plr_encoder_read(IntPtr context,byte[] bytes,int capacity,out int length,out long pts,out uint id,out int keyframe);
        [DllImport(Library)]internal static extern int plr_encoder_error(IntPtr context,StringBuilder error,int capacity);
        [DllImport(Library)]internal static extern IntPtr plr_render_event();
        [DllImport(Library)]internal static extern IntPtr plr_decoder_create(int width,int height,string codec,byte[] sps,int spsBytes,byte[] pps,int ppsBytes,int lowLatency);
        [DllImport(Library)]internal static extern int plr_decoder_push(IntPtr decoder,byte[] bytes,int length,long pts,int keyframe);
        [DllImport(Library)]internal static extern int plr_decoder_push_view(IntPtr decoder,byte[] bytes,int length,long pts,int keyframe,float[] rotation,uint origin);
        [DllImport(Library)]internal static extern IntPtr plr_decoder_submission(IntPtr decoder,int frame);
        [DllImport(Library)]internal static extern ulong plr_decoder_pose_texture(IntPtr decoder);
        [DllImport(Library)]internal static extern int plr_decoder_status(IntPtr decoder,out ulong texture,out long pts,out int frames,StringBuilder error,int capacity);
        [DllImport(Library)]internal static extern int plr_decoder_stats(IntPtr context,out DecoderStatistics stats);
        [DllImport(Library)]internal static extern void plr_decoder_close(IntPtr decoder);
    }
    public sealed class SrtpContext : IDisposable
    {
        IntPtr handle;readonly object gate=new object();
        public SrtpContext(byte[] key,uint ssrc,bool send)
        {if(key==null||key.Length!=30||ssrc==0)throw new ArgumentException("Invalid SRTP configuration.");handle=NativeApi.plr_srtp_create(key,key.Length,ssrc,send?1:0);if(handle==IntPtr.Zero)throw new InvalidOperationException("SRTP initialization failed.");}
        public bool Transform(byte[] bytes,ref int size,bool rtcp=false)
        {lock(gate){if(handle==IntPtr.Zero)return false;return NativeApi.plr_srtp_transform(handle,bytes,ref size,bytes.Length,rtcp?1:0)==0;}}
        public void Dispose(){lock(gate){if(handle!=IntPtr.Zero)NativeApi.plr_srtp_destroy(handle);handle=IntPtr.Zero;}}
    }
}
