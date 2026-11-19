using System.Security.Cryptography.X509Certificates;
namespace XRObserver.Security
{
    public sealed class BouncyCastleObserverCertificateProvider:ObserverCertificateProvider
    {
        public override X509Certificate2 CreateCertificate()=>BouncyCastleObserverCertificate.Create();
    }
}
