using UnityEngine;
using UnityEngine.UI;

namespace PhantomLab.Remote
{
    // Local diagnostic only. Upload the same camera frame supplied to QR decoding.
    [RequireComponent(typeof(RawImage))]
    public sealed class RemoteCameraPreview : MonoBehaviour
    {
        Texture2D texture;
        Color32[] colors;
        RawImage image;
        void Awake(){image=GetComponent<RawImage>();image.raycastTarget=false;image.enabled=false;image.uvRect=new Rect(0,1,1,-1);}
        public void Show(RemoteQrFrame frame)
        {
            if(frame.pixels==null||frame.width<16||frame.height<16||frame.width>4096||frame.height>4096)return;
            int count=frame.width*frame.height;
            int channels=frame.format==RemoteQrPixelFormat.Luminance?1:frame.format==RemoteQrPixelFormat.RGB24?3:4;
            if(frame.pixels.Length!=count*channels)return;
            if(!texture||texture.width!=frame.width||texture.height!=frame.height)
            {
                Clear();
                texture=new Texture2D(frame.width,frame.height,TextureFormat.RGBA32,false){name="Remote local camera preview",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
                colors=new Color32[count];image.texture=texture;
                float scale=Mathf.Min(760f/frame.width,420f/frame.height);
                image.rectTransform.sizeDelta=new Vector2(frame.width*scale,frame.height*scale);
            }
            for(int i=0,offset=0;i<count;i++,offset+=channels)
            {
                byte r=frame.pixels[offset],g=channels==1?r:frame.pixels[offset+1],b=channels==1?r:frame.pixels[offset+2];
                if(frame.format==RemoteQrPixelFormat.BGRA32){byte swap=r;r=b;b=swap;}
                // Some native previews leave alpha unset; diagnostic imagery is opaque.
                colors[i]=new Color32(r,g,b,255);
            }
            texture.SetPixels32(colors);texture.Apply(false,false);image.enabled=true;
        }
        public void Clear()
        {
            if(image){image.texture=null;image.enabled=false;}
            if(texture)Destroy(texture);texture=null;colors=null;
        }
        void OnDestroy()=>Clear();
    }
}
