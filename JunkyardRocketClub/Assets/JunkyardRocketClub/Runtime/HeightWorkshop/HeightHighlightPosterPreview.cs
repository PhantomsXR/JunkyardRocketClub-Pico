using UnityEngine.UIElements;
namespace JunkyardRocketClub
{
    public sealed partial class HeightWorkshopUI
    {
        bool highlightPosterShowing;HeightHighlightCard highlightPosterPreview;
        void ToggleHighlightPosterPreview()
        {
            StopHighlightPlayback();highlightPosterShowing=!highlightPosterShowing;
            root.Q<Button>("highlight-poster-preview").text=highlightPosterShowing?"返回视频预览":"预览分享卡";
            Show("highlight-formats",!highlightPosterShowing);Show("highlight-labels",!highlightPosterShowing);Show("highlight-poster-mode",highlightPosterShowing);Show("highlight-playback",!highlightPosterShowing);Show("highlight-strip",!highlightPosterShowing);RenderHighlight();
        }
        void RenderHighlightPosterPreview()
        {
            if(highlightClip==null)return;highlightPosterPreview??=new HeightHighlightCard(1080,1080);
            using(var photo=new HeightHighlightRenderer(highlightClip,S.rig.view,1080,1080))
            {photo.Render(HighlightPosterTime(),false);highlightPosterPreview.Render(photo.Texture,highlightClip.report,highlightName.value,true);}
            highlightImage.image=highlightPosterPreview.Texture;
        }
    }
}
