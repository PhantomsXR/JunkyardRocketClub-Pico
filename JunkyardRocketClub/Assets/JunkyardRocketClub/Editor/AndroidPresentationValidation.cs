#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEngine;

namespace JunkyardRocketClub.Editor
{
    // Cross-compiles shader stages in the Editor. Does not build a player or an APK.
    public static class AndroidPresentationValidation
    {
        [Serializable] sealed class Report
        {
            public string target,utc;
            public int passed,failed;
            public List<string> checks=new List<string>();
        }
        [MenuItem("Junkyard Rocket Club/Validation/Compile Android presentation shaders (no build)")]
        public static string Shaders()
            =>Compile(BuildTarget.Android,new[]{ShaderCompilerPlatform.Vulkan,ShaderCompilerPlatform.GLES3x},"AndroidPresentationFix");
        [MenuItem("Junkyard Rocket Club/Validation/Compile iPhone presentation shaders (no build)")]
        public static string IPhoneShaders()=>Compile(BuildTarget.iOS,new[]{ShaderCompilerPlatform.Metal},"IPhoneDuoV8");
        static string Compile(BuildTarget target,ShaderCompilerPlatform[] platforms,string folder)
        {
            var report=new Report{target=target.ToString(),utc=DateTime.UtcNow.ToString("O")};
            var reflection=new[]{"_REFLECTION_PROBE_BLENDING","_REFLECTION_PROBE_BOX_PROJECTION"};
            var variants=new List<string[]>{Array.Empty<string>(),reflection,reflection.Concat(new[]{"_REFLECTION_PROBE_ATLAS"}).ToArray()};
            variants.Add(reflection.Concat(new[]{"_REFLECTION_PROBE_ATLAS","_MAIN_LIGHT_SHADOWS_CASCADE","_SHADOWS_SOFT_LOW","FOG_LINEAR"}).ToArray());
            foreach(var extra in new[]{"FOG_LINEAR","FOG_EXP","FOG_EXP2","INSTANCING_ON","_MAIN_LIGHT_SHADOWS","_MAIN_LIGHT_SHADOWS_CASCADE","_MAIN_LIGHT_SHADOWS_SCREEN"})
                variants.Add(reflection.Concat(new[]{extra}).ToArray());
            foreach(var soft in new[]{"_SHADOWS_SOFT","_SHADOWS_SOFT_LOW","_SHADOWS_SOFT_MEDIUM","_SHADOWS_SOFT_HIGH"})
                variants.Add(reflection.Concat(new[]{"_MAIN_LIGHT_SHADOWS",soft}).ToArray());
            foreach(var name in new[]{"JunkyardRocketClub/Polished PET","JunkyardRocketClub/Contained Liquid PBR"})
            {
                var shader=Shader.Find(name);var pass=ShaderUtil.GetShaderData(shader).GetSubshader(0).GetPass(0);
                foreach(var api in platforms)
                foreach(var keys in variants)
                foreach(var stage in new[]{ShaderType.Vertex,ShaderType.Fragment})
                {
                    var result=pass.CompileVariant(stage,keys,api,target);
                    bool okay=result.Success&&!result.Messages.Any(m=>m.severity==ShaderCompilerMessageSeverity.Error);
                    if(okay)report.passed++;else report.failed++;
                    report.checks.Add($"{(okay?"PASS":"FAIL")} {name} {api}/{stage} [{string.Join(",",keys)}] "+string.Join("; ",result.Messages.Select(m=>$"{m.severity}: {m.message} {m.file}:{m.line}")));
                }
            }
            // Include every pass of the runtime-only environment shaders as well.
            foreach(var resource in new[]{"WorldV4/DaylightSky","WorldV4/LakesideGround"})
            {
                var material=Resources.Load<Material>(resource);
                if(!material){report.failed++;report.checks.Add("FAIL missing Resources material: "+resource);continue;}
                var sub=ShaderUtil.GetShaderData(material.shader).GetSubshader(0);
                for(int p=0;p<sub.PassCount;p++)foreach(var api in platforms)foreach(var stage in new[]{ShaderType.Vertex,ShaderType.Fragment})
                {
                    var result=sub.GetPass(p).CompileVariant(stage,Array.Empty<string>(),api,target);
                    if(result.Success)report.passed++;else report.failed++;
                    report.checks.Add($"{(result.Success?"PASS":"FAIL")} {resource}/pass{p} {api}/{stage} "+string.Join("; ",result.Messages.Select(m=>m.message)));
                }
            }
            string directory=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/"+folder));Directory.CreateDirectory(directory);
            File.WriteAllText(Path.Combine(directory,"shader-compilation.json"),JsonUtility.ToJson(report,true));
            return $"{target} shader stages: {report.passed} passed, {report.failed} failed";
        }
    }
}
#endif
