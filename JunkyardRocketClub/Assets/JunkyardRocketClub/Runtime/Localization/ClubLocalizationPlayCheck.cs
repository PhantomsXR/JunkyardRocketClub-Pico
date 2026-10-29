#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UIElements;
using Phase=UnityEngine.InputSystem.TouchPhase;
namespace JunkyardRocketClub
{
    public sealed class ClubLocalizationPlayCheck:MonoBehaviour
    {
        [Serializable] sealed class Results {public bool passed;public string failure;public List<string> checks=new List<string>(),errors=new List<string>();}
        Results result=new Results();HeightWorkshop club;WorkshopSession session;VisualElement root;ClubProgress original;
        string originalChoice,folder;bool hadChoice,mobile;Mouse mouse;Touchscreen touch;int pointer;
        InputSettings.BackgroundBehavior background;InputSettings.EditorInputBehaviorInPlayMode editorInput;readonly List<InputDevice> paused=new List<InputDevice>();bool inputChanged;
        public void Begin(){Application.logMessageReceived+=Log;StartCoroutine(Driver());}
        void Log(string text,string stack,LogType type){if(type==LogType.Error||type==LogType.Exception||type==LogType.Assert)result.errors.Add(text);}
        void Check(bool okay,string text){if(!okay)throw new InvalidOperationException(text);result.checks.Add(text);}
        IEnumerator Settle(int frames=6){club.UI.Refresh();for(int i=0;i<frames;i++)yield return null;yield return new WaitForEndOfFrame();}
        static bool Inside(Rect a,Rect b)=>a.xMin>=b.xMin-1&&a.xMax<=b.xMax+1&&a.yMin>=b.yMin-1&&a.yMax<=b.yMax+1;
        void Capture(string name){var image=ScreenCapture.CaptureScreenshotAsTexture();File.WriteAllBytes(folder+"/"+name+".png",image.EncodeToPNG());Destroy(image);}
        IEnumerator Tap(string name)
        {
            var element=root.Q(name);Check(element!=null&&HeightWorkshopUI.Visible(element)&&element.enabledInHierarchy,"Reachable control "+name);
            yield return TapElement(element,name);
        }
        IEnumerator TapElement(VisualElement element,string name)
        {
            element.GetFirstAncestorOfType<ScrollView>()?.ScrollTo(element);yield return Settle();
            var picked=root.panel.Pick(element.worldBound.center);Check(picked==element||element.Contains(picked)||picked!=null&&picked.Contains(element),"Native hit area "+name);
            var point=club.UI.ElementScreenPoint(element);pointer++;
            if(mobile){InputSystem.QueueStateEvent(touch,new TouchState{touchId=pointer,phase=Phase.Began,position=point,pressure=1});yield return null;yield return null;yield return null;InputSystem.QueueStateEvent(touch,new TouchState{touchId=pointer,phase=Phase.Ended,position=point});yield return null;yield return null;}
            else{InputSystem.QueueStateEvent(mouse,new MouseState{position=point});yield return null;InputSystem.QueueStateEvent(mouse,new MouseState{position=point,buttons=1});yield return null;yield return null;InputSystem.QueueStateEvent(mouse,new MouseState{position=point});}
            yield return Settle();
        }
        IEnumerator Driver()
        {
            yield return new WaitForSecondsRealtime(1);
            club=FindAnyObjectByType<HeightWorkshop>();session=club.session;root=club.UI.Document.rootVisualElement;mobile=club.UI.Touch;
            folder=Path.GetFullPath("../Design/LocalizationV28/"+(mobile?"Phone":"PC"));Directory.CreateDirectory(folder);
            original=session.progress;hadChoice=PlayerPrefs.HasKey(ClubLocale.PreferenceKey);originalChoice=ClubLocale.Preference;
            session.progress=new ClubProgress(Path.Combine(Application.temporaryCachePath,"locale-check-"+Guid.NewGuid().ToString("N")+".json"),true){data=JsonUtility.FromJson<ClubSave>(JsonUtility.ToJson(original.data))};
            session.progress.data.heightDesignName="空气 / Help 01";session.progress.data.tutorialSkipped=true;
            background=InputSystem.settings.backgroundBehavior;editorInput=InputSystem.settings.editorInputBehaviorInPlayMode;inputChanged=true;
            InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            if(mobile)touch=InputSystem.AddDevice<Touchscreen>("Locale validation touch");else mouse=InputSystem.AddDevice<Mouse>("Locale validation mouse");
            foreach(var device in InputSystem.devices.ToArray())if(device.enabled&&device!=touch&&device!=mouse){paused.Add(device);InputSystem.DisableDevice(device);}
            var stack=new Stack<IEnumerator>();stack.Push(Run());
            while(stack.Count>0)
            {
                bool more=false;object current=null;try{more=stack.Peek().MoveNext();if(more)current=stack.Peek().Current;}catch(Exception e){result.failure=e.ToString();break;}
                if(!more){stack.Pop();continue;}if(current is IEnumerator nested){stack.Push(nested);continue;}yield return current;
            }
            club.UI.CloseModal();session.progress=original;ClubLocale.Select(originalChoice,false);if(hadChoice)PlayerPrefs.SetString(ClubLocale.PreferenceKey,originalChoice);else PlayerPrefs.DeleteKey(ClubLocale.PreferenceKey);PlayerPrefs.Save();RestoreInput();
            Application.logMessageReceived-=Log;result.passed=result.failure==null&&result.errors.Count==0;File.WriteAllText(folder+"/validation.json",JsonUtility.ToJson(result,true));Debug.Log("LOCALIZATION CHECK passed="+result.passed+" checks="+result.checks.Count+" failure="+result.failure);UnityEditor.EditorApplication.isPlaying=false;
        }
        IEnumerator Run()
        {
            string design=JsonUtility.ToJson(session.CaptureDesign()),spec=JsonUtility.ToJson(session.Evaluate());
            string partData=Resources.Load<TextAsset>("HeightParts").text,rules=Resources.Load<TextAsset>("HeightCareerRules").text;
            Check(ClubLocale.ResolveSystem("ChineseTraditional")=="zh-Hant"&&ClubLocale.ResolveSystem("Portuguese")=="pt-BR"&&ClubLocale.ResolveSystem("Unknown")=="en","System language matching and English fallback");
            foreach(var code in ClubLocale.Codes)
            {
                ClubLocale.Select(code);yield return Settle();
                var table=JsonUtility.FromJson<ClubLocale.Table>(Resources.Load<TextAsset>("Localization/"+code).text);
                Check(table.entries.Length==1433&&table.entries.Select(e=>e.key).Distinct().Count()==1433&&table.entries.All(e=>!string.IsNullOrWhiteSpace(e.value)),code+" complete offline table with stable keys");
                Check(ClubLocale.Code==code&&ClubLocale.Preference==code,code+" selection persists");
                if(mobile&&!ClubLocale.IsCjk)Check(root.Q("category-menu").resolvedStyle.whiteSpace==WhiteSpace.NoWrap,code+" phone category stays a single line");
                var coins=root.Q<Label>("points");float coinWidth=coins.MeasureTextSize(coins.text,0,VisualElement.MeasureMode.Undefined,0,VisualElement.MeasureMode.Undefined).x;Check(coinWidth<=coins.contentRect.width+1,code+" coin balance has room for all digits ("+coinWidth+"/"+coins.contentRect.width+")");
                Check(ClubLocale.Translate(ClubLocale.Raw("空气 / Help 01"))=="空气 / Help 01",code+" authored names bypass translation");
                Check(root.Q<Label>("work-name").text=="空气 / Help 01",code+" rendered rocket name is preserved");
                string rich=ClubLocale.Translate("<b>空气</b>");Check(rich.StartsWith("<b>")&&rich.EndsWith("</b>"),code+" rich text markup is preserved");
                Check(ClubLocale.Get("起飞质量 {0} g",123.4f).Contains((123.4f).ToString(ClubLocale.Culture)),code+" measured value uses locale formatting");
                Check(ClubLocaleFonts.UI&&ClubLocaleFonts.TMP,code+" prewarmed UI and share/world fonts exist");
                var uiFont=ClubLocaleFonts.UI;var tmpFont=ClubLocaleFonts.TMP;var characters=string.Join("",table.entries.Select(e=>e.value)).Where(c=>!char.IsControl(c)&&!char.IsSurrogate(c)&&char.GetUnicodeCategory(c)!=System.Globalization.UnicodeCategory.Format).Distinct();
                Check(characters.All(c=>uiFont.HasCharacter(c,true)&&tmpFont.HasCharacter(c,true)),code+" all translated glyphs exist offline");Capture(code+"-workshop");
                foreach(var tile in root.Query<Button>(className:"part-tile").ToList())
                    Check(Inside(tile.Q<Label>(className:"tile-name").worldBound,tile.worldBound),code+" material label stays inside "+tile.name);
                yield return Tap("settings-open");Check(club.UI.ModalOpen&&root.Q<Label>("modal-title").text==ClubLocale.Translate("帮助与设置"),code+" settings title localized");
                yield return Tap("settings-tab-1");var picker=root.Q<DropdownField>("settings-language");Check(picker!=null&&picker.value==ClubLocale.NativeNames[Array.IndexOf(ClubLocale.Codes,code)],code+" language names remain recognizable in native script");
                picker.GetFirstAncestorOfType<ScrollView>().ScrollTo(picker);yield return Settle();Check(Inside(root.Q("modal-dialog").worldBound,root.Q("height-hud").worldBound),code+" settings fits safe area");Check(Inside(picker.worldBound,root.Q("modal-dialog").worldBound),code+" language control stays within settings");Capture(code+"-settings");
                if(code=="de")
                {picker.value="English";yield return Settle();Check(ClubLocale.Code=="en"&&root.Q<Label>("modal-title").text=="Help & settings","Dropdown changes the open settings immediately without restarting");}
                if(code=="en")
                {
                    yield return Tap("settings-language");Capture("language-menu");
                    var japanese=root.panel.visualTree.Query<TextElement>().ToList().FirstOrDefault(e=>e.text=="日本語"&&HeightWorkshopUI.Visible(e)&&e.worldBound.width>1);
                    Check(japanese!=null,"Native language menu exposes recognizable Japanese option");yield return TapElement(japanese,"language option 日本語");
                    Check(ClubLocale.Code=="ja","Native language menu selection switches to Japanese");ClubLocale.Select("en");yield return Settle();
                }
                yield return Tap("modal-close");
                Check(!club.UI.ModalOpen,code+" settings closes after native tap");
                // Exercise the actual TMP composition used by both card and video export.
                if(code=="en"||code=="ja"||code=="ko"||code=="ru")
                {
                    var photograph=new RenderTexture(Screen.width,Screen.height,24);photograph.Create();var view=session.rig.view;var target=view.targetTexture;
                    try{view.targetTexture=photograph;view.Render();}finally{view.targetTexture=target;}
                    using(var card=new HeightHighlightCard(600,800))
                    {
                        var report=new FlightReport{peak=123.4f,wasRecord=true,previousBestHeight=100,launchSpec=session.Evaluate()};
                        card.Render(photograph,report,"空气 / Help 01",true);
                        var composition=GameObject.Find("Highlight export composition");var labels=composition.GetComponentsInChildren<TMPro.TMP_Text>();
                        Check(labels.Any(t=>t.name=="Rocket name"&&t.text=="空气 / Help 01"),code+" exported card preserves custom title");
                        Check(labels.Any(t=>t.name=="Quiet signature"&&t.text==ClubLocale.Translate("破烂火箭社"))||labels.Any(t=>t.text==ClubLocale.Translate("破烂火箭社")),code+" exported signature is localized");
                        var saved=card.Read();File.WriteAllBytes(folder+"/"+code+"-share-card.png",saved.EncodeToPNG());Destroy(saved);
                        card.Render(photograph,report,"空气 / Help 01",false,phase:2);saved=card.Read();File.WriteAllBytes(folder+"/"+code+"-video-overlay.png",saved.EncodeToPNG());Destroy(saved);
                    }
                    photograph.Release();Destroy(photograph);yield return null;
                }
                if(code=="en"||code=="ja"||code=="ko"||code=="ru")
                {
                    yield return Tap("settings-open");yield return Tap("help-open");Check(root.Q<HeightWaterRocketLesson>()!=null,code+" science lesson remains interactive");yield return Settle();Capture(code+"-principles");yield return Tap("principles-back");yield return Tap("modal-close");
                    Check(!club.UI.ModalOpen,code+" returned help closes after native tap");
                }
                Check(JsonUtility.ToJson(session.CaptureDesign())==design&&JsonUtility.ToJson(session.Evaluate())==spec,code+" switching language preserves blueprint and physical specification");
            }
            Check(Resources.Load<TextAsset>("HeightParts").text==partData&&Resources.Load<TextAsset>("HeightCareerRules").text==rules,"Leaderboard material and rules inputs are unchanged");
        }
        void RestoreInput()
        {
            if(!inputChanged)return;inputChanged=false;if(touch!=null&&touch.added)InputSystem.RemoveDevice(touch);if(mouse!=null&&mouse.added)InputSystem.RemoveDevice(mouse);foreach(var device in paused)if(device.added)InputSystem.EnableDevice(device);InputSystem.settings.backgroundBehavior=background;InputSystem.settings.editorInputBehaviorInPlayMode=editorInput;
        }
        void OnDestroy(){RestoreInput();Application.logMessageReceived-=Log;}
    }
}
#endif
