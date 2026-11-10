#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features.Meta;
using UnityEngine.XR.OpenXR.Features.CompositionLayers;
namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        static async Task CaptureWorkshopGradient(WorkshopSession s,string folder)
        {
            var table=s.Tabletop;var go=new GameObject("Actual tabletop sky review");var camera=go.AddComponent<Camera>();camera.nearClipPlane=.01f;camera.farClipPlane=20;camera.fieldOfView=48;camera.clearFlags=s.rig.view.clearFlags;camera.backgroundColor=s.rig.view.backgroundColor;camera.cullingMask=~((1<<5)|(1<<6)|(1<<31));go.AddComponent<Skybox>().material=table.Layout.backdropMaterial;camera.GetUniversalAdditionalCameraData().allowXRRendering=false;camera.GetUniversalAdditionalCameraData().renderPostProcessing=false;
            var center=table.Layout.GetComponent<XRSharedArenaLayout>().Center;var offset=table.Layout.playSpaceAnchor.rotation*new Vector3(.55f,.90f,-1.8f);camera.transform.SetPositionAndRotation(center+offset,Quaternion.LookRotation(-offset));var target=new RenderTexture(1400,1000,24){antiAliasing=4};camera.targetTexture=target;var prior=RenderTexture.active;
            try{await Frames(3);RenderTexture.active=target;var image=new Texture2D(1400,1000,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1400,1000),0,0);image.Apply();File.WriteAllBytes(Path.Combine(folder,"02-tabletop-gradient.png"),image.EncodeToPNG());UnityEngine.Object.DestroyImmediate(image);}
            finally{RenderTexture.active=prior;camera.targetTexture=null;target.Release();UnityEngine.Object.DestroyImmediate(target);UnityEngine.Object.DestroyImmediate(go);}
        }
        static async Task VerifyWorkshopPolish(WorkshopSession s,XRToolkitWorkshopUI ui,Action<bool,string> check)
        {
            const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;var folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRWorkshopPolish"));Directory.CreateDirectory(folder);
            var table=s.Tabletop;var controller=table.Workspace.Controller;bool recipeKey=PlayerPrefs.HasKey(XRAvatarSelection.RecipeKey),presetKey=PlayerPrefs.HasKey(XRAvatarSelection.PreferenceKey);string recipe=PlayerPrefs.GetString(XRAvatarSelection.RecipeKey),preset=PlayerPrefs.GetString(XRAvatarSelection.PreferenceKey);int coins=s.progress.data.coins;
            async Task Tap(string id)
            {
                await Until(()=>ui.Buttons.TryGetValue(id,out var button)&&ui.IsReady(button)&&HeightWorkshopUI.Visible(button),"Workshop control unavailable: "+id,8);
                var button=ui.Buttons[id];typeof(Clickable).GetMethod("Invoke",flags).Invoke(button.clickable,new object[]{null});await Frames(12);
            }
            XRToolkitWorkshopUI.Surface Plane(string id)=>ui.Surfaces.First(p=>p.Root.Contains(ui.Buttons[id])&&!p.Closing);
            try
            {
                s.progress.data.xrTutorialSkipped=true;ui.ClosePopover();PlayerPrefs.DeleteKey(XRAvatarSelection.RecipeKey);PlayerPrefs.SetString(XRAvatarSelection.PreferenceKey,"crew");PlayerPrefs.Save();s.progress.data.storeOwned.Remove("accessory:fox");s.progress.data.storeOwned.Remove("accessory:helmet");s.progress.data.coins=500;
                foreach(var part in s.shop.catalog)if(!s.progress.data.owned.Contains(part.id))s.progress.data.owned.Add(part.id);
                table.FreeRoom.Choose(false);await Frames(30);ui.ToggleMenu();
                await Until(()=>ui.Buttons.ContainsKey("avatar-open")&&ui.IsReady(ui.Buttons["avatar-open"]),"First menu page did not appear",8);
                string[] entries={"ranking-open","collection-open","friends-open","avatar-open","settings-open","goal-open","play-mode"};
                check(entries.Count(ui.Buttons.ContainsKey)==4&&ui.Buttons.ContainsKey("menu-next"),"The main menu shows four actions on its first page and exposes paging only because more actions exist");
                var menuPager=Plane("menu-next");check(ui.Buttons["menu-next"].ClassListContains("page-next")&&ui.Buttons["menu-next"].resolvedStyle.width==72&&ui.Buttons["menu-next"].resolvedStyle.height==36,"Menu paging uses the same capsule shape, hit target and dimensions as material paging");
                await Tap("menu-next");await Until(()=>ui.Buttons.ContainsKey("play-mode")&&ui.IsReady(ui.Buttons["play-mode"]),"Second menu page did not settle",8);await Until(()=>ui.Buttons["menu-previous"].enabledSelf,"Previous-page control did not unlock after the original entrance",8);
                check(entries.Count(ui.Buttons.ContainsKey)==3&&ui.Buttons["menu-previous"].enabledSelf&&!ui.Buttons["menu-next"].enabledSelf,"The last menu page keeps previous-page access and disables forward paging");
                await Tap("menu-previous");await Tap("avatar-open");await Until(()=>ui.AvatarEditing&&ui.Buttons.ContainsKey("avatar-tab-Head")&&ui.IsReady(ui.Buttons["avatar-tab-Head"]),"Avatar editor did not open",8);await Frames(35);
                check(!Plane("dock-materials").Visible&&!Plane("dock-materials").Document.GetComponent<BoxCollider>().enabled,"The redundant avatar parts dock button is hidden and cannot intercept interaction");
                check(ui.Buttons.Keys.Count(id=>id.StartsWith("avatar-tab-",StringComparison.Ordinal)||id=="avatar-presets")==4,"Avatar categories also show no more than four choices per page");
                var pager=Plane("avatar-next");check(ui.Buttons["avatar-next"].ClassListContains("page-next")&&ui.Buttons["avatar-next"].GetType().Name=="XRToolkitHalfButton"&&ui.Buttons["avatar-next"].resolvedStyle.width==72,"Avatar page controls reuse the actual material pager component and stylesheet");
                await Tap("avatar-next");await Tap("avatar-tab-Accessory");await Until(()=>ui.Buttons.ContainsKey("avatar-part-Accessory-fox")&&ui.IsReady(ui.Buttons["avatar-part-Accessory-fox"]),"Accessory choices did not settle",8);
                check(!ui.Buttons.ContainsKey("avatar-previous")&&!ui.Buttons.ContainsKey("avatar-next"),"An avatar category with one page has no unnecessary page buttons or page count");
                var before=((XRAvatarRecipe)typeof(XRToolkitWorkshopUI).GetField("avatarDraft",flags).GetValue(ui)).accessory;
                await Tap("avatar-part-Accessory-fox");await Until(()=>ui.Popup?.Root.name=="avatar-item-tag"&&ui.IsReady(ui.Buttons["avatar-select"]),"Avatar purchase tooltip did not open",8);
                check(ui.MaterialPopover&&!ui.WindowFocused&&ui.Popup.Source==ui.Buttons["avatar-part-Accessory-fox"]&&ui.Popup.Document.GetComponent<XRToolkitTagTether>(),"Inspecting an avatar item uses the existing material tooltip shell and source-following tether without hiding the tabletop");
                check(s.progress.data.coins==500&&((XRAvatarRecipe)typeof(XRToolkitWorkshopUI).GetField("avatarDraft",flags).GetValue(ui)).accessory==before&&ui.Popup.Root.Q<Label>("avatar-item-price").text.Contains("160")&&ui.Buttons["avatar-select"].text==ClubLocale.Translate("确认购买"),"An unowned accessory displays its existing 160 coin price and requires explicit purchase before changing the avatar");
                CaptureUsabilityDetail(s,"01-avatar-price-tooltip",ui.Popup.Transform.position,-ui.Popup.Transform.forward*.38f,folder,55);
                var buy=ui.Buttons["avatar-select"];await Tap("avatar-select");await Until(()=>ui.AvatarStage.Avatar.Assembly.Recipe.accessory=="fox","Purchased accessory did not update the 3D preview",6);
                check(s.progress.data.coins==340&&s.progress.OwnsAvatarPart(XRAvatarParts.Kind.Accessory,"fox")&&!ui.PopoverOpen,"Confirm purchase deducts the catalog price once and updates the existing animated avatar preview");
                typeof(Clickable).GetMethod("Invoke",flags).Invoke(buy.clickable,new object[]{null});check(s.progress.data.coins==340,"A duplicate purchase activation cannot charge the accessory twice");
                await Tap("avatar-part-Accessory-fox");check(ui.Buttons["avatar-select"].text==ClubLocale.Translate("使用"),"Owned avatar parts offer use rather than another purchase");await Tap("avatar-select");check(s.progress.data.coins==340,"Using an owned accessory is free");
                s.progress.data.coins=0;await Tap("avatar-part-Accessory-helmet");await Tap("avatar-select");check(s.progress.data.coins==0&&ui.AvatarStage.Avatar.Assembly.Recipe.accessory=="fox"&&ui.WindowFocused,"Insufficient coins cannot grant or preview a paid replacement");ui.ClosePopover();s.progress.data.coins=340;
                await Tap("primary");await Until(()=>!ui.AvatarEditing,"Applying the avatar did not close its editor",6);
                check(XRAvatarSelection.Recipe?.accessory=="fox"&&s.progress.data.coins==340,"Applying an already purchased outfit persists it without charging again");
                controller.ChooseCategory(PartKind.Tape);ui.EnsureMaterialsVisible();await Until(()=>ui.Buttons.Keys.Any(id=>id.StartsWith("part-R",StringComparison.Ordinal)),"Single-page material category did not appear",8);await Frames(20);
                check(!ui.Buttons.ContainsKey("material-previous")&&!ui.Buttons.ContainsKey("material-next"),"Single-page material lists also omit their pager without changing item layout");
                controller.ChooseCategory(PartKind.Bottle);ui.EnsureMaterialsVisible();await Until(()=>ui.Buttons.ContainsKey("material-next")&&ui.IsReady(ui.Buttons["material-next"]),"Multi-page material controls did not appear",8);
                check(ui.Buttons["material-next"].resolvedStyle.width==72&&ui.Buttons["material-next"].resolvedStyle.height==36,"The original material pager dimensions stay unchanged");
                table.Layout.ApplyBackdrop(s.rig.view);check(s.rig.view.clearFlags==CameraClearFlags.Skybox&&RenderSettings.skybox==table.Layout.backdropMaterial&&s.rig.view.backgroundColor.a==1,"Tabletop uses an opaque Meadow gradient sky rather than a transparent black background");
                check(table.Layout.backdropMaterial.GetColor("_Horizon").maxColorComponent>.5f&&!UnityEditor.ShaderUtil.ShaderHasError(table.Layout.backdropMaterial.shader),"The Meadow gradient is bright enough and its stereo shader compiles");
                var settings=OpenXRSettings.GetSettingsForBuildTargetGroup(UnityEditor.BuildTargetGroup.Android);check(settings.GetFeature<ARCameraFeature>().enabled&&settings.GetFeature<ARSessionFeature>().enabled&&settings.GetFeature<OpenXRCompositionLayersFeature>().enabled,"Quest enables the official passthrough, AR session and composition-layer features");
                check(!settings.GetFeature<ARCameraFeature>().cameraImageSupportEnabled,"Quest passthrough uses the compositor without enabling raw camera-image access");
                check(table.FreeRoom.Choose(true),"Free MR mode accepts switching from the idle assembly bench");await Frames(35);table.Layout.ApplyBackdrop(s.rig.view);var bridge=s.rig.view.GetComponent<XRQuestPassthrough>();
                check(bridge&&bridge.Requested&&s.rig.view.clearFlags==CameraClearFlags.SolidColor,"Free MR requests real Quest passthrough instead of relying only on a transparent clear color");
                check(!bridge.Available&&!bridge.Running,"Mouse/keyboard Editor simulation does not start an unsupported physical camera subsystem");table.FreeRoom.Choose(false);await Frames(30);check(!bridge.Requested&&s.rig.view.clearFlags==CameraClearFlags.Skybox,"Leaving Free MR disables passthrough and restores the tabletop gradient");
                await CaptureWorkshopGradient(s,folder);
            }
            finally
            {
                ui.ClosePopover();if(ui.AvatarEditing)ui.EndAvatarEditing();s.progress.data.coins=coins;
                if(recipeKey)PlayerPrefs.SetString(XRAvatarSelection.RecipeKey,recipe);else PlayerPrefs.DeleteKey(XRAvatarSelection.RecipeKey);if(presetKey)PlayerPrefs.SetString(XRAvatarSelection.PreferenceKey,preset);else PlayerPrefs.DeleteKey(XRAvatarSelection.PreferenceKey);PlayerPrefs.Save();
            }
        }
    }
}
#endif
