using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.UIElements;
namespace JunkyardRocketClub
{
    public sealed partial class HeightWorkshopUI
    {
        HeightHighlightRenderer highlightView;HeightHighlightAudio highlightAudio;HeightHighlightCapture.Clip highlightClip;
        AudioSource highlightSpeaker;AudioClip highlightPlaybackAudio;Image highlightImage;Slider highlightTimeline,highlightStartSlider,highlightEndSlider;
        Label highlightStatus;TextField highlightName;Toggle highlightLabels,highlightPortrait;bool highlightPlaying,highlightWide,highlightSlow,highlightExporting,highlightCancel;
        float highlightAt,highlightStart,highlightEnd;string highlightLastFile,highlightFileFlightId;
        IHeightHighlightVideo highlightWriter;HeightHighlightCard highlightComposition;HeightHighlightRenderer highlightExportRenderer;string highlightPartial;
        public bool HighlightExporting=>highlightExporting;
        public string HighlightLastFile=>highlightLastFile;
        public float HighlightPlayTime=>highlightAt;
#if UNITY_EDITOR
        public string HighlightExportDirectory {get;set;}
#endif
        void SetupHighlightSharing()
        {ActionButton(root.Q("result-actions"),"分享",OpenHighlights,"result-highlight","share-action");}
        public void OpenHighlights()
        {
            if(!owner.Highlights.Ready)return;
            var body=OpenModal("分享这次试飞");root.Q("modal-dialog").AddToClassList("highlights-dialog");
            highlightClip=owner.Highlights.Latest;highlightView=new HeightHighlightRenderer(highlightClip,S.rig.view,960,540);highlightAudio=new HeightHighlightAudio(highlightClip);
            highlightPreviewCard=new HeightHighlightCard(highlightView.Texture.width,highlightView.Texture.height);
            if(highlightFileFlightId!=highlightClip.report.flightId)highlightLastFile=null;
            var range=highlightClip.Highlight();highlightStart=range.x;highlightEnd=Mathf.Min(range.y,range.x+15);highlightAt=highlightStart;highlightWide=highlightSlow=false;
            var layout=new VisualElement();layout.AddToClassList("highlight-layout");body.Add(layout);
            var media=new VisualElement();media.AddToClassList("highlight-media");layout.Add(media);
            var stage=new VisualElement();stage.AddToClassList("highlight-stage");media.Add(stage);
            highlightImage=new Image{name="highlight-preview",image=highlightPreviewCard.Texture,scaleMode=ScaleMode.ScaleToFit};highlightImage.AddToClassList("highlight-preview");stage.Add(highlightImage);Label(media,"分享卡 · 1:1 · 1080×1080","poster-mode-note","highlight-poster-mode");Show("highlight-poster-mode",false);
            var playback=new VisualElement{name="highlight-playback"};playback.AddToClassList("highlight-playback");media.Add(playback);
            ActionButton(playback,"播放",ToggleHighlightPlayback,"highlight-play","studio-play");
            highlightTimeReadout=Label(playback,"","highlight-time","highlight-time");
            ActionButton(playback,"跟随",()=>{highlightWide=!highlightWide;DecorateAction("highlight-view","wide",highlightWide?"全景":"跟随");RenderHighlight();},"highlight-view","studio-tool");
            ActionButton(playback,"1×",()=>{StopHighlightPlayback();highlightSlow=!highlightSlow;root.Q<Button>("highlight-speed").text=highlightSlow?"0.5×":"1×";RefreshHighlightReadouts();},"highlight-speed","studio-tool");
            var strip=new VisualElement{name="highlight-strip"};strip.AddToClassList("highlight-strip");media.Add(strip);
            highlightRangeBand=new VisualElement{pickingMode=PickingMode.Ignore};highlightRangeBand.AddToClassList("highlight-range");strip.Add(highlightRangeBand);
            highlightTimeline=new Slider(0,highlightClip.Duration){name="highlight-timeline"};highlightTimeline.AddToClassList("movie-seek");strip.Add(highlightTimeline);
            highlightTimeline.RegisterValueChangedCallback(e=>{StopHighlightPlayback();highlightAt=e.newValue;RenderHighlight();});
            var inspector=new ScrollView(ScrollViewMode.Vertical){name="highlight-inspector",horizontalScrollerVisibility=ScrollerVisibility.Hidden};layout.Add(inspector);VisualElement controls=inspector.contentContainer;
            var tabs=new VisualElement();tabs.AddToClassList("studio-tabs");controls.Add(tabs);
            ActionButton(tabs,"片段",()=>HighlightTab(false),"highlight-tab-clip");ActionButton(tabs,"画面",()=>HighlightTab(true),"highlight-tab-style");
            var cuts=new VisualElement{name="highlight-cut-options"};controls.Add(cuts);
            Label(cuts,"选择你想留下的瞬间","studio-heading");
            var presets=new VisualElement();presets.AddToClassList("studio-presets");cuts.Add(presets);
            ActionButton(presets,"精彩瞬间",()=>SetHighlightRange(highlightClip.Highlight()),"highlight-best");
            ActionButton(presets,highlightClip.Duration>30?"前 30 秒":"完整试飞",()=>SetHighlightRange(new Vector2(0,Mathf.Min(30,highlightClip.Duration))),"highlight-full");
            highlightStartSlider=new Slider("从这里开始",0,highlightClip.Duration){name="highlight-start"};highlightEndSlider=new Slider("到这里结束",0,highlightClip.Duration){name="highlight-end"};cuts.Add(highlightStartSlider);cuts.Add(highlightEndSlider);
            highlightStartSlider.RegisterValueChangedCallback(e=>SetHighlightRange(new Vector2(e.newValue,Mathf.Max(e.newValue+.5f,highlightEnd))));highlightEndSlider.RegisterValueChangedCallback(e=>SetHighlightRange(new Vector2(Mathf.Min(highlightStart,e.newValue-.5f),e.newValue)));
            highlightShapeReadout=Label(cuts,"","studio-summary","highlight-summary");
            Label(cuts,"拖动下方胶片可预览。起止点只改变导出范围。","studio-note");
            var style=new VisualElement{name="highlight-style-options"};controls.Add(style);
            Label(style,"让作品自己说话","studio-heading");
            highlightName=new TextField("作品名字"){name="highlight-name",value=highlightClip.report.design?.name??"我的怪火箭",maxLength=28};style.Add(highlightName);highlightName.RegisterValueChangedCallback(_=>RenderHighlight());
            var formats=new VisualElement{name="highlight-formats"};formats.AddToClassList("studio-presets");style.Add(formats);
            ActionButton(formats,"横版 16:9",()=>highlightPortrait.value=false,"highlight-landscape");ActionButton(formats,"竖版 9:16",()=>highlightPortrait.value=true,"highlight-vertical");
            highlightPortrait=new Toggle{ name="highlight-portrait",value=false};highlightPortrait.style.display=DisplayStyle.None;style.Add(highlightPortrait);
            highlightPortrait.RegisterValueChangedCallback(e=>{StopHighlightPlayback();highlightView.Dispose();highlightPreviewCard.Dispose();highlightView=new HeightHighlightRenderer(highlightClip,S.rig.view,e.newValue?540:960,e.newValue?960:540);highlightPreviewCard=new HeightHighlightCard(highlightView.Texture.width,highlightView.Texture.height);highlightImage.image=highlightPreviewCard.Texture;RefreshHighlightReadouts();RenderHighlight();});
            highlightLabels=new Toggle("视频水印与测量"){name="highlight-labels",value=true};style.Add(highlightLabels);highlightLabels.RegisterValueChangedCallback(_=>RenderHighlight());
            ActionButton(style,"预览分享卡",ToggleHighlightPosterPreview,"highlight-poster-preview","poster-preview-action");
            Label(style,"视频与卡片均可先预览，再保存。","studio-note");
            var files=new VisualElement();files.AddToClassList("studio-file-tools");style.Add(files);
            ActionButton(files,"复制蓝图",CopyHighlightBlueprint,"highlight-copy");ActionButton(files,Touch?"分享文件":"显示文件",ShareHighlightFile,"highlight-share-file");
            highlightStatus=Label(body,highlightClip.truncated?"记录达到容量上限，仅可导出已记录部分。":"最近一次试飞 · 回放不消耗材料，也不重复结算。","highlight-status","highlight-status");
            ModalAction("返回",CloseModal,"modal-close");ModalAction("保存分享卡",SaveHighlightCard,"highlight-save-card");ModalAction("导出视频",()=>StartCoroutine(ExportHighlight()),"highlight-export-video",true);
            foreach(var item in new[]{("highlight-play","play"),("highlight-view","wide"),("highlight-best","spark"),("highlight-full","film"),("highlight-copy","copy"),("highlight-share-file","export"),("highlight-save-card","camera"),("highlight-export-video","export"),("modal-close","undo")})DecorateAction(item.Item1,item.Item2);
            WorkshopControlSkin.Apply(body,Touch);HighlightTab(false);BuildHighlightFilmstrip();SetHighlightRange(new Vector2(highlightStart,highlightEnd));
        }
        void SetHighlightRange(Vector2 range)
        {
            if(highlightView==null||highlightExporting)return;StopHighlightPlayback();
            highlightStart=Mathf.Clamp(range.x,0,Mathf.Max(0,highlightClip.Duration-.5f));highlightEnd=Mathf.Clamp(range.y,highlightStart+.5f,Mathf.Min(highlightClip.Duration,highlightStart+30));
            highlightStartSlider.SetValueWithoutNotify(highlightStart);highlightEndSlider.SetValueWithoutNotify(highlightEnd);highlightAt=highlightStart;RenderHighlight();
            highlightStartSlider.label="开始  "+highlightStart.ToString("F1")+" s";highlightEndSlider.label="结束  "+highlightEnd.ToString("F1")+" s";RefreshHighlightReadouts();
        }
        void RenderHighlight(){if(highlightView==null)return;if(highlightPosterShowing){RenderHighlightPosterPreview();return;}highlightImage.image=highlightPreviewCard.Texture;highlightView.Render(highlightAt,highlightWide);highlightPreviewCard.Render(highlightView.Texture,highlightClip.report,highlightName?.value??highlightClip.report.design?.name,false,highlightLabels?.value??true,HighlightCaption(highlightAt),!highlightPlaying&&highlightAt>=highlightEnd-.01f?2:0,HighlightHeight(highlightAt));highlightTimeline.SetValueWithoutNotify(highlightAt);RefreshHighlightReadouts();}
        void ToggleHighlightPlayback()
        {
            if(highlightPlaying){StopHighlightPlayback();return;}if(highlightAt>=highlightEnd||highlightAt<highlightStart)highlightAt=highlightStart;
            if(!highlightSpeaker){highlightSpeaker=new GameObject("Highlight playback · game audio only").AddComponent<AudioSource>();highlightSpeaker.transform.SetParent(transform,false);highlightSpeaker.playOnAwake=false;highlightSpeaker.spatialBlend=0;}
            if(highlightPlaybackAudio)Destroy(highlightPlaybackAudio);float speed=highlightSlow?.5f:1;
            var pcm=highlightAudio.Samples(highlightAt,(highlightEnd-highlightAt)/speed,speed);highlightPlaybackAudio=AudioClip.Create("Recorded game events",pcm.Length,1,48000,false);highlightPlaybackAudio.SetData(pcm,0);highlightSpeaker.clip=highlightPlaybackAudio;highlightSpeaker.volume=highlightClip.volume>0?Mathf.Clamp01(S.feedback.soundVolume/highlightClip.volume):0;highlightSpeaker.Play();highlightPlaying=true;DecorateAction("highlight-play","pause","暂停");
        }
        void StopHighlightPlayback(){highlightPlaying=false;if(highlightSpeaker)highlightSpeaker.Stop();var b=root?.Q<Button>("highlight-play");if(b!=null)DecorateAction("highlight-play","play","播放");}
        void TickHighlightSharing()
        {
            if(highlightView==null||highlightExporting||!highlightPlaying)return;
            highlightAt=Mathf.Min(highlightEnd,highlightAt+Time.unscaledDeltaTime*(highlightSlow?.5f:1));RenderHighlight();
            if(highlightSpeaker)highlightSpeaker.volume=highlightClip.volume>0?Mathf.Clamp01(S.feedback.soundVolume/highlightClip.volume):0;
            if(highlightAt>=highlightEnd)StopHighlightPlayback();
        }
        void ReleaseHighlightView()
        {
            highlightCancel=true;StopHighlightPlayback();highlightPosterShowing=false;highlightPosterPreview?.Dispose();highlightPosterPreview=null;highlightView?.Dispose();highlightView=null;highlightPreviewCard?.Dispose();highlightPreviewCard=null;ClearHighlightFilmstrip();highlightAudio=null;highlightClip=null;
            if(highlightPlaybackAudio)Destroy(highlightPlaybackAudio);highlightPlaybackAudio=null;if(highlightSpeaker)Destroy(highlightSpeaker.gameObject);highlightSpeaker=null;
        }
        void AbortHighlightExport()
        {
            highlightCancel=true;try{highlightWriter?.Dispose();}catch(Exception){}highlightWriter=null;highlightComposition?.Dispose();highlightComposition=null;highlightExportRenderer?.Dispose();highlightExportRenderer=null;
            if(highlightPartial!=null&&File.Exists(highlightPartial))File.Delete(highlightPartial);highlightPartial=null;
        }
        string HighlightPath(string extension)
        {
            string folder=Path.Combine(Application.persistentDataPath,"Highlights");
#if UNITY_EDITOR
            if(!string.IsNullOrEmpty(HighlightExportDirectory))folder=HighlightExportDirectory;
#endif
            Directory.CreateDirectory(folder);return Path.Combine(folder,"JRC-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N").Substring(0,6)+extension);
        }
        void SaveHighlightCard()
        {
            if(highlightView==null||highlightExporting)return;StopHighlightPlayback();
            try
            {
                string file=HighlightPath(".png");
                using(var photo=new HeightHighlightRenderer(highlightClip,S.rig.view,1080,1080))using(var card=new HeightHighlightCard(1080,1080)){photo.Render(HighlightPosterTime(),false);card.Render(photo.Texture,highlightClip.report,highlightName.value,true);var image=card.Read();try{File.WriteAllBytes(file,image.EncodeToPNG());}finally{Destroy(image);}}
                highlightLastFile=file;highlightFileFlightId=highlightClip.report.flightId;ClubLocaleView.Set(highlightStatus,"分享卡已保存。可分享文件，或继续剪一个片段。");ShowHighlightStatus();RenderHighlight();SaveHighlightToAlbum(file);
            }
            catch(Exception e){Debug.LogWarning("Share card export: "+e.Message);ClubLocaleView.Set(highlightStatus,"分享卡未能保存，请检查剩余空间后重试。");}
        }
        void SaveHighlightToAlbum(string file)
        {
            if(!HeightHighlightPhotoLibrary.Supported)return;
            ClubLocaleView.Set(highlightStatus,"正在保存到相册…");ShowHighlightStatus();
            HeightHighlightPhotoLibrary.Save(file,result=>
            {
                if(!this||highlightClip==null||highlightLastFile!=file)return;
                ClubLocaleView.Set(highlightStatus,result.Saved?"已保存到相册。":result.status=="denied"?"未允许添加到相册。文件已保留，可用“分享文件”保存，或到系统设置允许相册添加。":"相册保存失败，文件已保留。可以重试分享文件。");ShowHighlightStatus();
                if(result.status=="failed")Debug.LogWarning("Photo library export: "+result.detail);
            });
        }
        void CopyHighlightBlueprint()
        {var design=JsonUtility.FromJson<SavedDesign>(JsonUtility.ToJson(highlightClip.report.design));design.saved=true;GUIUtility.systemCopyBuffer=owner.Library.Export(design);ClubLocaleView.Set(highlightStatus,"蓝图码已复制。朋友导入后就能试造同款。");}
        void ShareHighlightFile()
        {
            if(string.IsNullOrEmpty(highlightLastFile)||!File.Exists(highlightLastFile)){ClubLocaleView.Set(highlightStatus,"先保存分享卡或导出视频。");return;}
            try{HeightHighlightNativeVideo.Share(highlightLastFile);}catch(Exception e){Debug.LogWarning("Highlight share: "+e.Message);ClubLocaleView.Set(highlightStatus,"文件已保存，暂时无法打开系统分享。稍后可以再次尝试。");}
        }
        void LockHighlightControls(bool locked)
        {foreach(var e in root.Q("modal-body").Query<VisualElement>().ToList())if(e is Button||e is Slider||e is TextField||e is Toggle)e.SetEnabled(!locked);root.Q<Button>("highlight-save-card").SetEnabled(!locked);root.Q<Button>("highlight-export-video").SetEnabled(!locked);root.Q<Button>("modal-close").text=locked?"取消导出":"返回";}
        void ShowHighlightStatus(){highlightStatus?.GetFirstAncestorOfType<ScrollView>()?.ScrollTo(highlightStatus);}
        IEnumerator ExportHighlight()
        {
            if(highlightView==null||highlightExporting)yield break;StopHighlightPlayback();highlightExporting=true;highlightCancel=false;LockHighlightControls(true);ShowHighlightStatus();
            string path=null,temp=null;IHeightHighlightVideo writer=null;HeightHighlightCard composition=null;HeightHighlightRenderer renderer=null;Exception failure=null;bool complete=false;
            try
            {
                float speed=highlightSlow?.5f:1;int content=Mathf.CeilToInt((highlightEnd-highlightStart)/speed*30),count=content+45;
                int width=highlightPortrait.value?1080:1920,height=highlightPortrait.value?1920:1080;
                try{path=HighlightPath(HeightHighlightVideo.Extension);temp=Path.Combine(Path.GetDirectoryName(path),Path.GetFileNameWithoutExtension(path)+".partial"+Path.GetExtension(path));highlightPartial=temp;renderer=new HeightHighlightRenderer(highlightClip,S.rig.view,width,height);highlightExportRenderer=renderer;composition=new HeightHighlightCard(width,height);highlightComposition=composition;writer=HeightHighlightVideo.Open(temp,width,height);highlightWriter=writer;}catch(Exception e){failure=e;}
                for(int i=0;writer!=null&&failure==null&&i<count&&!highlightCancel;i++)
                {
                    float at=highlightStart+Mathf.Clamp(i,0,content-1)/30f*speed;Texture2D image=null;float[] audio=null;
                    yield return new WaitForEndOfFrame();
                    try
                    {
                        try{renderer.Render(at,highlightWide);composition.Render(renderer.Texture,highlightClip.report,highlightName.value,false,highlightLabels.value,HighlightCaption(at),i>=content?2:0,HighlightHeight(at),i>=content?Mathf.SmoothStep(0,1,(i-content+1)/6f):1);image=composition.Read();audio=i<content?highlightAudio.Samples(at,1f/30,speed):new float[1600];}catch(Exception e){failure=e;}
                        if(failure==null&&writer is IHeightHighlightAsyncVideo asynchronous)
                        {
                            bool accepted=false;float deadline=Time.realtimeSinceStartup+40;
                            while(!accepted&&!highlightCancel&&failure==null){try{accepted=asynchronous.TryFrame(image,audio);if(!accepted&&Time.realtimeSinceStartup>deadline)failure=new IOException("编码队列长时间无响应");}catch(Exception e){failure=e;}if(!accepted&&failure==null)yield return null;}
                        }
                        else if(failure==null){try{writer.Frame(image,audio);}catch(Exception e){failure=e;}}
                    }
                    finally{if(image)Destroy(image);}
                    ClubLocaleView.Set(highlightStatus,"正在导出 "+Mathf.RoundToInt((i+1)*100f/count)+"% · 可以取消");yield return null;
                }
                if(!highlightCancel&&failure==null&&writer is IHeightHighlightAsyncVideo finishing)
                {
                    try{finishing.Complete();}catch(Exception e){failure=e;}
                    ClubLocaleView.Set(highlightStatus,"正在完成视频…");bool finished=false;float deadline=Time.realtimeSinceStartup+120;
                    while(!finished&&!highlightCancel&&failure==null){try{finished=finishing.Completed;if(!finished&&Time.realtimeSinceStartup>deadline)failure=new IOException("视频收尾长时间无响应");}catch(Exception e){failure=e;}if(!finished&&failure==null)yield return null;}
                }
                try{writer?.Dispose();writer=null;}catch(Exception e){failure=e;}
                if(!highlightCancel&&failure==null){try{File.Move(temp,path);highlightLastFile=path;highlightFileFlightId=highlightClip.report.flightId;complete=true;}catch(Exception e){failure=e;}}
                if(failure!=null)Debug.LogWarning("Highlight export: "+failure.Message);
                ClubLocaleView.Set(highlightStatus,complete?"视频已保存，包含本次游戏音效。可预览或分享文件。":highlightCancel?"已取消导出，回放仍保留。":"导出失败，回放仍保留。可重试或先保存分享卡。");
            }
            finally
            {
                try{writer?.Dispose();}catch(Exception){}composition?.Dispose();renderer?.Dispose();
                highlightWriter=null;highlightComposition=null;highlightExportRenderer=null;highlightPartial=null;
                if(!complete&&temp!=null&&File.Exists(temp))File.Delete(temp);highlightExporting=false;LockHighlightControls(false);RenderHighlight();
            }
            if(complete)SaveHighlightToAlbum(path);
        }
    }
}
