using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;
namespace PhantomLab.Remote.Native
{
    [Serializable]sealed class NativeHeartbeat {public double clientTime;}
    [Serializable]public sealed class NativeVideoSize {public int width,height;}
    [Serializable]sealed class NativeOffer {public int version=1,port,fps=60;public NativeVideoSize[] sizes;public int trackingVersion,displayVersion;public bool stereo;public RemoteCapabilities views;}
    [Serializable]sealed class NativeConfiguration
    {
        public int version=1,port,width,height,fps,bitrate,trackingVersion,displayVersion;public bool stereo;public uint videoSsrc,feedbackSsrc;public string videoKey,feedbackKey;
        public void Validate(){if(version!=1||displayVersion<0||displayVersion>2||stereo&&(width%32!=0)||trackingVersion<0||trackingVersion>1||port<1||port>65535||width<256||width>4096||height<256||height>2304||(width%16)!=0||(height%16)!=0||fps!=60||bitrate<1000000||bitrate>80000000||videoSsrc==0||feedbackSsrc==0||videoSsrc==feedbackSsrc||Convert.FromBase64String(videoKey).Length!=30||Convert.FromBase64String(feedbackKey).Length!=30)throw new ArgumentException("Invalid native media configuration.");}
    }
}
