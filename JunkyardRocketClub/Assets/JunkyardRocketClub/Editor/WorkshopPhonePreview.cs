using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;
namespace JunkyardRocketClub.Editor
{
    public static class WorkshopPhonePreview
    {
        [MenuItem("Junkyard Rocket Club/Mobile/Preview Size/iPhone 16 by 9")]
        public static void Compact()=>SetSize(1334,750);
        [MenuItem("Junkyard Rocket Club/Mobile/Preview Size/iPhone Wide")]
        public static void IPhone()=>SetSize(2532,1170);
        [MenuItem("Junkyard Rocket Club/Mobile/Preview Size/Android Wide")]
        public static void Android()=>SetSize(2400,1080);
        [MenuItem("Junkyard Rocket Club/Mobile/Preview Size/iPhone Duo Outer (simulated 3x)")]
        public static void DuoOuter()=>Duo(2034,1398);
        [MenuItem("Junkyard Rocket Club/Mobile/Preview Size/iPhone Duo Inner (simulated 3x)")]
        public static void DuoInner()=>Duo(2670,1878);
        [MenuItem("Junkyard Rocket Club/Mobile/Preview Size/iPhone Duo Split View (simulated 3x)")]
        public static void DuoSplit()=>Duo(1335,1878);
        static void Duo(int width,int height){SetSize(width,height);EditorPrefs.SetBool(WorkshopPlatform.PreviewKey,true);EditorPrefs.SetFloat("JRC.iPhonePreview.PointScale",3);}
        public static void SetSize(int width,int height)
        {
            EditorPrefs.SetFloat("JRC.iPhonePreview.PointScale",0);
            var assembly=typeof(EditorWindow).Assembly;var sizesType=assembly.GetType("UnityEditor.GameViewSizes");
            var singleton=typeof(ScriptableSingleton<>).MakeGenericType(sizesType).GetProperty("instance",BindingFlags.Public|BindingFlags.Static|BindingFlags.FlattenHierarchy).GetValue(null);
            var groupType=assembly.GetType("UnityEditor.GameViewSizeGroupType");
            var group=sizesType.GetMethod("GetGroup").Invoke(singleton,new[]{Enum.Parse(groupType,EditorUserBuildSettings.activeBuildTarget==BuildTarget.Android?"Android":EditorUserBuildSettings.activeBuildTarget==BuildTarget.iOS?"iOS":"Standalone")});
            var sizeType=assembly.GetType("UnityEditor.GameViewSize");var enumType=assembly.GetType("UnityEditor.GameViewSizeType");
            string label="JRC Phone "+width+"x"+height;int total=(int)group.GetType().GetMethod("GetTotalCount").Invoke(group,null),index=-1;
            for(int i=0;i<total;i++){var item=group.GetType().GetMethod("GetGameViewSize").Invoke(group,new object[]{i});if((string)sizeType.GetProperty("baseText").GetValue(item)==label){index=i;break;}}
            if(index<0)
            {
                var size=Activator.CreateInstance(sizeType,new[]{Enum.Parse(enumType,"FixedResolution"),(object)width,height,label});
                group.GetType().GetMethod("AddCustomSize").Invoke(group,new[]{size});index=(int)group.GetType().GetMethod("GetTotalCount").Invoke(group,null)-1;
            }
            var viewType=assembly.GetType("UnityEditor.GameView");var window=EditorWindow.GetWindow(viewType);viewType.GetProperty("selectedSizeIndex",BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance).SetValue(window,index);window.Focus();window.Repaint();
        }
    }
}
