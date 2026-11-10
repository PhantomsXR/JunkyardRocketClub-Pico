using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using TMPro;
using UnityEngine;
using UnityEngine.UIElements;
namespace JunkyardRocketClub
{
    public static class ClubLocaleView
    {
        sealed class Binding {public Binding(){}public string source,rendered;public int generation=-1;}
        static ConditionalWeakTable<object,Binding> bindings=new ConditionalWeakTable<object,Binding>();
        static ConditionalWeakTable<VisualElement,Binding> tooltips=new ConditionalWeakTable<VisualElement,Binding>();
        static readonly List<WeakReference<TMP_Text>> worldTexts=new List<WeakReference<TMP_Text>>();
        static bool listening;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset(){bindings=new ConditionalWeakTable<object,Binding>();tooltips=new ConditionalWeakTable<VisualElement,Binding>();worldTexts.Clear();listening=false;}
        static void Listen(){if(listening)return;ClubLocale.Changed+=RefreshWorld;listening=true;}
        static Binding Update(object element,string source)
        {Listen();var b=bindings.GetOrCreateValue(element);source=source??"";if(b.generation==ClubLocale.Generation&&b.source==source)return b;b.source=source;b.rendered=ClubLocale.Translate(b.source);b.generation=ClubLocale.Generation;return b;}
        public static void Set(TextElement element,string source)
        {if(element==null)return;var b=Update(element,source);if(element.text!=b.rendered)element.text=b.rendered;}
        public static void Set(TMP_Text element,string source)
        {
            if(!element)return;bool fresh=!bindings.TryGetValue(element,out _);var b=Update(element,source);element.text=b.rendered;
            if(fresh)worldTexts.Add(new WeakReference<TMP_Text>(element));
            // Export cards own their dynamic font/material. World labels use the locale atlas.
            if(!element.transform.root.name.Contains("Highlight export")){var font=ClubLocaleFonts.TMP;if(font&&element.font!=font)element.font=font;}
        }
        public static void Set(UnityEngine.UI.Text element,string source){if(element)element.text=ClubLocale.Translate(source);}
        static bool Editable(TextElement element)
        {
            if(element.ClassListContains("unity-base-field__label"))return false;
            for(var at=element.parent;at!=null;at=at.parent)if(at is TextField||at.ClassListContains("locale-native")||at.ClassListContains("locale-authored"))return true;
            return false;
        }
        public static void ApplyTree(VisualElement root)
        {
            if(root==null)return;Listen();var font=ClubLocaleFonts.UI;if(font)root.style.unityFontDefinition=FontDefinition.FromSDFFont(font);
            // Runtime dropdowns are panel siblings, so document styles do not reach them.
            // Keep the language/name menus in the same paper palette and scrollbar skin.
            if(root.panel!=null)foreach(var menu in root.panel.visualTree.Query<VisualElement>(className:GenericDropdownMenu.ussClassName).ToList())
            {
                if(!menu.ClassListContains("club-locale-menu"))
                {
                    menu.AddToClassList("club-locale-menu");menu.styleSheets.Add(Resources.Load<StyleSheet>("LocaleStyles"));
                    WorkshopControlSkin.Apply(menu,root.Q("height-hud")?.ClassListContains("touch")==true);
                }
                if(font)menu.style.unityFontDefinition=FontDefinition.FromSDFFont(font);
            }
            root.EnableInClassList("locale-latin",!ClubLocale.IsCjk);
            foreach(var text in root.Query<TextElement>().ToList())
            {
                if(Editable(text))continue;
                if(!bindings.TryGetValue(text,out var b)){Set(text,text.text);continue;}
                if(text.text!=b.rendered)Set(text,text.text);
                else if(b.generation!=ClubLocale.Generation)Set(text,b.source);
            }
            foreach(var element in root.Query<VisualElement>().ToList())
            {
                if(string.IsNullOrEmpty(element.tooltip))continue;
                // Work titles are authored player text, including the hover caption.
                if(bindings.TryGetValue(element,out var label)&&label.source.Contains('\uE000'))continue;
                var tip=tooltips.GetOrCreateValue(element);
                if(element.tooltip!=tip.rendered)tip.source=element.tooltip;
                if(tip.generation==ClubLocale.Generation&&element.tooltip==tip.rendered)continue;
                tip.rendered=ClubLocale.Translate(tip.source);tip.generation=ClubLocale.Generation;element.tooltip=tip.rendered;
            }
        }
        public static string SourceText(TMP_Text text)=>text&&bindings.TryGetValue(text,out var b)?b.source:text?text.text:null;
        static void RefreshWorld()
        {
            for(int i=worldTexts.Count-1;i>=0;i--)
            {
                if(!worldTexts[i].TryGetTarget(out var label)||!label){worldTexts.RemoveAt(i);continue;}
                if(bindings.TryGetValue(label,out var b))Set(label,b.source);
            }
        }
    }
    public static class ClubLocaleFonts
    {
        public static string Group=>ClubLocale.Code=="zh-Hans"?"zh-Hans":ClubLocale.Code=="zh-Hant"?"zh-Hant":ClubLocale.Code=="ja"?"ja":ClubLocale.Code=="ko"?"ko":"latin";
        static string loadedGroup;static UnityEngine.TextCore.Text.FontAsset ui;static TMP_FontAsset tmp;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset(){loadedGroup=null;ui=null;tmp=null;}
        static void Load(){var group=Group;if(group==loadedGroup)return;ui=Resources.Load<UnityEngine.TextCore.Text.FontAsset>("Localization/Fonts/"+group+"-UI");tmp=Resources.Load<TMP_FontAsset>("Localization/Fonts/"+group+"-TMP");loadedGroup=group;}
        public static UnityEngine.TextCore.Text.FontAsset UI {get{Load();return ui;}}
        public static TMP_FontAsset TMP {get{Load();return tmp;}}
    }
}
