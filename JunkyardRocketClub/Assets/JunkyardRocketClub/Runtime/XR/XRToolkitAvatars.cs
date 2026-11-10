namespace JunkyardRocketClub
{
    public sealed partial class XRToolkitWorkshopUI
    {
        // Keep the facade entry while all avatar routes use the same tabletop editor.
        public void OpenAvatars()=>OpenAvatarBuilder();
    }
}
