using System;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace PhantomLab.Remote
{
    // Copy/scan this URI through a trusted path. Discovery is only an address book;
    // a discovery advertisement by itself is never a trusted certificate pin.
    public sealed class RemoteInvite
    {
        public readonly string address, fingerprint;
        public readonly int port;
        public RemoteInvite(string address, int port, string fingerprint)
        {
            if (!IPAddress.TryParse(address,out var ip) || ip.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork ||
                port < 1 || port > 65535 || fingerprint == null || fingerprint.Length != 64 ||
                fingerprint.Any(c => !Uri.IsHexDigit(c))) throw new FormatException("Invalid XR Remote invite.");
            this.address=ip.ToString(); this.port=port; this.fingerprint=fingerprint.ToLowerInvariant();
        }
        public override string ToString() => $"phantomlab-remote://{address}:{port}/v1#{fingerprint}";
        public static RemoteInvite Parse(string value)
        {
            if (value == null || value.Length > 256 || !Uri.TryCreate(value.Trim(),UriKind.Absolute,out var u) ||
                u.Scheme != "phantomlab-remote" || u.AbsolutePath != "/v1" || u.Query.Length!=0 || u.UserInfo.Length!=0)
                throw new FormatException("Paste the complete phantomlab-remote invite from the host.");
            return new RemoteInvite(u.Host,u.Port,u.Fragment.TrimStart('#'));
        }
        public static string Fingerprint(X509Certificate certificate)
        { using var sha=SHA256.Create();return BitConverter.ToString(sha.ComputeHash(certificate.GetRawCertData())).Replace("-","").ToLowerInvariant(); }
        public static bool Equal(string a,string b)
        {
            if(a==null || b==null || a.Length!=b.Length) return false;
            int difference=0;for(int i=0;i<a.Length;i++)difference|=a[i]^b[i];return difference==0;
        }
        public static string CreateCode()
        {
            using var rng=RandomNumberGenerator.Create();var bytes=new byte[4];uint value;
            do{rng.GetBytes(bytes);value=BitConverter.ToUInt32(bytes,0);}while(value>=4294000000u);
            return (value%1000000).ToString("D6");
        }
    }
}
