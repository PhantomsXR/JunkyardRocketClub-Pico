using TMPro;
using UnityEngine;

namespace JunkyardRocketClub
{
    // Keep the existing avatar's text/font/pose; compose its label with observer
    // UI so camera-only recording excludes names and IDs as well as panels.
    [DefaultExecutionOrder(1000)]
    public sealed class JrcObserverAvatarLabel:MonoBehaviour
    {
        TMP_Text source;TextMeshProUGUI label;Canvas canvas;XRTabletopAvatar avatar;Bounds sourceBounds,labelBounds;
        string text;TMP_FontAsset font;float fontSize;FontStyles style;
        public void Setup(TMP_Text value)
        {
            source=value;if(!source)return;avatar=source.GetComponentInParent<XRTabletopAvatar>();var renderer=source.GetComponent<Renderer>();if(renderer)renderer.enabled=false;
            canvas=new GameObject("Observed avatar name and ID").AddComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=-11;
            label=new GameObject("Existing avatar label",typeof(RectTransform)).AddComponent<TextMeshProUGUI>();label.transform.SetParent(canvas.transform,false);
            label.raycastTarget=false;label.richText=false;label.textWrappingMode=TextWrappingModes.NoWrap;label.overflowMode=TextOverflowModes.Overflow;label.alignment=TextAlignmentOptions.Center;
            label.rectTransform.anchorMin=label.rectTransform.anchorMax=Vector2.zero;label.rectTransform.sizeDelta=new Vector2(2000,2000);
        }
        void LateUpdate()
        {
            if(!source||!label)return;var camera=Camera.main;
            bool visible=source.gameObject.activeInHierarchy&&source.enabled&&camera;
            if(!visible){canvas.gameObject.SetActive(false);return;}
            if(text!=source.text||font!=source.font||fontSize!=source.fontSize||style!=source.fontStyle)
            {
                text=source.text;font=source.font;fontSize=source.fontSize;style=source.fontStyle;
                source.ForceMeshUpdate(true);sourceBounds=source.textBounds;
                label.font=source.font;label.fontSharedMaterial=source.fontSharedMaterial;label.fontStyle=source.fontStyle;label.text=text;label.fontSize=100;
                label.ForceMeshUpdate(true);labelBounds=label.textBounds;
            }
            var center=camera.WorldToScreenPoint(source.transform.TransformPoint(sourceBounds.center));
            if(center.z<=camera.nearClipPlane||sourceBounds.size.y<=0||labelBounds.size.y<=0){canvas.gameObject.SetActive(false);return;}
            canvas.gameObject.SetActive(true);var colour=source.color;if(avatar)colour.a*=avatar.HeadVisibility;label.color=colour;
            var top=camera.WorldToScreenPoint(source.transform.TransformPoint(sourceBounds.center+Vector3.up*sourceBounds.extents.y));var bottom=camera.WorldToScreenPoint(source.transform.TransformPoint(sourceBounds.center-Vector3.up*sourceBounds.extents.y));
            float scale=Vector2.Distance(top,bottom)/labelBounds.size.y;label.rectTransform.localScale=Vector3.one*scale;
            label.rectTransform.position=new Vector3(center.x-labelBounds.center.x*scale,center.y-labelBounds.center.y*scale,0);
        }
        void OnDisable(){if(canvas)canvas.gameObject.SetActive(false);}
        void OnDestroy(){if(canvas)Destroy(canvas.gameObject);}
    }
}
