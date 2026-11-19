using XRObserver.Recording;
namespace JunkyardRocketClub
{
    // Preserve the existing component GUID, API and application-facing naming.
    public sealed class XRObserverRecording:ObserverRecorder
    {
        protected override string FilePrefix=>"JRC-Observer";
        protected override string GalleryAlbum=>"JRC Observer";
    }
}
