#!/usr/bin/env python3
"""Run recorder regression tests without opening Unity or building an app.

Unity/JNI/codec boundaries are fakes. Production C# and Java sources are compiled
unchanged. Output and generated stubs stay in a temporary directory.
"""
import json
import os
from pathlib import Path
import shutil
import subprocess
import tempfile

ROOT = Path(__file__).resolve().parents[3]
HERE = Path(__file__).resolve().parent
UNITY = Path(os.environ.get("UNITY_EDITOR_ROOT", "/Applications/Unity/Hub/Editor/6000.6.5f1"))
JAVA = UNITY / "PlaybackEngines/AndroidPlayer/OpenJDK/bin"
SOURCE = ROOT / "JunkyardRocketClub/Assets"
RECORDING = ROOT / "JunkyardRocketClub/Packages/com.phantomlab.xr-observer.recording/Runtime"


def run(*args, cwd=None):
    subprocess.run([str(x) for x in args], cwd=cwd, check=True)


def main():
    dotnet = Path(shutil.which("dotnet") or "/usr/local/share/dotnet/dotnet").resolve()
    dotnet_root = dotnet.parent
    sdk = sorted((dotnet_root / "sdk").iterdir())[-1]
    refs = sorted((dotnet_root / "packs/Microsoft.NETCore.App.Ref").iterdir())[-1]
    runtime = sorted((dotnet_root / "shared/Microsoft.NETCore.App").iterdir())[-1].name
    with tempfile.TemporaryDirectory(prefix="jrc-recording-regression-") as temporary:
        work = Path(temporary)
        fixtures = [
            ("RecorderTests", SOURCE / "JunkyardRocketClub/Runtime/XR/XRObserverRecording.cs"),
            ("NativeVideoTests", SOURCE / "JunkyardRocketClub/Runtime/HeightWorkshop/HeightHighlightNativeVideo.cs"),
        ]
        fixtures.append(("RecorderIOS", SOURCE / "JunkyardRocketClub/Runtime/XR/XRObserverRecording.cs"))
        for name, production in fixtures:
            cs = work / (name + ".cs")
            cs.write_text((HERE / (("RecorderTests" if name == "RecorderIOS" else name) + ".cs.txt")).read_text())
            output = work / (name + ".dll")
            arguments = ["-target:exe", "-langversion:latest", ("-define:UNITY_IOS" if name == "RecorderIOS" else "-define:UNITY_ANDROID"), f'-out:"{output}"']
            arguments += [f'-r:"{path}"' for path in (refs / "ref" / ("net" + runtime.split(".")[0] + ".0")).glob("*.dll")]
            arguments += [f'"{cs}"', f'"{production}"', f'"{RECORDING / ("ObserverRecorder.cs" if name.startswith("Recorder") else "ObserverNativeVideo.cs")}"']
            rsp = work / (name + ".rsp")
            rsp.write_text("\n".join(arguments))
            output.with_suffix(".runtimeconfig.json").write_text(json.dumps({"runtimeOptions": {"tfm": "net" + runtime.split(".")[0] + ".0", "framework": {"name": "Microsoft.NETCore.App", "version": runtime}}}))
            run(dotnet, sdk / "Roslyn/bincore/csc.dll", "@" + str(rsp))
            run(dotnet, output, work / "clips")
        java_sources = []
        for name, content in JAVA_STUBS.items():
            path = work / name
            path.parent.mkdir(parents=True, exist_ok=True)
            path.write_text(content)
            java_sources.append(path)
        probe = work / "com/phantomlab/xrobserver/recording/EncoderTests.java"
        probe.parent.mkdir(parents=True, exist_ok=True)
        probe.write_text((HERE / "EncoderTests.java.txt").read_text())
        java_sources += [probe, RECORDING / "Plugins/Android/ObserverRecording.androidlib/src/com/phantomlab/xrobserver/recording/VideoEncoder.java"]
        run(JAVA / "javac", "-d", work / "classes", *java_sources)
        run(JAVA / "java", "-cp", work / "classes", "com.phantomlab.xrobserver.recording.EncoderTests")


