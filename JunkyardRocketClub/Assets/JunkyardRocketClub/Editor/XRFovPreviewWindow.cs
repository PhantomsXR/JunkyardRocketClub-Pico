#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace JunkyardRocketClub.Editor
{
    // Editor-only observer camera. The tracked camera and headset projection are never written.
    public sealed class XRFovPreviewWindow:EditorWindow
    {
        const string Key="JRC.XR.FOVPreview.";
        float horizontal=90,vertical=70;bool live=true;Camera observer;RenderTexture target;double next;
        public float Horizontal=>horizontal;public float Vertical=>vertical;
        public static float AspectFor(float h,float v)=>Mathf.Tan(h*Mathf.Deg2Rad*.5f)/Mathf.Tan(v*Mathf.Deg2Rad*.5f);
        [MenuItem("Junkyard Rocket Club/XR 自由交互/FOV 可视范围模拟",false,2)]
        public static XRFovPreviewWindow Open(){var window=GetWindow<XRFovPreviewWindow>("XR FOV 模拟");window.minSize=new Vector2(420,360);return window;}
        void OnEnable(){horizontal=EditorPrefs.GetFloat(Key+"H",90);vertical=EditorPrefs.GetFloat(Key+"V",70);EditorApplication.update+=Tick;}
        void OnDisable(){EditorApplication.update-=Tick;Release();}
        void Tick(){if(live&&EditorApplication.timeSinceStartup>=next){next=EditorApplication.timeSinceStartup+1d/15;Repaint();}}
        void Release()
        {if(observer)DestroyImmediate(observer.gameObject);if(target){target.Release();DestroyImmediate(target);}observer=null;target=null;}
        public void SetAngles(float h,float v)
        {if(!float.IsFinite(h)||!float.IsFinite(v))return;horizontal=Mathf.Clamp(h,10,160);vertical=Mathf.Clamp(v,10,160);EditorPrefs.SetFloat(Key+"H",horizontal);EditorPrefs.SetFloat(Key+"V",vertical);Repaint();}
        void OnGUI()
        {
            EditorGUILayout.LabelField("水平 / 垂直视野",EditorStyles.boldLabel);
            EditorGUI.BeginChangeCheck();float h=EditorGUILayout.FloatField("水平 FOV（°）",horizontal),v=EditorGUILayout.FloatField("垂直 FOV（°）",vertical);
            if(EditorGUI.EndChangeCheck())SetAngles(h,v);
            using(new EditorGUILayout.HorizontalScope())
            {if(GUILayout.Button("窄视野 45 × 30"))SetAngles(45,30);if(GUILayout.Button("宽视野 100 × 90"))SetAngles(100,90);live=GUILayout.Toggle(live,"实时预览",GUILayout.Width(90));}
            EditorGUILayout.HelpBox("跟随当前 XR 相机的位置与朝向，以独立预览模拟视野。此工具仅在 Editor 中运行。",MessageType.None);
            var source=Camera.main;
            if(!source){EditorGUILayout.HelpBox("启动 XR 自由交互后显示预览。",MessageType.Info);return;}
            float aspect=AspectFor(horizontal,vertical);var space=GUILayoutUtility.GetRect(1,10000,1,10000,GUILayout.ExpandWidth(true),GUILayout.ExpandHeight(true));
            var rect=space;if(rect.width/Mathf.Max(1,rect.height)>aspect){rect.width=rect.height*aspect;rect.x+=(space.width-rect.width)*.5f;}else{rect.height=rect.width/aspect;rect.y+=(space.height-rect.height)*.5f;}
            if(Event.current.type==EventType.Repaint)
            {
                Render(source,aspect);EditorGUI.DrawRect(space,new Color(.035f,.04f,.045f));if(target)GUI.DrawTexture(rect,target,ScaleMode.StretchToFill,false);
                Handles.BeginGUI();Handles.color=new Color(1,1,1,.65f);Handles.DrawAAPolyLine(1,new Vector3(rect.xMin,rect.yMin),new Vector3(rect.xMax,rect.yMin),new Vector3(rect.xMax,rect.yMax),new Vector3(rect.xMin,rect.yMax),new Vector3(rect.xMin,rect.yMin));Handles.EndGUI();
                GUI.Label(new Rect(rect.x+8,rect.y+6,220,24),$"H {horizontal:F1}°  ×  V {vertical:F1}°",EditorStyles.whiteLabel);
            }
        }
        public Matrix4x4 PreviewProjection=>observer?observer.projectionMatrix:Matrix4x4.identity;
        public RenderTexture PreviewFor(Camera source){Render(source,AspectFor(horizontal,vertical));return target;}
        void Render(Camera source,float aspect)
        {
            int width=aspect>=1?1400:Mathf.Max(16,Mathf.RoundToInt(1400*aspect));int height=aspect>=1?Mathf.Max(16,Mathf.RoundToInt(1400/aspect)):1400;
            if(target&&(target.width!=width||target.height!=height)){target.Release();DestroyImmediate(target);target=null;}
            if(!target){target=new RenderTexture(width,height,24){hideFlags=HideFlags.HideAndDontSave,antiAliasing=2};target.Create();}
            if(!observer){var go=new GameObject("Editor-only FOV observer"){hideFlags=HideFlags.HideAndDontSave};observer=go.AddComponent<Camera>();observer.enabled=false;}
            observer.CopyFrom(source);observer.enabled=false;observer.stereoTargetEye=StereoTargetEyeMask.None;observer.targetTexture=target;
            observer.transform.SetPositionAndRotation(source.transform.position,source.transform.rotation);observer.fieldOfView=vertical;observer.aspect=aspect;
            observer.projectionMatrix=Matrix4x4.Perspective(vertical,aspect,source.nearClipPlane,source.farClipPlane);
            var data=observer.GetUniversalAdditionalCameraData();data.allowXRRendering=false;data.renderPostProcessing=false;observer.Render();
        }
    }
}
#endif
