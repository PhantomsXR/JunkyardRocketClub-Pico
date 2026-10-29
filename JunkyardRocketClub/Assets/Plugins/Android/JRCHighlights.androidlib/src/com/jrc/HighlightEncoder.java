package com.jrc;
import android.media.*;
import java.nio.*;
import java.util.*;
import java.io.IOException;

// Post-flight H.264/AAC export. Flexible YUV image planes honor row/pixel strides.
public final class HighlightEncoder {
    private MediaCodec video,audio;private MediaMuxer muxer;private int videoTrack=-1,audioTrack=-1,width,height,frame;private long samples;private boolean started,closed,videoEnded,audioEnded;
    private static final class Packet{int track;byte[] bytes;MediaCodec.BufferInfo info;}
    private final ArrayList<Packet> pending=new ArrayList<>();
    public HighlightEncoder(String path,int w,int h) throws IOException {
        width=w;height=h;
        try{
            muxer=new MediaMuxer(path,MediaMuxer.OutputFormat.MUXER_OUTPUT_MPEG_4);
            video=MediaCodec.createEncoderByType("video/avc");MediaFormat v=MediaFormat.createVideoFormat("video/avc",w,h);v.setInteger(MediaFormat.KEY_COLOR_FORMAT,MediaCodecInfo.CodecCapabilities.COLOR_FormatYUV420Flexible);v.setInteger(MediaFormat.KEY_COLOR_STANDARD,MediaFormat.COLOR_STANDARD_BT709);v.setInteger(MediaFormat.KEY_COLOR_RANGE,MediaFormat.COLOR_RANGE_LIMITED);v.setInteger(MediaFormat.KEY_COLOR_TRANSFER,MediaFormat.COLOR_TRANSFER_SDR_VIDEO);v.setInteger(MediaFormat.KEY_BIT_RATE,15000000);v.setInteger(MediaFormat.KEY_FRAME_RATE,30);v.setInteger(MediaFormat.KEY_I_FRAME_INTERVAL,1);video.configure(v,null,null,MediaCodec.CONFIGURE_FLAG_ENCODE);video.start();
            audio=MediaCodec.createEncoderByType("audio/mp4a-latm");MediaFormat a=MediaFormat.createAudioFormat("audio/mp4a-latm",48000,1);a.setInteger(MediaFormat.KEY_AAC_PROFILE,MediaCodecInfo.CodecProfileLevel.AACObjectLC);a.setInteger(MediaFormat.KEY_BIT_RATE,128000);a.setInteger(MediaFormat.KEY_MAX_INPUT_SIZE,8192);audio.configure(a,null,null,MediaCodec.CONFIGURE_FLAG_ENCODE);audio.start();
        }catch(Exception e){release();throw new IOException("Unable to start video encoding",e);}
    }
    private int input(MediaCodec codec) throws IOException {
        for(int i=0;i<500;i++){int n=codec.dequeueInputBuffer(10000);if(n>=0)return n;drain(video,true);drain(audio,false);}throw new IOException("Encoder input timed out");
    }
    private static byte limit(int value){return (byte)Math.max(0,Math.min(255,value));}
    public void frame(byte[] rgba,float[] mono) throws IOException {
        if(closed)throw new IOException("Encoder closed");int n=input(video);Image image=video.getInputImage(n);if(image==null)throw new IOException("Encoder has no flexible YUV image input");
        try{
            Image.Plane[] planes=image.getPlanes();
            for(int y=0;y<height;y++)for(int x=0;x<width;x++){
                int pos=((height-1-y)*width+x)*4,r=rgba[pos]&255,g=rgba[pos+1]&255,b=rgba[pos+2]&255;
                planes[0].getBuffer().put(y*planes[0].getRowStride()+x*planes[0].getPixelStride(),limit(((47*r+157*g+16*b+128)>>8)+16));
                if((x&1)==0&&(y&1)==0){int rr=0,gg=0,bb=0;for(int dy=0;dy<2;dy++)for(int dx=0;dx<2;dx++){int p=((height-1-y-dy)*width+x+dx)*4;rr+=rgba[p]&255;gg+=rgba[p+1]&255;bb+=rgba[p+2]&255;}r=rr/4;g=gg/4;b=bb/4;planes[1].getBuffer().put((y/2)*planes[1].getRowStride()+(x/2)*planes[1].getPixelStride(),limit(((-26*r-86*g+112*b+128)>>8)+128));planes[2].getBuffer().put((y/2)*planes[2].getRowStride()+(x/2)*planes[2].getPixelStride(),limit(((112*r-102*g-10*b+128)>>8)+128));}
            }
        }finally{image.close();}
        video.queueInputBuffer(n,0,width*height*3/2,frame++*1000000L/30,0);drain(video,true);
        int at=0;while(at<mono.length){n=input(audio);ByteBuffer pcm=audio.getInputBuffer(n).order(ByteOrder.LITTLE_ENDIAN);pcm.clear();int count=Math.min(pcm.remaining()/2,mono.length-at);for(int i=0;i<count;i++)pcm.putShort((short)(Math.max(-1,Math.min(1,mono[at+i]))*32767));audio.queueInputBuffer(n,0,count*2,samples*1000000L/48000,0);at+=count;samples+=count;drain(audio,false);}
        drain(video,true);drain(audio,false);
    }
    private boolean drain(MediaCodec codec,boolean isVideo) throws IOException {
        if(codec==null)return false;MediaCodec.BufferInfo info=new MediaCodec.BufferInfo();
        for(;;){int n=codec.dequeueOutputBuffer(info,0);if(n==MediaCodec.INFO_TRY_AGAIN_LATER)return false;
            if(n==MediaCodec.INFO_OUTPUT_FORMAT_CHANGED){int track=muxer.addTrack(codec.getOutputFormat());if(isVideo)videoTrack=track;else audioTrack=track;if(!started&&videoTrack>=0&&audioTrack>=0){muxer.start();started=true;for(Packet p:pending)muxer.writeSampleData(p.track,ByteBuffer.wrap(p.bytes),p.info);pending.clear();}continue;}
            if(n<0)continue;boolean eos=(info.flags&MediaCodec.BUFFER_FLAG_END_OF_STREAM)!=0;
            try{if(info.size>0&&(info.flags&MediaCodec.BUFFER_FLAG_CODEC_CONFIG)==0){ByteBuffer out=codec.getOutputBuffer(n);out.position(info.offset);out.limit(info.offset+info.size);int track=isVideo?videoTrack:audioTrack;if(started)muxer.writeSampleData(track,out,info);else{if(pending.size()>256)throw new IOException("Muxer tracks unavailable");Packet packet=new Packet();packet.track=track;packet.bytes=new byte[info.size];out.get(packet.bytes);packet.info=new MediaCodec.BufferInfo();packet.info.set(0,info.size,info.presentationTimeUs,info.flags);pending.add(packet);}}}finally{codec.releaseOutputBuffer(n,false);}if(eos){if(isVideo)videoEnded=true;else audioEnded=true;return true;}
        }
    }
    public void finish() throws IOException {
        if(closed)return;
        try{
            int n=input(video);video.queueInputBuffer(n,0,0,frame*1000000L/30,MediaCodec.BUFFER_FLAG_END_OF_STREAM);n=input(audio);audio.queueInputBuffer(n,0,0,samples*1000000L/48000,MediaCodec.BUFFER_FLAG_END_OF_STREAM);
            long until=System.nanoTime()+10000000000L;while((!videoEnded||!audioEnded)&&System.nanoTime()<until){if(!videoEnded)drain(video,true);if(!audioEnded)drain(audio,false);Thread.yield();}
            if(!videoEnded||!audioEnded||!started)throw new IOException("Video finalization timed out");muxer.stop();started=false;
        }finally{release();}
    }
    private void release(){closed=true;if(video!=null){try{video.stop();}catch(Exception ignored){}video.release();video=null;}if(audio!=null){try{audio.stop();}catch(Exception ignored){}audio.release();audio=null;}if(muxer!=null){try{muxer.release();}catch(Exception ignored){}muxer=null;}}
}
