#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UIElements;

namespace JunkyardRocketClub
{
    public sealed class HeightSafeAreaValidation:MonoBehaviour
    {
        [Serializable] sealed class Report {public int passed,failed,width,height;public List<string> checks=new List<string>();}
        Report report=new Report();HeightWorkshop club;string folder;
        public void Begin()=>StartCoroutine(Run());
        void Check(bool okay,string message){if(okay)report.passed++;else report.failed++;report.checks.Add((okay?"PASS ":"FAIL ")+message);}
        static bool Near(Rect a,Rect b)=>Mathf.Abs(a.xMin-b.xMin)<.75f&&Mathf.Abs(a.xMax-b.xMax)<.75f&&Mathf.Abs(a.yMin-b.yMin)<.75f&&Mathf.Abs(a.yMax-b.yMax)<.75f;
        static bool Inside(Rect inner,Rect outer)=>inner.xMin>=outer.xMin-.75f&&inner.xMax<=outer.xMax+.75f&&inner.yMin>=outer.yMin-.75f&&inner.yMax<=outer.yMax+.75f;
        IEnumerator Run()
        {
            for(int i=0;i<300;i++){club=FindFirstObjectByType<HeightWorkshop>();if(club&&club.UI&&club.session?.progress!=null)break;yield return null;}
            if(!club||!club.UI)yield break;
            // Screen reports the pre-play editor window until the first Game View renders.
            yield return new WaitForSecondsRealtime(.6f);yield return new WaitForEndOfFrame();
            var ui=club.UI;var root=ui.Document.rootVisualElement;var hud=root.Q("height-hud");float original=club.session.progress.data.uiScale;
            folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/AndroidPresentationFix/"+(ui.Touch?"Mobile":"PC")));Directory.CreateDirectory(folder);
            report.width=Screen.width;report.height=Screen.height;
            var safeAreas=new[]{new Rect(0,0,Screen.width,Screen.height),new Rect(Screen.width*.05f,Screen.height*.025f,Screen.width*.93f,Screen.height*.975f),new Rect(Screen.width*.02f,Screen.height*.025f,Screen.width*.93f,Screen.height*.975f),new Rect(Screen.width*.04f,Screen.height*.03f,Screen.width*.92f,Screen.height*.94f)};
            try
            {
                for(int i=0;i<safeAreas.Length;i++)foreach(float scale in new[]{1f,1.25f,1.5f})
                {
                    ui.EditorSafeArea=safeAreas[i];club.session.progress.data.uiScale=scale;ui.Refresh();
                    for(int f=0;f<8;f++)yield return null;ui.Refresh();yield return new WaitForEndOfFrame();
                    string label=$"safe{i} scale{scale}";
                    Check(Near(hud.worldBound,new Rect(root.worldBound.x+safeAreas[i].xMin/Screen.width*root.resolvedStyle.width,root.worldBound.y+(Screen.height-safeAreas[i].yMax)/Screen.height*root.resolvedStyle.height,safeAreas[i].width/Screen.width*root.resolvedStyle.width,safeAreas[i].height/Screen.height*root.resolvedStyle.height)),label+" control HUD matches safe area");
                    foreach(var mask in new[]{"scene-shade","camera-fade"})Check(Near(root.Q(mask).worldBound,root.worldBound),label+" full viewport "+mask);
                    foreach(var name in new[]{"primary","settings-open","collection-open"})Check(Inside(root.Q(name).worldBound,hud.worldBound),label+" safe control "+name);
                    ui.Information("安全区检查","遮罩覆盖整个屏幕，弹窗和按钮避让摄像头区域。");
                    for(int f=0;f<8;f++)yield return null;yield return new WaitForEndOfFrame();
                    Check(Near(root.Q("modal-layer").worldBound,root.worldBound),label+" full viewport modal-layer");
                    Check(Inside(root.Q("modal-dialog").worldBound,hud.worldBound),label+" modal contents avoid cutout");
                    if(scale==1&&i>0){var image=ScreenCapture.CaptureScreenshotAsTexture();File.WriteAllBytes(Path.Combine(folder,$"notch-{i}.png"),image.EncodeToPNG());Destroy(image);}
                    ui.CloseModal();
                }
            }
            finally
            {
                ui.EditorSafeArea=null;club.session.progress.data.uiScale=original;ui.CloseModal();ui.Refresh();
                File.WriteAllText(Path.Combine(folder,"safe-area.json"),JsonUtility.ToJson(report,true));
                Debug.Log($"Safe area validation: {report.passed} passed, {report.failed} failed");
                UnityEditor.EditorApplication.isPlaying=false;
            }
        }
    }
}
#endif
