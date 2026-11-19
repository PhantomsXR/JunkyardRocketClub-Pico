package com.phantomlab.xrobserver.recording;
import android.media.*;
import java.nio.*;
import java.util.*;
import java.io.IOException;

// Post-flight H.264/AAC export. Flexible YUV image planes honor row/pixel strides.
public final class VideoEncoder {
    private MediaCodec video,audio;private MediaMuxer muxer;private int videoTrack=-1,audioTrack=-1,width,height,frame;private long samples;private boolean started,closed,videoEnded,audioEnded;
    private static final class Packet{int track;byte[] bytes;MediaCodec.BufferInfo info;}
    private final ArrayList<Packet> pending=new ArrayList<>();
    private final byte[] yRow,yNextRow,uRow,vRow;
    private final byte[][] rowScratch=new byte[3][];
    public VideoEncoder(String path,int w,int h) throws IOException {
        width=w;height=h;yRow=new byte[w];yNextRow=new byte[w];uRow=new byte[w/2];vRow=new byte[w/2];
        try{
            muxer=new MediaMuxer(path,MediaMuxer.OutputFormat.MUXER_OUTPUT_MPEG_4);
            video=MediaCodec.createEncoderByType("video/avc");MediaFormat v=MediaFormat.createVideoFormat("video/avc",w,h);v.setInteger(MediaFormat.KEY_COLOR_FORMAT,MediaCodecInfo.CodecCapabilities.COLOR_FormatYUV420Flexible);v.setInteger(MediaFormat.KEY_COLOR_STANDARD,MediaFormat.COLOR_STANDARD_BT709);v.setInteger(MediaFormat.KEY_COLOR_RANGE,MediaFormat.COLOR_RANGE_LIMITED);v.setInteger(MediaFormat.KEY_COLOR_TRANSFER,MediaFormat.COLOR_TRANSFER_SDR_VIDEO);v.setInteger(MediaFormat.KEY_BIT_RATE,15000000);v.setInteger(MediaFormat.KEY_FRAME_RATE,30);v.setInteger(MediaFormat.KEY_I_FRAME_INTERVAL,1);video.configure(v,null,null,MediaCodec.CONFIGURE_FLAG_ENCODE);video.start();
            audio=MediaCodec.createEncoderByType("audio/mp4a-latm");MediaFormat a=MediaFormat.createAudioFormat("audio/mp4a-latm",48000,1);a.setInteger(MediaFormat.KEY_AAC_PROFILE,MediaCodecInfo.CodecProfileLevel.AACObjectLC);a.setInteger(MediaFormat.KEY_BIT_RATE,128000);a.setInteger(MediaFormat.KEY_MAX_INPUT_SIZE,8192);audio.configure(a,null,null,MediaCodec.CONFIGURE_FLAG_ENCODE);audio.start();
        }catch(Exception e){release();throw new IOException("Unable to start video encoding",e);}
    }
    private int input(MediaCodec codec) throws IOException {
        long until=System.nanoTime()+5000000000L;
        do{int n=codec.dequeueInputBuffer(10000);if(n>=0)return n;drain(video,true);drain(audio,false);}while(System.nanoTime()<until);
        throw new IOException("Encoder input timed out");
    }
    private static byte limit(int value){return (byte)Math.max(0,Math.min(255,value));}
    private static void row(ByteBuffer buffer,int y,int rowStride,int pixelStride,byte[] values,byte[] scratch){
        int offset=y*rowStride;
        if(pixelStride==1){buffer.position(offset);buffer.put(values);}
        else{
            // U and V may be overlapping views of one interleaved allocation.
            // Preserve the other component and padding while copying whole rows.
            int count=(values.length-1)*pixelStride+1;
            buffer.position(offset);buffer.get(scratch,0,count);
            for(int x=0;x<values.length;x++)scratch[x*pixelStride]=values[x];
            buffer.position(offset);buffer.put(scratch,0,count);
        }
    }
    public void frame(byte[] rgba,float[] mono) throws IOException {
        frameAt(rgba,mono,frame);
    }
    // Live capture holds missing pictures through their timestamps. It must not
    // convert and encode the same RGBA buffer once for every missed 30 Hz tick.
    public void frameAt(byte[] rgba,float[] mono,int atFrame) throws IOException {
        if(atFrame<frame)throw new IOException("Video timestamp moved backwards");
        if(closed)throw new IOException("Encoder closed");int n=input(video);Image image=video.getInputImage(n);if(image==null)throw new IOException("Encoder has no flexible YUV image input");
        try{
            Image.Plane[] planes=image.getPlanes();
            // Plane accessors enter the codec implementation on some phones. Cache them
            // once per frame and copy contiguous rows, rather than per-pixel JNI calls.
            ByteBuffer[] pixels=new ByteBuffer[3];int[] rows=new int[3],strides=new int[3];
            for(int p=0;p<3;p++){
                pixels[p]=planes[p].getBuffer();rows[p]=planes[p].getRowStride();strides[p]=planes[p].getPixelStride();
                int count=((p==0?width:width/2)-1)*strides[p]+1;
                if(strides[p]>1&&(rowScratch[p]==null||rowScratch[p].length<count))rowScratch[p]=new byte[count];
            }
            for(int y=0;y<height;y+=2){
              for(int x=0;x<width;x+=2){
                int rr=0,gg=0,bb=0;
                for(int dy=0;dy<2;dy++){
                    byte[] luma=dy==0?yRow:yNextRow;int pos=((height-1-y-dy)*width+x)*4;
                    for(int dx=0;dx<2;dx++){
                        int at=pos+dx*4,r=rgba[at]&255,g=rgba[at+1]&255,b=rgba[at+2]&255;
                        luma[x+dx]=limit(((47*r+157*g+16*b+128)>>8)+16);rr+=r;gg+=g;bb+=b;
                    }
                }
                int r=rr/4,g=gg/4,b=bb/4;
                uRow[x/2]=limit(((-26*r-86*g+112*b+128)>>8)+128);vRow[x/2]=limit(((112*r-102*g-10*b+128)>>8)+128);
              }
              row(pixels[0],y,rows[0],strides[0],yRow,rowScratch[0]);
              row(pixels[0],y+1,rows[0],strides[0],yNextRow,rowScratch[0]);
              row(pixels[1],y/2,rows[1],strides[1],uRow,rowScratch[1]);row(pixels[2],y/2,rows[2],strides[2],vRow,rowScratch[2]);
            }
        }finally{image.close();}
        video.queueInputBuffer(n,0,width*height*3/2,atFrame*1000000L/30,0);frame=atFrame+1;drain(video,true);
        audioFrame(mono);
    }
    public void audioFrame(float[] mono) throws IOException {
        if(closed)throw new IOException("Encoder closed");
        int at=0;while(at<mono.length){int n=input(audio);ByteBuffer pcm=audio.getInputBuffer(n).order(ByteOrder.LITTLE_ENDIAN);pcm.clear();int count=Math.min(pcm.remaining()/2,mono.length-at);if(count==0)throw new IOException("Encoder audio buffer is empty");for(int i=0;i<count;i++)pcm.putShort((short)(Math.max(-1,Math.min(1,mono[at+i]))*32767));audio.queueInputBuffer(n,0,count*2,samples*1000000L/48000,0);at+=count;samples+=count;drain(audio,false);}
        drain(video,true);drain(audio,false);
    }
    private boolean drain(MediaCodec codec,boolean isVideo) throws IOException {
        if(codec==null||(isVideo?videoEnded:audioEnded))return true;MediaCodec.BufferInfo info=new MediaCodec.BufferInfo();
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
            if(!videoEnded||!audioEnded||!started)throw new IOException("Video finalization timed out");
            // MPEG4 otherwise repeats the previous sample's duration for the
            // last picture, which can extend a sparse capture by a long gap.
            MediaCodec.BufferInfo end=new MediaCodec.BufferInfo();end.set(0,0,frame*1000000L/30,MediaCodec.BUFFER_FLAG_END_OF_STREAM);
            muxer.writeSampleData(videoTrack,ByteBuffer.allocate(0),end);muxer.stop();started=false;
        }finally{release();}
    }
    public void cancel(){release();}
    private void release(){closed=true;if(video!=null){try{video.stop();}catch(Exception ignored){}video.release();video=null;}if(audio!=null){try{audio.stop();}catch(Exception ignored){}audio.release();audio=null;}if(muxer!=null){try{muxer.release();}catch(Exception ignored){}muxer=null;}}
}
