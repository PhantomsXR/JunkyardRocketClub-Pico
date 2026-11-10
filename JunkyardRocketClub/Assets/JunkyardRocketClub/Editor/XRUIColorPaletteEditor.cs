#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;

namespace JunkyardRocketClub.Editor
{
    public static class XRUIColorPaletteAssets
    {
        public const string Folder="Assets/JunkyardRocketClub/Resources/XRUI";
        public const string LibraryPath=Folder+"/PaletteLibrary.asset";
        public static XRUIColorPaletteLibrary Ensure()
        {
            CreateFolder(Folder+"/Palettes");
            var library=AssetDatabase.LoadAssetAtPath<XRUIColorPaletteLibrary>(LibraryPath);
            if(library)return library; // Never overwrite an artist's existing choices.
            var candidates=new XRUIColorPalette[6];
            for(int i=0;i<candidates.Length;i++)
            {
                string[] names={"VST-SmokedGlass","VST-Pearl","VST-SeaGreen","OST-Cyan","OST-Amber","OST-CoolWhite"};
                string path=Folder+"/Palettes/"+names[i]+".asset";
                var palette=AssetDatabase.LoadAssetAtPath<XRUIColorPalette>(path);
                if(!palette){palette=ScriptableObject.CreateInstance<XRUIColorPalette>();Configure(palette,i);AssetDatabase.CreateAsset(palette,path);}
                candidates[i]=palette;
            }
            library=ScriptableObject.CreateInstance<XRUIColorPaletteLibrary>();library.candidates=candidates;library.activePalette=candidates[0];
            AssetDatabase.CreateAsset(library,LibraryPath);AssetDatabase.SaveAssets();return library;
        }
        static void CreateFolder(string path)
        {
            string[] pieces=path.Split('/');string current=pieces[0];
            for(int i=1;i<pieces.Length;i++){string next=current+"/"+pieces[i];if(!AssetDatabase.IsValidFolder(next))AssetDatabase.CreateFolder(current,pieces[i]);current=next;}
        }
        static XRUIColorSet Copy(XRUIColorSet source)=>JsonUtility.FromJson<XRUIColorSet>(JsonUtility.ToJson(source));
        static void Configure(XRUIColorPalette palette,int index)
        {
            if(index==0){palette.displayName="VST · Smoked Glass / 烟灰玻璃";palette.notes="当前已确认的 VST 视觉基线。修改资产可实时更新所有 XR UI。";return;}
            if(index==1)
            {
                palette.displayName="VST · Pearl / 珍珠白";palette.notes="浅色 VST 候选；深色文字依赖明亮底板，不作为 OST 主题。";
                var n=palette.normal;n.surface=new Color(.78f,.82f,.87f,.96f);n.control=new Color(.64f,.70f,.78f,.72f);n.dock=new Color(.68f,.74f,.82f,.42f);
                n.text=n.icon=n.caret=new Color(.075f,.10f,.15f);n.secondaryText=new Color(.20f,.25f,.33f);n.input=new Color(.91f,.94f,.97f);
                n.selected=new Color(.10f,.29f,.40f);n.selectedText=Color.white;n.track=new Color(.36f,.44f,.54f);n.progress=new Color(.10f,.35f,.47f);n.eventMarker=n.progress;
                n.chartGrid=new Color(.20f,.30f,.40f,.35f);n.chartCurrent=new Color(.08f,.35f,.48f);n.chartPrevious=new Color(.49f,.31f,.17f);return;
            }
            if(index==2)
            {
                palette.displayName="VST · Sea Green / 海松绿";palette.notes="与湖岸场景协调的低饱和绿，保持暖色主操作。";
                var n=palette.normal;n.surface=new Color(.10f,.20f,.19f,.94f);n.control=new Color(.17f,.31f,.28f,.65f);n.dock=new Color(.13f,.27f,.24f,.40f);n.input=n.control;
                n.selected=new Color(.72f,.89f,.78f);n.selectedText=new Color(.035f,.13f,.105f);n.secondaryText=new Color(.73f,.85f,.79f);
                n.thumb=n.progress=n.eventMarker=new Color(.73f,.94f,.84f);n.track=new Color(.27f,.47f,.40f);n.chartCurrent=new Color(.52f,.96f,.77f);
                palette.hoverColor=new Color(.63f,1,.81f);return;
            }
            palette.opticalSeeThrough=true;palette.solidSurfaces=true;palette.pressDimming=0;
            palette.notes="OST 起测候选：以发光颜色、清楚形态及正向高亮表达状态。Alpha=1 仍不能遮挡真实背景；颜色与亮度需佩戴验证。";
            var colors=palette.normal;
            colors.surface=new Color(.025f,.18f,.29f,1);colors.control=new Color(.035f,.28f,.40f,1);colors.dock=new Color(.025f,.20f,.32f,1);colors.input=new Color(.035f,.24f,.35f,1);
            colors.text=colors.actionText=colors.selectedText=colors.caret=Color.white;colors.secondaryText=new Color(.72f,.93f,1);colors.icon=new Color(.75f,.98f,1);
            colors.selected=new Color(.04f,.52f,.73f,1);colors.action=new Color(.95f,.33f,.045f,1);colors.track=new Color(.04f,.40f,.55f,1);
            colors.thumb=colors.progress=colors.eventMarker=new Color(.45f,1,1,1);colors.textSelection=new Color(.10f,.60f,.80f,.6f);
            colors.chartGrid=new Color(.20f,.60f,.75f,.65f);colors.chartCurrent=new Color(.35f,1,1);colors.chartPrevious=new Color(1,.75f,.28f);
            palette.rimColor=new Color(.32f,.94f,1);palette.hoverColor=new Color(.45f,1,1);palette.contactColor=Color.white;
            palette.sheenColor=new Color(.40f,.80f,1);palette.rimStrength=.55f;palette.hoverStrength=.25f;palette.contactStrength=.25f;palette.gradientStrength=.02f;palette.sheenStrength=.015f;palette.disabledAlpha=.85f;
            if(index==3)palette.displayName="OST · Cyan / 青蓝发光";
            if(index==4)
            {
                palette.displayName="OST · Amber / 琥珀发光";
                colors.surface=new Color(.26f,.13f,.025f,1);colors.control=new Color(.43f,.23f,.035f,1);colors.dock=colors.input=colors.surface;
                colors.selected=new Color(.65f,.39f,.045f,1);colors.secondaryText=new Color(1,.91f,.66f);colors.icon=new Color(1,.94f,.74f);
                colors.thumb=colors.progress=colors.eventMarker=new Color(1,.88f,.40f);colors.track=new Color(.49f,.29f,.05f);
                palette.rimColor=palette.hoverColor=new Color(1,.79f,.30f);palette.sheenColor=new Color(1,.68f,.20f);
            }
            if(index==5)
            {
                palette.displayName="OST · Cool White / 冷白发光";
                colors.surface=new Color(.15f,.21f,.31f,1);colors.control=new Color(.27f,.36f,.49f,1);colors.dock=colors.input=colors.surface;
                colors.selected=new Color(.39f,.52f,.69f,1);colors.secondaryText=new Color(.86f,.94f,1);colors.icon=colors.thumb=colors.progress=colors.eventMarker=new Color(.90f,.98f,1);
                palette.rimColor=palette.hoverColor=new Color(.82f,.94f,1);palette.sheenColor=new Color(.75f,.89f,1);
            }
            palette.highContrast=Copy(colors);palette.highContrast.surface=Color.Lerp(colors.surface,colors.control,.65f);palette.highContrast.control=Color.Lerp(colors.control,colors.selected,.4f);
            palette.highContrast.secondaryText=Color.white;
        }
        [MenuItem("Junkyard Rocket Club/XR Hologram/UI palettes/Open palette library")]
        public static void OpenLibrary(){Selection.activeObject=Ensure();EditorGUIUtility.PingObject(Selection.activeObject);}
    }

