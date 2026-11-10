#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        static async Task CapturePresentationFx(WorkshopSession s,string name,Vector3 at,string folder)
        {
            // An independent observer avoids copying a tracked camera's projection
            // or compositor background into these standalone effect review images.
            var go=new GameObject("Effect review observer");var camera=go.AddComponent<Camera>();camera.enabled=true;camera.nearClipPlane=.01f;camera.farClipPlane=20;camera.fieldOfView=48;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=s.Tabletop.Layout.backdropColor;camera.cullingMask=~((1<<5)|(1<<6)|(1<<31));
            camera.GetUniversalAdditionalCameraData().allowXRRendering=false;camera.GetUniversalAdditionalCameraData().renderPostProcessing=false;
            var offset=s.Tabletop.Layout.playSpaceAnchor.rotation*new Vector3(.18f,.14f,-.42f);camera.transform.SetPositionAndRotation(at+offset,Quaternion.LookRotation(-offset));
            var target=new RenderTexture(1200,850,24){antiAliasing=4};var prior=RenderTexture.active;camera.targetTexture=target;
            // Let URP prepare particle geometry for this observer through its normal
            // frame loop before reading back the target (no immediate Camera.Render).
            try{await Frames(3);RenderTexture.active=target;var texture=new Texture2D(1200,850,TextureFormat.RGB24,false);texture.ReadPixels(new Rect(0,0,1200,850),0,0);texture.Apply();File.WriteAllBytes(Path.Combine(folder,name+".png"),texture.EncodeToPNG());UnityEngine.Object.DestroyImmediate(texture);}
            finally{RenderTexture.active=prior;camera.targetTexture=null;target.Release();UnityEngine.Object.DestroyImmediate(target);UnityEngine.Object.DestroyImmediate(go);}
        }
        static async Task VerifyAudioVisualPolish(WorkshopSession s,XRToolkitWorkshopUI ui,Action<bool,string> check)
        {
            const BindingFlags flags=BindingFlags.NonPublic|BindingFlags.Instance;
            var output=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRAudioVisualPolish"));Directory.CreateDirectory(output);
            var air=s.Tabletop.Layout.GetComponent<XRParkAtmosphere>();var bank=Resources.Load<XRPresentationAudioBank>(XRPresentationAudioBank.Resource);
            bool musicMuted=s.progress.data.xrMusicMuted,ambienceMuted=s.progress.data.xrAmbienceMuted,reduced=s.progress.data.uiReduceMotion;float level=s.feedback.soundVolume;
            bool wasFocused=(bool)typeof(XRParkAtmosphere).GetField("focused",flags).GetValue(air),wasPaused=(bool)typeof(XRParkAtmosphere).GetField("paused",flags).GetValue(air);
            try
            {
                air.SendMessage("OnApplicationFocus",true);air.SendMessage("OnApplicationPause",false);
                s.progress.data.xrMusicMuted=s.progress.data.xrAmbienceMuted=s.progress.data.uiReduceMotion=false;s.feedback.soundVolume=.6f;await Frames(30);
                check(bank&&bank.sfx.Length>=45&&bank.music&&bank.music.length>140&&bank.music.channels==2&&bank.wind&&bank.birds.Length==3,"MR bank contains the longer original stereo score, separate wind and three bird phrases plus the XR Foley variants");
                check(air.Music.clip==bank.music&&air.Water.clip==bank.water&&air.Wind.clip==bank.wind&&air.Music.isPlaying&&air.Water.isPlaying&&air.Wind.isPlaying,"The actual active MR sources play the new bank instead of disabled legacy ambience: music="+air.Music.isPlaying+"/"+(air.Music.clip==bank.music)+" water="+air.Water.isPlaying+"/"+(air.Water.clip==bank.water)+" wind="+air.Wind.isPlaying+"/"+(air.Wind.clip==bank.wind)+" suspend="+air.Suspended+" free="+s.Tabletop.FreeRoom.Active+" clip="+bank.music.loadState+" waterState="+bank.water.loadState+" windState="+bank.wind.loadState+" active="+air.Music.gameObject.activeInHierarchy+" enabled="+air.Music.enabled+" listenerPaused="+AudioListener.pause+" dsp="+AudioSettings.dspTime+" driver="+AudioSettings.GetConfiguration().sampleRate);
                check(!s.GetComponentsInChildren<WorkshopAmbience>(true).Any(a=>a.enabled)&&air.Music.spatialBlend==0&&air.Water.spatialBlend>.8f&&air.Wind.spatialBlend<.3f,"The scene has one local music bed, directional pond and a broad breeze with no duplicate legacy sound");
                var importer=(AudioImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(bank.music));check(importer.defaultSampleSettings.loadType==AudioClipLoadType.Streaming&&!importer.forceToMono,"The long score streams in stereo rather than allocating its full decoded length on scene entry");
                foreach(var key in new[]{"snap","snap-paper","snap-metal","snap-tape","launch","burst","record"})
                {
                    var clip=s.feedback.AudioVariation(key);check(clip&&AssetDatabase.GetAssetPath(clip).Contains("/XRLaunchPark/Audio/SFX/"),"XR event uses its dedicated Foley asset: "+key);
                }
                var original=WorkshopAssets.Get<AudioClip>("Audio/snap-paper");check(original&&AssetDatabase.GetAssetPath(original)=="Assets/JunkyardRocketClub/Audio/snap-paper.wav","The shared mobile source bank keeps its original material audio reference");
                var tape=s.shop.catalog.First(p=>p.kind==PartKind.Tape);using(var scope=s.feedback.BeginSpatialAssembly(s.Tabletop.Layout.assemblyAnchor.position,Color.white,tape)){scope.Commit();}
                check(s.feedback.LastAudioClip.StartsWith("snap-tape",StringComparison.Ordinal),"Adhesive parts use the short tape sound while the original assembly transaction remains unchanged");
                var variants=Enumerable.Range(0,6).Select(_=>s.feedback.AudioVariation("snap-tape").name).ToArray();check(variants.Zip(variants.Skip(1),(a,b)=>a!=b).All(v=>v),"Tape Foley preserves the existing non-repeating variation selection");
                foreach(var cue in new[]{"ui-tap","ui-page","ui-apply","ui-off","ui-spend"})
                {
                    s.feedback.UIAudio(cue);await Frames(4);var clip=s.feedback.AudioVariation(cue);var data=new float[clip.samples*clip.channels];clip.GetData(data,0);
                    check(data.All(float.IsFinite)&&data.Max(Mathf.Abs)<.6f&&Mathf.Abs(data[0])<.0001f&&Mathf.Abs(data[data.Length-1])<.0001f,"UI cue has bounded level and softened endpoints: "+cue);
                }
                s.progress.data.xrMusicMuted=true;await Frames(4);check(air.Music.volume==0&&air.Water.volume>0&&air.Wind.volume>0,"Existing music mute leaves both ambient layers audible");
                s.progress.data.xrMusicMuted=false;s.progress.data.xrAmbienceMuted=true;await Frames(5);check(air.Music.volume>0&&air.Water.volume==0&&air.Wind.volume==0&&air.Birds.volume==0,"Existing ambience mute includes the new breeze without muting music");
                s.progress.data.xrAmbienceMuted=false;air.SendMessage("OnApplicationPause",true);await Frames(3);float playhead=air.Music.time;await Frames(6);
                check(air.Suspended&&new[]{air.Music,air.Water,air.Wind,air.Birds}.All(a=>a.volume==0)&&Mathf.Abs(air.Music.time-playhead)<.05f,"App pause silences all four real sources and freezes the musical playhead");
                air.SendMessage("OnApplicationPause",false);await Frames(10);check(!air.Suspended&&air.Music.volume>0&&air.Wind.volume>0,"Resume fades the current score and ambience back in without restarting the composition");
                s.feedback.soundVolume=0;await Frames(3);check(new[]{air.Music,air.Water,air.Wind,air.Birds}.All(a=>a.volume==0),"Master mute reaches all current MR soundscape sources");s.feedback.soundVolume=.6f;
                var fx=s.Tabletop.Effects;var slots=(Array)typeof(XRTabletopEffects).GetField("pool",flags).GetValue(fx);
                (ParticleSystem ps,ParticleSystemRenderer renderer,MeshRenderer sprites,Transform frame,Mesh mesh) Slot(object slot)=>( (ParticleSystem)slot.GetType().GetField("particles").GetValue(slot),(ParticleSystemRenderer)slot.GetType().GetField("renderer").GetValue(slot),(MeshRenderer)slot.GetType().GetField("sprites").GetValue(slot),(Transform)slot.GetType().GetField("frame").GetValue(slot),(Mesh)slot.GetType().GetField("mesh").GetValue(slot));
                var pool=slots.Cast<object>().Select(Slot).ToArray();var identities=pool.Select(p=>p.ps.GetEntityId()).ToArray();var renderIdentities=pool.Select(p=>(p.mesh.GetEntityId(),p.sprites.GetEntityId())).ToArray();var at=s.Tabletop.Diorama.Root.TransformPoint(new Vector3(-.15f,.30f,0));
                var profile=s.Tabletop.Layout.lighting;check(profile.assemblyReflection!=profile.parkReflection&&profile.assemblyReflection.width==128&&profile.parkReflection.width==128&&profile.assemblyReflection.mipmapCount>=7,"Two distinct, mip-filtered 128 reflection assets remain assigned to the existing profile");
                var baked=JsonUtility.FromJson<PresentationReflectionReport>(File.ReadAllText(Path.Combine(output,"reflection-bake.json")));check(baked.passed&&baked.reflectedRenderers>20&&baked.betweenRms>.005f&&baked.assemblyVariance>.0001f&&baked.parkVariance>.0001f,"Offline pixel measurements prove both reflections contain different scene detail, beyond merely different asset names");
                fx.Emit("BURST",at);var pet=pool.First(p=>p.renderer.sharedMaterial.name=="Thin PET fragment");
                var petParticles=new ParticleSystem.Particle[96];int petCount=pet.ps.GetParticles(petParticles);
                check(petCount==12&&petParticles.Take(petCount).All(p=>p.GetCurrentSize3D(pet.ps).magnitude<.05f)&&pool.Any(p=>p.renderer.sharedMaterial.name=="Short water droplet"&&p.ps.particleCount==40)&&pool.All(p=>!p.renderer.enableGPUInstancing&&!p.ps.main.startSize3D&&p.renderer.renderMode!=ParticleSystemRenderMode.Stretch&&p.renderer.renderMode!=ParticleSystemRenderMode.Mesh&&p.renderer.maxParticleSize<=.18f),"Burst uses bounded thin PET fragments and droplets with bounded, view-safe sprite geometry");
                await Frames(5);
                check(pool.All(p=>!p.renderer.enabled)&&pet.mesh.vertexCount>0&&pet.mesh.vertexCount<=48&&pet.mesh.bounds.size.magnitude<.4f,"Visible PET geometry is physically bounded in a reusable vertex batch, with native particle geometry disabled");
                File.WriteAllText(Path.Combine(output,"particle-diagnostics.txt"),string.Join("\n",pool.Where(p=>p.ps.particleCount>0).Select(p=>{var particles=new ParticleSystem.Particle[96];int count=p.ps.GetParticles(particles);return p.renderer.renderMode+" count="+count+" paused="+p.ps.isPaused+" playing="+p.ps.isPlaying+" remaining="+particles[0].remainingLifetime+" pos="+particles[0].position.ToString("F4")+" maxScreen="+p.renderer.maxParticleSize+" gpu="+p.renderer.enableGPUInstancing+" scale="+p.ps.transform.lossyScale.ToString("F4")+" bounds="+p.renderer.bounds.size.ToString("F4")+" max="+particles.Take(count).Max(q=>q.GetCurrentSize3D(p.ps).magnitude)+" first="+particles[0].startSize3D.ToString("F5")+" size3D="+p.ps.main.startSize3D;})));
                await CapturePresentationFx(s,"03-refined-burst",at,output);
                foreach(var p in pool)p.frame.gameObject.layer=p.renderer==pet.renderer?2:31;
                await CapturePresentationFx(s,"03a-pet-only",at,output);
                foreach(var p in pool)p.frame.gameObject.layer=p.renderer.sharedMaterial.name=="Short water droplet"?2:31;
                await CapturePresentationFx(s,"03b-water-only",at,output);
                foreach(var p in pool)p.frame.gameObject.layer=p.renderer.sharedMaterial.GetFloat("_Ring")>.5f?2:31;
                await CapturePresentationFx(s,"03c-pressure-only",at,output);
                foreach(var p in pool)p.frame.gameObject.layer=2;
                fx.EmitContact(at,true);check(pool.Any(p=>p.renderer.renderMode==ParticleSystemRenderMode.HorizontalBillboard&&p.ps.particleCount>0),"Contact ripple lies on the tabletop plane rather than facing the camera");
                fx.Emit("APOGEE",at+Vector3.up*.06f);await Frames(4);await CapturePresentationFx(s,"04-apogee",at+Vector3.up*.06f,output);
                fx.Emit("APOGEE",at+Vector3.up*.12f,true);await Frames(5);await CapturePresentationFx(s,"05-record-confetti",at+Vector3.up*.12f,output);
                for(int i=0;i<4;i++){fx.Emit("BURST",at+Vector3.right*i*.05f);fx.Emit("APOGEE",at+Vector3.right*i*.05f,true);}
                check(fx.PoolCapacity==16&&pool.All(p=>p.ps.main.maxParticles==96&&p.ps.particleCount<=96)&&identities.SequenceEqual(pool.Select(p=>p.ps.GetEntityId()))&&renderIdentities.SequenceEqual(pool.Select(p=>(p.mesh.GetEntityId(),p.sprites.GetEntityId()))),"Four simultaneous bursts and record celebrations reuse the bounded pool without creating particle systems, sprite renderers or geometry buffers");
                s.progress.data.uiReduceMotion=true;foreach(var slot in pool)slot.ps.Clear();fx.Emit("BURST",at);check(pool.Sum(p=>p.ps.particleCount)<=17,"Reduced motion keeps burst feedback to six fragments, ten drops and one pressure ring");
                foreach(var slot in pool)slot.ps.Clear();fx.Emit("APOGEE",at,true);await Frames(4);await CapturePresentationFx(s,"06-reduced-record",at,output);
                var particleShader=AssetDatabase.LoadAssetAtPath<Shader>("Assets/JunkyardRocketClub/Resources/XRLaunchPark/TabletopParticle.shader");File.WriteAllText(Path.Combine(output,"shader-messages.txt"),string.Join("\n",ShaderUtil.GetShaderMessages(particleShader).Select(m=>m.severity+" "+m.file+":"+m.line+" "+m.message)));
                check(Shader.Find("JRC/XR/Tabletop Particle")&&!ShaderUtil.ShaderHasError(Shader.Find("JRC/XR/Tabletop Particle")),"The existing mobile particle shader remains valid");
                await Frames(8);
            }
            finally{air.SendMessage("OnApplicationFocus",wasFocused);air.SendMessage("OnApplicationPause",wasPaused);s.progress.data.xrMusicMuted=musicMuted;s.progress.data.xrAmbienceMuted=ambienceMuted;s.progress.data.uiReduceMotion=reduced;s.feedback.soundVolume=level;}
        }
    }
}
#endif
