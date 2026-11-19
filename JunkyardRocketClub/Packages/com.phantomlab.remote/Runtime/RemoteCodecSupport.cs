using System;
using System.Linq;
using UnityEngine;

namespace PhantomLab.Remote
{
    public static class RemoteCodecSupport
    {
        public static void ReadDecoderLimits(RemoteCapabilities caps)
        {
#if UNITY_EDITOR_OSX || UNITY_STANDALONE_OSX
            // Apple Silicon is the supported Mac backend. The package's native
            // codec factory reports a fixed 3.1; explicit 5.1 is verified in the
            // native Metal/VideoToolbox loopback suite rather than inferred from it.
            if(SystemInfo.processorType.IndexOf("Apple",StringComparison.OrdinalIgnoreCase)>=0)
            {caps.h264Level=51;caps.decoderWidth=4096;caps.decoderHeight=4096;}
#elif UNITY_ANDROID && !UNITY_EDITOR
            using var list=new AndroidJavaObject("android.media.MediaCodecList",1);
            using var constants=new AndroidJavaClass("android.media.MediaCodecInfo$CodecProfileLevel");
            foreach(var codec in list.Call<AndroidJavaObject[]>("getCodecInfos"))
            {
                using(codec)
                {
                    if(codec.Call<bool>("isEncoder")||!codec.Call<bool>("isHardwareAccelerated")||!codec.Call<string[]>("getSupportedTypes").Any(s=>s.Equals("video/avc",StringComparison.OrdinalIgnoreCase)))continue;
                    using var info=codec.Call<AndroidJavaObject>("getCapabilitiesForType","video/avc");
                    int level=31;
                    foreach(var profile in info.Get<AndroidJavaObject[]>("profileLevels"))using(profile)
                    {
                        int value=profile.Get<int>("level");
                        foreach(int candidate in new[]{31,32,40,41,42,50,51,52})
                        {string name="AVCLevel"+(candidate%10==0?(candidate/10).ToString():candidate.ToString());if(value>=constants.GetStatic<int>(name))level=Math.Max(level,candidate);}
                    }
                    if(level<caps.h264Level)continue;
                    using var video=info.Call<AndroidJavaObject>("getVideoCapabilities");
                    using var widths=video.Call<AndroidJavaObject>("getSupportedWidths");using var heights=video.Call<AndroidJavaObject>("getSupportedHeights");
                    using var upperWidth=widths.Call<AndroidJavaObject>("getUpper");using var upperHeight=heights.Call<AndroidJavaObject>("getUpper");
                    caps.h264Level=level;caps.decoderWidth=Math.Min(8192,upperWidth.Call<int>("intValue"));caps.decoderHeight=Math.Min(8192,upperHeight.Call<int>("intValue"));
                }
            }
#endif
        }
    }
}
