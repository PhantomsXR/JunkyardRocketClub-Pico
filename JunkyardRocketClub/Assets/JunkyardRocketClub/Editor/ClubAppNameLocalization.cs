#if UNITY_EDITOR
using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Callbacks;
#if UNITY_IOS
using UnityEditor.iOS.Xcode;
#endif

namespace JunkyardRocketClub.Editor
{
    // Launcher names use the OS locale, independently of the in-game language.
    public sealed class ClubAppNameLocalization
#if UNITY_ANDROID
        :UnityEditor.Android.IPostGenerateGradleAndroidProject
#endif
    {
        public const string EnglishName="JRC";
        const string AndroidNamespace="http://schemas.android.com/apk/res/android";
        static readonly Encoding Utf8=new UTF8Encoding(false);
        public int callbackOrder=>200;

        internal static string DisplayName(bool observer,string language)
        {
            if(!language.StartsWith("zh",StringComparison.Ordinal))return EnglishName;
            string name=language=="zh-Hant"?"破爛火箭社":"破烂火箭社";
            return observer?name+(language=="zh-Hant"?"·觀看端":"·观看端"):name;
        }

#if UNITY_ANDROID
        public void OnPostGenerateGradleAndroidProject(string path)
        {
            string launcher=Path.GetFullPath(Path.Combine(path,"..","launcher"));
            ConfigureAndroid(launcher,PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android).EndsWith(".observer",StringComparison.Ordinal));
        }
#endif
        internal static void ConfigureAndroid(string launcher,bool observer)
        {
            string manifest=Path.Combine(launcher,"src/main/AndroidManifest.xml");
            var doc=new XmlDocument();doc.Load(manifest);
            var application=doc.SelectSingleNode("/manifest/application") as XmlElement;
            if(application==null)throw new BuildFailedException("Launcher application manifest is missing");
            application.SetAttribute("label",AndroidNamespace,"@string/jrc_app_name");doc.Save(manifest);
            foreach(var locale in new[]{("values","en"),("values-en","en"),("values-zh","zh-Hans"),("values-b+zh+Hans","zh-Hans"),("values-b+zh+Hant","zh-Hant")})
            {
                string directory=Path.Combine(launcher,"src/main/res",locale.Item1);Directory.CreateDirectory(directory);
                var resources=new XmlDocument();resources.AppendChild(resources.CreateXmlDeclaration("1.0","utf-8",null));
                var root=resources.CreateElement("resources");resources.AppendChild(root);
                var value=resources.CreateElement("string");value.SetAttribute("name","jrc_app_name");value.InnerText=DisplayName(observer,locale.Item2);root.AppendChild(value);
                resources.Save(Path.Combine(directory,"jrc_app_name.xml"));
            }
        }

#if UNITY_IOS
        [PostProcessBuild(200)]public static void OnAppleBuild(BuildTarget target,string path)
        {
            if(target!=BuildTarget.iOS)return;
            ConfigureIos(path,PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.iOS).EndsWith(".observer",StringComparison.Ordinal));
        }
        internal static void ConfigureIos(string path,bool observer)
        {
            string info=Path.Combine(path,"Info.plist");var plist=new PlistDocument();plist.ReadFromFile(info);
            plist.root.SetString("CFBundleDisplayName",EnglishName);plist.root.SetString("CFBundleName",EnglishName);
            plist.root.SetString("CFBundleDevelopmentRegion","en");
            var languages=plist.root.values.TryGetValue("CFBundleLocalizations",out var existing)?existing.AsArray():plist.root.CreateArray("CFBundleLocalizations");
            string projectPath=PBXProject.GetPBXProjectPath(path);var project=new PBXProject();project.ReadFromFile(projectPath);
            project.SetDevelopmentRegion("en");string target=project.GetUnityMainTargetGuid();
            foreach(string language in new[]{"en","zh-Hans","zh-Hant"})
            {
                if(!languages.values.Exists(v=>v.AsString()==language))languages.AddString(language);
                string relative=language+".lproj";string directory=Path.Combine(path,relative);Directory.CreateDirectory(directory);
                string file=Path.Combine(directory,"InfoPlist.strings");string content=File.Exists(file)?File.ReadAllText(file):"";
                string name=DisplayName(observer,language);
                content=SetStringsEntry(content,"CFBundleDisplayName",name);content=SetStringsEntry(content,"CFBundleName",name);File.WriteAllText(file,content,Utf8);
                string regions=Regex.Match(project.WriteToString(),@"knownRegions\s*=\s*\(([^)]*)\)").Groups[1].Value;
                if(!Regex.IsMatch(regions,@"(?:^|,)\s*""?"+Regex.Escape(language)+@"""?\s*(?:,|$)"))project.AddKnownRegion(language);
                // Copy each locale directory into the app bundle's root. Folder
                // references retain .lproj structure and existing permission text.
                string guid=project.FindFileGuidByProjectPath(relative);
                if(string.IsNullOrEmpty(guid))guid=project.AddFolderReference(relative,relative,PBXSourceTree.Source);
                project.AddFileToBuild(target,guid);
            }
            plist.WriteToFile(info);project.WriteToFile(projectPath);
        }
#endif
        static string SetStringsEntry(string content,string key,string value)
        {
            string line="\""+key+"\" = \""+value.Replace("\\","\\\\").Replace("\"","\\\"")+"\";";
            var pattern=new Regex(@"(?m)^\s*""?"+Regex.Escape(key)+@"""?\s*=\s*""(?:\\.|[^""\\])*""\s*;");
            return pattern.IsMatch(content)?pattern.Replace(content,_=>line):content.TrimEnd()+"\n"+line+"\n";
        }
    }
}
#endif
