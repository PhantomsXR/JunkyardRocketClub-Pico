import android.media.MediaCodecInfo;
import android.media.MediaCodecList;
import java.io.FileInputStream;
import java.nio.ByteBuffer;
import java.nio.ByteOrder;
public final class PhantomLabCodecValidation {
    static native String run(String library,String fixture,String codec,boolean lowLatency,int preload,int burst,int renderFps);
    public static void main(String[] args)throws Exception {
        byte[] header=new byte[20];try(FileInputStream f=new FileInputStream(args[2])){if(f.read(header)!=header.length)throw new IllegalArgumentException("Invalid fixture");}
        ByteBuffer b=ByteBuffer.wrap(header).order(ByteOrder.LITTLE_ENDIAN);int width=b.getInt(4),height=b.getInt(8);String codec=null;boolean low=false;
        for(MediaCodecInfo info:new MediaCodecList(MediaCodecList.ALL_CODECS).getCodecInfos()) {
            if(info.isEncoder()||!info.isHardwareAccelerated())continue;
            try{MediaCodecInfo.CodecCapabilities caps=info.getCapabilitiesForType("video/avc");if(caps.getVideoCapabilities().areSizeAndRateSupported(width,height,60)){codec=info.getName();low=caps.isFeatureSupported("low-latency");break;}}catch(IllegalArgumentException ignored){}
        }
        if(codec==null)throw new IllegalStateException("No hardware H264 decoder at 60fps");
        System.load(args[0]);String result=run(args[1],args[2],codec,low,args.length>3?Integer.parseInt(args[3]):1,args.length>4?Integer.parseInt(args[4]):1,args.length>5?Integer.parseInt(args[5]):90);System.out.println("PLR_DECODER_CODEC "+codec+" lowLatency="+low);System.out.println("PLR_DECODER_RESULT "+result);if(!result.contains("\"passed\":true"))System.exit(1);
    }
}
