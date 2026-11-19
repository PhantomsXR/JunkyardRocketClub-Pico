using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using ZXing;
using ZXing.Common;
using ZXing.QrCode;
using ZXing.QrCode.Internal;
using FormatException=System.FormatException;

namespace PhantomLab.Remote
{
    // Transfer only via the trusted QR: never publish codes in discovery or logs.
    public sealed class RemoteQrInvite
    {
        public readonly RemoteInvite host;
        public readonly string code;
        public readonly long expires;
        public RemoteQrInvite(RemoteInvite host,string code,long expires)
        {
            if(host==null||code==null||code.Length!=6)throw new FormatException("Invalid Remote pairing QR.");
            foreach(char c in code)if(c<'0'||c>'9')throw new FormatException("Invalid Remote pairing QR code.");
            this.host=host;this.code=code;this.expires=expires;
        }
        public override string ToString()=>"phantomlab-remote://"+host.address+":"+host.port+"/pair/v1?code="+code+"&expires="+expires.ToString(CultureInfo.InvariantCulture)+"#"+host.fingerprint;
        public static RemoteQrInvite Create(string invite,string code)=>new RemoteQrInvite(RemoteInvite.Parse(invite),code,DateTimeOffset.UtcNow.ToUnixTimeSeconds()+300);
        public static RemoteQrInvite Parse(string value,long now=0)
        {
            if(value==null||value.Length>320||!Uri.TryCreate(value,UriKind.Absolute,out var uri)||
               uri.Scheme!="phantomlab-remote"||uri.AbsolutePath!="/pair/v1"||uri.UserInfo.Length!=0)
                throw new FormatException("请扫描 Mac 的 XR Remote 配对二维码");
            var query=uri.Query.TrimStart('?').Split('&');
            if(query.Length!=2||!query[0].StartsWith("code=",StringComparison.Ordinal)||!query[1].StartsWith("expires=",StringComparison.Ordinal)||
               !long.TryParse(query[1].Substring(8),NumberStyles.None,CultureInfo.InvariantCulture,out long expiry))
                throw new FormatException("Remote 配对二维码无效");
            if(now==0)now=DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            if(expiry<now||expiry>now+600)throw new FormatException("二维码已过期或设备时间不一致，请刷新 Mac 二维码");
            return new RemoteQrInvite(new RemoteInvite(uri.Host,uri.Port,uri.Fragment.TrimStart('#')),query[0].Substring(5),expiry);
        }
    }
    public enum RemoteQrPixelFormat { Luminance, RGB24, RGBA32, BGRA32 }
    public struct RemoteQrFrame
    {
        public byte[] pixels;
        public int width,height;
        public RemoteQrPixelFormat format;
    }
    public interface IRemoteQrCamera : IDisposable
    {
        void Start();
        bool TryTakeFrame(out RemoteQrFrame frame);
    }
    public static class RemoteQrCode
    {
        public static Texture2D Encode(string payload,int pixels=512)
        {
            var matrix=new QRCodeWriter().encode(payload,BarcodeFormat.QR_CODE,pixels,pixels,new Dictionary<EncodeHintType,object>
                {{EncodeHintType.MARGIN,4},{EncodeHintType.ERROR_CORRECTION,ErrorCorrectionLevel.M}});
            var colors=new Color32[pixels*pixels];
            for(int y=0;y<pixels;y++)for(int x=0;x<pixels;x++)colors[(pixels-1-y)*pixels+x]=matrix[x,y]?new Color32(0,0,0,255):new Color32(255,255,255,255);
            var texture=new Texture2D(pixels,pixels,TextureFormat.RGBA32,false){name="XR Remote pairing QR",filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp,hideFlags=HideFlags.HideAndDontSave};
            texture.SetPixels32(colors);texture.Apply(false,false);return texture;
        }
        public static string Decode(RemoteQrFrame frame)
        {
            if(frame.pixels==null||frame.width<16||frame.height<16||frame.width>4096||frame.height>4096)return null;
            int count=checked(frame.width*frame.height);
            LuminanceSource source;
            if(frame.format==RemoteQrPixelFormat.Luminance)
            {
                if(frame.pixels.Length!=count)return null;
                source=new PlanarYUVLuminanceSource(frame.pixels,frame.width,frame.height,0,0,frame.width,frame.height,false);
            }
            else
            {
                int channels=frame.format==RemoteQrPixelFormat.RGB24?3:4;
                if(frame.pixels.Length!=count*channels)return null;
                var format=frame.format==RemoteQrPixelFormat.RGB24?RGBLuminanceSource.BitmapFormat.RGB24:
                    frame.format==RemoteQrPixelFormat.BGRA32?RGBLuminanceSource.BitmapFormat.BGRA32:RGBLuminanceSource.BitmapFormat.RGBA32;
                source=new RGBLuminanceSource(frame.pixels,frame.width,frame.height,format);
            }
            var reader=new BarcodeReaderGeneric{AutoRotate=true,Options=new DecodingOptions
                {TryHarder=true,TryInverted=true,PossibleFormats=new List<BarcodeFormat>{BarcodeFormat.QR_CODE}}};
            return reader.Decode(source)?.Text;
        }
    }
}
