using System.Security.Cryptography.X509Certificates;
using UnityEngine;
namespace XRObserver
{
    public abstract class ObserverCertificateProvider:MonoBehaviour
    {
        // Called off the main thread. Implementations must not read Unity objects.
        public abstract X509Certificate2 CreateCertificate();
    }
}
