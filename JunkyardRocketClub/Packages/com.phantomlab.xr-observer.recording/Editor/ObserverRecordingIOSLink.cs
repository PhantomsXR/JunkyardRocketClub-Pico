#if UNITY_EDITOR && UNITY_IOS
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.iOS.Xcode;
using System.IO;
using System.Collections.Generic;
namespace XRObserver.Recording.Editor
{
    public static class ObserverRecordingIOSLink
    {
        [PostProcessBuild(130)]public static void Link(BuildTarget target,string path)
        {
            if(target!=BuildTarget.iOS)return;string file=PBXProject.GetPBXProjectPath(path);var project=new PBXProject();project.ReadFromFile(file);string framework=project.GetUnityFrameworkTargetGuid();
            foreach(string name in new[]{"AVFoundation.framework","CoreMedia.framework","CoreVideo.framework","AudioToolbox.framework","Photos.framework"})project.AddFrameworkToProject(framework,name,false);
            // The native asynchronous writer owns Objective-C blocks and bridge-retained handles.
            // Enable ARC on these sources without changing other plugins' memory-management mode.
            string libraries=Path.Combine(path,"Libraries");
            if(Directory.Exists(libraries))foreach(string name in new[]{"ObserverVideo.mm","ObserverPhotos.mm"})foreach(string source in Directory.GetFiles(libraries,name,SearchOption.AllDirectories))
            {
                string relative=Path.GetRelativePath(path,source).Replace('\\','/');string guid=project.FindFileGuidByProjectPath(relative);if(string.IsNullOrEmpty(guid))continue;
                var flags=project.GetCompileFlagsForFile(framework,guid)??new List<string>();flags.Remove("-fno-objc-arc");if(!flags.Contains("-fobjc-arc"))flags.Add("-fobjc-arc");project.SetCompileFlagsForFile(framework,guid,flags);
            }
            project.WriteToFile(file);
            string info=Path.Combine(path,"Info.plist");var plist=new PlistDocument();plist.ReadFromFile(info);if(!plist.root.values.ContainsKey("NSPhotoLibraryAddUsageDescription"))plist.root.SetString("NSPhotoLibraryAddUsageDescription","Save videos you choose to export to your photo library.");plist.WriteToFile(info);
        }
    }
}
#endif
