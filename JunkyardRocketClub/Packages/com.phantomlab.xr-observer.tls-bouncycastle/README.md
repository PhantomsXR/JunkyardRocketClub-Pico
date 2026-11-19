# PhantomLab XR Observer TLS Certificate Provider

Optional certificate provider for `com.phantomlab.xr-observer`. Add `BouncyCastleObserverCertificateProvider` to the host and assign it to `ObserverHost.certificates`.

Bouncy Castle 2.7.0 creates a short-lived RSA certificate off the main thread. Platform `SslStream` performs TLS; the viewer pins the complete SHA-256 fingerprint from its invite. No development Apple certificate, signing identity, account secret or shared private-key asset is shipped.

The dependency's original DLL, source/version/hash and MIT license are retained in `Runtime/Plugins`. If your project already supplies the same assembly, integrate an existing certificate provider instead of loading duplicate DLLs. The core can be installed without this add-on.

This provider was extracted from the repository's existing LAN certificate implementation. Runtime networking behavior is separately verified in clean Unity tests; target-device validation remains required.