JAVA_STUBS = {
    "android/media/MediaFormat.java": r'''
package android.media;
public class MediaFormat {
 public static final int COLOR_STANDARD_BT709=1,COLOR_RANGE_LIMITED=2,COLOR_TRANSFER_SDR_VIDEO=3;
 public static final String KEY_COLOR_FORMAT="color",KEY_COLOR_STANDARD="standard",KEY_COLOR_RANGE="range",KEY_COLOR_TRANSFER="transfer",KEY_BIT_RATE="bitrate",KEY_FRAME_RATE="fps",KEY_I_FRAME_INTERVAL="iframe",KEY_AAC_PROFILE="aac",KEY_MAX_INPUT_SIZE="max";
 public static MediaFormat createVideoFormat(String s,int w,int h){return new MediaFormat();}
 public static MediaFormat createAudioFormat(String s,int rate,int channels){return new MediaFormat();}
 public void setInteger(String s,int value){}
}
''',
    "android/media/MediaCodecInfo.java": r'''
package android.media;
public class MediaCodecInfo {
 public static class CodecCapabilities{public static final int COLOR_FormatYUV420Flexible=1;}
 public static class CodecProfileLevel{public static final int AACObjectLC=2;}
}
''',
    "android/media/Image.java": r'''
package android.media;
import java.nio.*;
public class Image implements AutoCloseable {
 public static Image last;public static int pixelStride=1,lumaStride=1;public static boolean interleaved;
 public final Plane[] planes;
 public Image(){planes=new Plane[]{new Plane(8,6,lumaStride),new Plane(4,3,pixelStride),new Plane(4,3,pixelStride)};if(interleaved){ByteBuffer uv=ByteBuffer.allocateDirect(planes[1].row*3+1);for(int i=0;i<uv.capacity();i++)uv.put(i,(byte)99);planes[1].data=uv.duplicate();uv.position(1);planes[2].data=uv.slice();}last=this;}
 public Plane[] getPlanes(){return planes;}public void close(){}
 public static class Plane{
  public ByteBuffer data;public final int row,pixel;public int access;
  Plane(int w,int h,int p){row=w*p+7;pixel=p;data=ByteBuffer.allocateDirect(row*h);for(int i=0;i<data.capacity();i++)data.put(i,(byte)99);}
  public ByteBuffer getBuffer(){access++;return data;}
  public int getRowStride(){access++;return row;}
  public int getPixelStride(){access++;return pixel;}
 }
}
''',
    "android/media/MediaCodec.java": r'''
package android.media;
import java.nio.*;
public class MediaCodec {
 public static final int CONFIGURE_FLAG_ENCODE=1,INFO_TRY_AGAIN_LATER=-1,INFO_OUTPUT_FORMAT_CHANGED=-2,BUFFER_FLAG_END_OF_STREAM=4,BUFFER_FLAG_CODEC_CONFIG=2;
 public static boolean stallInput,omitEos;public static int delayedAudioInput;public static MediaCodec video,audio;
 public final java.util.ArrayList<Long> submitted=new java.util.ArrayList<>();public long eosTime;public int audioSamples;
 final boolean isVideo;boolean format,sample,eos,eosRead;public boolean released;
 MediaCodec(boolean v){isVideo=v;if(v)video=this;else audio=this;}
 public static MediaCodec createEncoderByType(String mime){return new MediaCodec(mime.startsWith("video"));}
 public void configure(MediaFormat f,Object a,Object b,int flags){}public void start(){}public void stop(){}public void release(){released=true;}
 public int dequeueInputBuffer(long wait){
  if(stallInput){try{Thread.sleep(10);}catch(Exception e){}return -1;}
  if(!isVideo&&video.eos&&delayedAudioInput-->0)return -1;return 0;
 }
 public Image getInputImage(int n){return new Image();}
 public ByteBuffer getInputBuffer(int n){return ByteBuffer.allocate(8192);}
 public void queueInputBuffer(int n,int off,int size,long time,int flags){if((flags&BUFFER_FLAG_END_OF_STREAM)!=0){eos=true;eosTime=time;}else{sample=true;submitted.add(time);if(!isVideo)audioSamples+=size/2;}}
 public int dequeueOutputBuffer(BufferInfo info,long wait){
  if(eosRead)throw new IllegalStateException("Output requested after EOS");
  if(!format){format=true;return INFO_OUTPUT_FORMAT_CHANGED;}
  if(sample){sample=false;info.set(0,1,0,0);return 0;}
  if(eos&&!omitEos){eosRead=true;info.set(0,0,0,BUFFER_FLAG_END_OF_STREAM);return 0;}
  return INFO_TRY_AGAIN_LATER;
 }
 public MediaFormat getOutputFormat(){return new MediaFormat();}
 public ByteBuffer getOutputBuffer(int n){return ByteBuffer.wrap(new byte[]{1});}
 public void releaseOutputBuffer(int n,boolean render){}
 public static class BufferInfo{
  public int offset,size,flags;public long presentationTimeUs;
  public void set(int o,int s,long time,int f){offset=o;size=s;presentationTimeUs=time;flags=f;}
 }
}
''',
    "android/media/MediaMuxer.java": r'''
package android.media;
import java.nio.*;
public class MediaMuxer {
 public static MediaMuxer last;public boolean stopped,released;public long videoEnd=-1;int tracks;
 public static class OutputFormat{public static final int MUXER_OUTPUT_MPEG_4=0;}
 public MediaMuxer(String path,int format){last=this;}
 public int addTrack(MediaFormat f){return tracks++;}public void start(){}
 public void writeSampleData(int track,ByteBuffer data,MediaCodec.BufferInfo info){if(track==0&&info.size==0&&(info.flags&MediaCodec.BUFFER_FLAG_END_OF_STREAM)!=0)videoEnd=info.presentationTimeUs;}
 public void stop(){stopped=true;}public void release(){released=true;}
}
''',
}

if __name__ == "__main__":
    main()