    [CustomEditor(typeof(XRUIColorPaletteLibrary))]
    public sealed class XRUIColorPaletteLibraryEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            var library=(XRUIColorPaletteLibrary)target;
            EditorGUILayout.HelpBox("在这里选择候选配色。Play 中切换或修改资产会实时更新，停止 Play 后资产修改仍保留。",MessageType.Info);
            if(library.candidates!=null&&library.candidates.Length>0)
            {
                string[] names=Array.ConvertAll(library.candidates,p=>p?p.displayName:"(Missing palette)");int current=Array.IndexOf(library.candidates,library.Active);
                EditorGUI.BeginChangeCheck();int choice=EditorGUILayout.Popup("当前候选 / Active",current,names);
                if(EditorGUI.EndChangeCheck()&&choice>=0&&library.candidates[choice]){Undo.RecordObject(library,"Switch XR UI palette");library.SetActive(library.candidates[choice]);EditorUtility.SetDirty(library);}
            }
            DrawDefaultInspector();
            if(library.Active)
            {
                XRUIColorPaletteEditor.Preview(library.Active);
                if(GUILayout.Button("编辑当前配色 / Edit active palette"))Selection.activeObject=library.Active;
                if(GUILayout.Button("复制为新候选 / Duplicate as candidate"))
                {
                    string source=AssetDatabase.GetAssetPath(library.Active),path=AssetDatabase.GenerateUniqueAssetPath(source.Replace(".asset","-Copy.asset"));
                    if(AssetDatabase.CopyAsset(source,path))
                    {
                        var palette=AssetDatabase.LoadAssetAtPath<XRUIColorPalette>(path);palette.displayName+=" · Copy";
                        Undo.RecordObject(library,"Add XR UI palette");ArrayUtility.Add(ref library.candidates,palette);library.SetActive(palette);
                        EditorUtility.SetDirty(palette);EditorUtility.SetDirty(library);AssetDatabase.SaveAssets();Selection.activeObject=palette;
                    }
                }
            }
        }
    }
    [CustomEditor(typeof(XRUIColorPalette))]
    public sealed class XRUIColorPaletteEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            var palette=(XRUIColorPalette)target;Preview(palette);
            if(palette.opticalSeeThrough)EditorGUILayout.HelpBox("OST 候选未经过真机光学验证。黑色不能遮挡现实背景；编辑器色块只展示 RGB 关系。",MessageType.Info);
            DrawDefaultInspector();
            if(GUILayout.Button("返回配色库 / Open library"))XRUIColorPaletteAssets.OpenLibrary();
        }
        public static void Preview(XRUIColorPalette palette)
        {
            var set=palette.normal;if(set==null)return;
            var rect=EditorGUILayout.GetControlRect(false,64);float width=rect.width/5;
            Color[] colors={set.surface,set.control,set.action,set.selected,set.text};string[] labels={"底板","控件","主操作","选中","文字"};
            for(int i=0;i<5;i++){var cell=new Rect(rect.x+i*width,rect.y,width-4,34);EditorGUI.DrawRect(cell,colors[i]);EditorGUI.LabelField(new Rect(cell.x,cell.y+36,width,20),labels[i]);}
        }
    }
}
#endif
