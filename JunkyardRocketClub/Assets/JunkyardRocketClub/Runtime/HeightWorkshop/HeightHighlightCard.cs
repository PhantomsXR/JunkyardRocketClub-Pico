using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace JunkyardRocketClub
{
    // Full-frame photography and a single typographic result. Used by preview and export.
    public sealed class HeightHighlightCard:IDisposable
    {
        readonly GameObject root;readonly Camera camera;readonly Canvas canvas;readonly RawImage picture;
        readonly TextMeshProUGUI title,headline,details,signature,kicker;readonly Image veil,topVeil,mark;readonly CanvasGroup ink,brand;
        readonly TMP_FontAsset font;readonly Texture2D gradient,topGradient,logo;readonly Sprite gradientSprite,topSprite,logoSprite;
        bool disposed;public RenderTexture Texture {get;private set;}
        static readonly Color White=new Color(.98f,.97f,.91f),Ink=new Color(.035f,.10f,.12f);
        public HeightHighlightCard(int width,int height)
        {
            font=TMP_FontAsset.CreateFontAsset(WorkshopAssets.Active.uiFont.sourceFontFile,48,6,UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA,1024,1024,AtlasPopulationMode.Dynamic);font.name="Highlight export dynamic";font.isMultiAtlasTexturesEnabled=true;
            // TMP resolves its overflow glyph before growing a dynamic atlas for ordinary text.
            font.TryAddCharacters("…□0123456789 m",out string missing);font.fallbackFontAssetTable=new System.Collections.Generic.List<TMP_FontAsset>{ClubLocaleFonts.TMP};
            // Unity 6.6 TMP's special-character search requires an explicit weight face.
            // The export font is one face; resolve Bold to it instead of a missing weight.
            font.fontWeightTable[7].regularTypeface=font;
            font.material.EnableKeyword("OUTLINE_ON");font.material.SetFloat(ShaderUtilities.ID_OutlineWidth,.025f);font.material.SetColor(ShaderUtilities.ID_OutlineColor,new Color(.02f,.07f,.08f,.65f));
            root=new GameObject("Highlight export composition");root.transform.position=Vector3.one*1800;
            camera=new GameObject("Share composition camera").AddComponent<Camera>();camera.transform.SetParent(root.transform,false);camera.transform.localPosition=new Vector3(0,0,-10);camera.orthographic=true;camera.orthographicSize=height*.5f;camera.cullingMask=1<<29;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Ink;camera.nearClipPlane=.1f;camera.farClipPlane=20;camera.enabled=false;
            Texture=new RenderTexture(width,height,24,RenderTextureFormat.ARGB32);Texture.Create();camera.targetTexture=Texture;camera.aspect=width/(float)height;
            var go=new GameObject("Export canvas",typeof(RectTransform));go.transform.SetParent(root.transform,false);canvas=go.AddComponent<Canvas>();canvas.renderMode=RenderMode.WorldSpace;canvas.worldCamera=camera;go.GetComponent<RectTransform>().sizeDelta=new Vector2(width,height);
            gradient=Gradient(false);topGradient=Gradient(true);gradientSprite=Sprite.Create(gradient,new Rect(0,0,64,256),Vector2.one*.5f);topSprite=Sprite.Create(topGradient,new Rect(0,0,64,256),Vector2.one*.5f);
            logo=Logo();logoSprite=Sprite.Create(logo,new Rect(0,0,64,64),Vector2.one*.5f);
            picture=Child<RawImage>("Clean flight frame");ink=Child<CanvasGroup>("Result typography");ink.GetComponent<RectTransform>().sizeDelta=new Vector2(width,height);
            veil=Child<Image>("Photographic scrim",ink.transform);veil.sprite=gradientSprite;veil.color=Ink;
            kicker=Text("Result context",18,ink.transform);headline=Text("Measured height",100,ink.transform);headline.richText=true;headline.fontStyle=FontStyles.Bold;title=Text("Rocket name",28,ink.transform);details=Text("Result annotation",20,ink.transform);
            brand=Child<CanvasGroup>("Quiet game signature");brand.GetComponent<RectTransform>().sizeDelta=new Vector2(width,height);
            topVeil=Child<Image>("Signature scrim",brand.transform);topVeil.sprite=topSprite;topVeil.color=new Color(Ink.r,Ink.g,Ink.b,.42f);
            mark=Child<Image>("Bottle rocket mark",brand.transform);mark.sprite=logoSprite;mark.color=White;signature=Text("Club signature",20,brand.transform);
            foreach(var t in root.GetComponentsInChildren<Transform>(true))t.gameObject.layer=29;
        }
        static Texture2D Gradient(bool top)
        {
            var texture=new Texture2D(64,256,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};var pixels=new Color[64*256];
            for(int y=0;y<256;y++)for(int x=0;x<64;x++){float t=top?y/255f:1-y/255f;float noise=((x*73+y*151)%17-8)/4080f;pixels[y*64+x]=new Color(1,1,1,Mathf.Clamp01(Mathf.Pow(t,1.6f)+noise));}texture.SetPixels(pixels);texture.Apply();return texture;
        }
        static Texture2D Logo()
        {
            var texture=new Texture2D(64,64,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};var pixels=new Color[4096];
            Vector2[] path={new Vector2(32,5),new Vector2(20,23),new Vector2(20,44),new Vector2(27,50),new Vector2(37,50),new Vector2(44,44),new Vector2(44,23),new Vector2(32,5)};
            float Segment(Vector2 p,Vector2 a,Vector2 b){var d=b-a;return Vector2.Distance(p,a+d*Mathf.Clamp01(Vector2.Dot(p-a,d)/d.sqrMagnitude));}
            for(int y=0;y<64;y++)for(int x=0;x<64;x++){var p=new Vector2(x,63-y);float d=100;for(int i=1;i<path.Length;i++)d=Mathf.Min(d,Segment(p,path[i-1],path[i]));d=Mathf.Min(d,Segment(p,new Vector2(20,30),new Vector2(44,30)));d=Mathf.Min(d,Segment(p,new Vector2(20,35),new Vector2(10,48)));d=Mathf.Min(d,Segment(p,new Vector2(44,35),new Vector2(54,48)));d=Mathf.Min(d,Segment(p,new Vector2(29,54),new Vector2(25,61)));d=Mathf.Min(d,Segment(p,new Vector2(36,54),new Vector2(39,60)));pixels[y*64+x]=new Color(1,1,1,Mathf.Clamp01(2.1f-d));}texture.SetPixels(pixels);texture.Apply();return texture;
        }
        T Child<T>(string name,Transform parent=null)where T:Component
        {var g=new GameObject(name,typeof(RectTransform));g.transform.SetParent(parent??canvas.transform,false);return g.AddComponent<T>();}
        TextMeshProUGUI Text(string name,int size,Transform parent)
        {var t=Child<TextMeshProUGUI>(name,parent);t.font=font;t.color=White;t.fontSize=size;t.enableAutoSizing=true;t.fontSizeMin=size*.65f;t.fontSizeMax=size;t.textWrappingMode=TextWrappingModes.NoWrap;t.overflowMode=TextOverflowModes.Ellipsis;t.richText=false;return t;}
        static void Place(Component c,float x,float y,float w,float h)
        {var r=c.GetComponent<RectTransform>();r.anchorMin=r.anchorMax=r.pivot=new Vector2(0,1);r.anchoredPosition=new Vector2(x,-y);r.sizeDelta=new Vector2(w,h);}
        static void Type(TextMeshProUGUI t,float size){t.fontSizeMin=size*.65f;t.fontSizeMax=size;}
        public void Render(RenderTexture image,FlightReport report,string name,bool card,bool labels=true,string moment=null,int phase=0,float height=0,float opacity=1)
        {
            float w=Texture.width,h=Texture.height,s=Mathf.Min(w,h)/720;bool portrait=h>w,burst=report.failure=="BOTTLE BURST";
            picture.texture=image;float slot=w/h,source=image.width/(float)image.height;picture.uvRect=slot<source?new Rect((1-slot/source)*.5f,0,slot/source,1):new Rect(0,(1-source/slot)*.5f,1,source/slot);Place(picture,0,0,w,h);
            ink.gameObject.SetActive(card||labels);brand.gameObject.SetActive(card||labels);ink.alpha=card?1:opacity;
            float x=card?44*s:portrait?w*.09f:48*s,brandY=card?40*s:portrait?h*.12f:36*s;
            Place(topVeil,0,0,w,h*.22f);Place(mark,x,brandY,30*s,30*s);Place(signature,x+40*s,brandY-1*s,w*.65f,34*s);Type(signature,card?19*s:17*s);ClubLocaleView.Set(signature,"破烂火箭社");
            foreach(var t in new[]{title,headline,details,kicker})t.gameObject.SetActive(true);
            if(card)
            {
                veil.gameObject.SetActive(true);veil.color=new Color(Ink.r,Ink.g,Ink.b,.96f);Place(veil,0,h*.48f,w,h*.52f);
                Type(kicker,18*s);Place(kicker,x,h*.635f,w-x*2,36*s);ClubLocaleView.Set(kicker,burst?"翻车现场":report.wasRecord?"个人新纪录":"本次最高");
                Type(headline,burst?108*s:122*s);Place(headline,x,h*.675f,w-x*2,145*s);ClubLocaleView.Set(headline,burst?"炸了。":report.peak.ToString("F1")+"<size=42%> m</size>");
                Type(title,25*s);Place(title,x,h*.875f,w-x*2,42*s);ClubLocaleView.Set(title,ClubLocale.Raw(name));
                Type(details,16*s);Place(details,x,h*.935f,w-x*2,30*s);ClubLocaleView.Set(details,burst?"最高 "+report.peak.ToString("F1")+" m":report.wasRecord?(report.previousBestHeight>.1f?"比上次纪录高 "+Mathf.Max(0,report.peak-report.previousBestHeight).ToString("F1")+" m":"第一份飞行纪录"):"水火箭 · "+RocketGasDefinition.Get(report.launchSpec.gasId).title);
            }
            else if(phase==2)
            {
                veil.gameObject.SetActive(true);veil.color=new Color(Ink.r,Ink.g,Ink.b,.9f);Place(veil,0,h*.35f,w,h*.65f);
                float y=portrait?h*.51f:h*.47f,inner=w-x-(portrait?w*.2f:x);
                Type(kicker,18*s);Place(kicker,x,y,inner,30*s);ClubLocaleView.Set(kicker,burst?"翻车现场":report.wasRecord?"个人新纪录":"本次最高");
                Type(headline,burst?78*s:90*s);Place(headline,x,y+30*s,inner,110*s);ClubLocaleView.Set(headline,burst?"炸了。":report.peak.ToString("F1")+"<size=42%> m</size>");
                Type(title,25*s);Place(title,x,y+142*s,inner,40*s);ClubLocaleView.Set(title,ClubLocale.Raw(name));
                Type(details,18*s);Place(details,x,y+190*s,inner,30*s);ClubLocaleView.Set(details,burst?"最高 "+report.peak.ToString("F1")+" m":report.wasRecord?(report.previousBestHeight>.1f?"比上次纪录高 "+Mathf.Max(0,report.peak-report.previousBestHeight).ToString("F1")+" m":"第一份飞行纪录"):"水火箭 · "+RocketGasDefinition.Get(report.launchSpec.gasId).title);
            }
            else
            {
                veil.gameObject.SetActive(false);kicker.gameObject.SetActive(false);title.gameObject.SetActive(false);
                float y=portrait?h*.68f:h*.76f;Type(headline,40*s);Place(headline,x,y,w*.68f,55*s);ClubLocaleView.Set(headline,height.ToString("F1")+"<size=48%> m</size>");
                Type(details,18*s);Place(details,x,y+52*s,w*.68f,30*s);ClubLocaleView.Set(details,moment??"");
            }
            Canvas.ForceUpdateCanvases();camera.Render();
        }
        public Texture2D Read(){var active=RenderTexture.active;try{RenderTexture.active=Texture;var t=new Texture2D(Texture.width,Texture.height,TextureFormat.RGBA32,false);t.ReadPixels(new Rect(0,0,Texture.width,Texture.height),0,0);t.Apply();return t;}finally{RenderTexture.active=active;}}
        public void Dispose(){if(disposed)return;disposed=true;Texture.Release();UnityEngine.Object.Destroy(Texture);UnityEngine.Object.Destroy(root);foreach(var atlas in font.atlasTextures)if(atlas)UnityEngine.Object.Destroy(atlas);if(font.material)UnityEngine.Object.Destroy(font.material);UnityEngine.Object.Destroy(font);foreach(var asset in new UnityEngine.Object[]{gradientSprite,topSprite,logoSprite,gradient,topGradient,logo})UnityEngine.Object.Destroy(asset);}
    }
}
