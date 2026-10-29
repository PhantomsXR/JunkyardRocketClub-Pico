#if UNITY_EDITOR
namespace JunkyardRocketClub.Editor
{
    // Existing development tooling keeps this name; networking is shared with UNITY_SERVER.
    public sealed class HeightVerificationClient:JunkyardRocketClub.Verification.HeightVerificationHttp {}
}
#endif
