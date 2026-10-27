#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
namespace JunkyardRocketClub.Editor
{
    // Use the installed Shader Graph editor API, then its own MultiJson serializer/importer.
    public static class WorkshopShaderGraphs
    {
        const BindingFlags Flags=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static;
        const string SG="UnityEditor.ShaderGraph.";
        static Type T(string name)=>UnityEngine.Assemblies.CurrentAssemblies.GetLoadedAssemblies().Select(a=>a.GetType(name)).FirstOrDefault(t=>t!=null)??throw new Exception("Shader Graph type missing: "+name);
        static object New(string name)=>Activator.CreateInstance(T(name),true);
        static object Get(object o,string name)=>o.GetType().GetProperty(name,Flags)?.GetValue(o)??o.GetType().GetField(name,Flags)?.GetValue(o);
        static void Set(object o,string name,object value)
        {var p=o.GetType().GetProperty(name,Flags);if(p!=null){p.SetValue(o,value);return;}o.GetType().GetField(name,Flags).SetValue(o,value);}
        static void EnumSet(object o,string name,string value){var p=o.GetType().GetProperty(name,Flags);if(p.CanWrite)p.SetValue(o,Enum.Parse(p.PropertyType,value));else o.GetType().BaseType.GetField("m_Space",Flags).SetValue(o,Enum.Parse(p.PropertyType,value));}
        static object Call(object o,string name,params object[] args)
        {
            var m=o.GetType().GetMethods(Flags).First(m=>m.Name==name&&!m.IsGenericMethod&&m.GetParameters().Length==args.Length);return m.Invoke(o,args);
        }
        static object graph;
        static int propertyRow;
        static object Node(string kind,int x,int y)
        {
            var n=New(SG+kind);Call(graph,"AddNode",n,true);
            var drawing=Get(n,"drawState");if(drawing!=null){Set(drawing,"position",new Rect(x,y,180,160));Set(n,"drawState",drawing);}return n;
        }
        static object Property(string kind,string label,string reference,object value)
        {
            var p=New(SG+"Internal."+kind+"ShaderProperty");Set(p,"displayName",label);Set(p,"overrideReferenceName",reference);Set(p,"value",value);Call(graph,"AddGraphInput",p,-1);
            var n=Node("PropertyNode",-720,propertyRow++*145);Set(n,"property",p);return n;
        }
        static void Connect(object from,int outSlot,object to,int inputSlot)=>Call(graph,"Connect",Call(from,"GetSlotReference",outSlot),Call(to,"GetSlotReference",inputSlot));
        static object Block(string name)
        {
            var context=Get(graph,"fragmentContext");foreach(var b in (IEnumerable)Get(context,"blocks"))
            {var block=b;var value=Get(b,"value");if(value!=null)block=value;var desc=Get(block,"descriptor");if((string)Get(desc,"name")==name)return block;}
            throw new Exception("Graph block missing: "+name);
        }
        static void ToBlock(object node,int slot,string block)=>Connect(node,slot,Block(block),0);
        static object Scalar(string label,string reference,float value)=>Property("Vector1",label,reference,value);
        static void Begin(string title,bool alphaClip)
        {
            graph=New(SG+"GraphData");Call(graph,"AddContexts");Set(graph,"path","JunkyardRocketClub/Graph");propertyRow=0;
            var target=New("UnityEditor.Rendering.Universal.ShaderGraph.UniversalTarget");
            Call(target,"TrySetActiveSubTarget",T("UnityEditor.Rendering.Universal.ShaderGraph.UniversalLitSubTarget"));
            EnumSet(target,"surfaceType","Transparent");EnumSet(target,"alphaMode","Alpha");EnumSet(target,"renderFace","Both");Set(target,"alphaClip",alphaClip);
            var targets=Array.CreateInstance(T(SG+"Target"),1);targets.SetValue(target,0);
            // URP motion-vector passes require a vertex context even when it is passthrough.
            // Fragment-only graphs can render in Editor yet fail player shader compilation.
            var descriptors=Array.CreateInstance(T(SG+"BlockFieldDescriptor"),alphaClip?9:8);
            var vertex=T(SG+"BlockFields+VertexDescription");
            var vertexNames=new[]{"Position","Normal","Tangent"};
            for(int i=0;i<vertexNames.Length;i++)descriptors.SetValue(vertex.GetField(vertexNames[i],Flags).GetValue(null),i);
            var names=alphaClip?new[]{"BaseColor","NormalTS","Smoothness","Emission","Alpha","AlphaClipThreshold"}:new[]{"BaseColor","NormalTS","Smoothness","Emission","Alpha"};
            var surface=T(SG+"BlockFields+SurfaceDescription");for(int i=0;i<names.Length;i++)descriptors.SetValue(surface.GetField(names[i],Flags).GetValue(null),i+3);
            Call(graph,"InitializeOutputs",targets,descriptors);Set(Get(graph,"fragmentContext"),"position",new Vector2(530,150));Set(Get(graph,"vertexContext"),"position",new Vector2(530,-150));
        }
        static void Save(string name)
        {
            Call(graph,"ValidateGraph");var serializer=T(SG+"Serialization.MultiJson").GetMethod("Serialize",Flags);
            string path="Assets/JunkyardRocketClub/Art/Materials/"+name+".shadergraph";
            File.WriteAllText(path,(string)serializer.Invoke(null,new[]{graph}));AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
            var shader=AssetDatabase.LoadAssetAtPath<Shader>(path);if(!shader)throw new Exception("Graph failed to import: "+name);
            string matPath="Assets/JunkyardRocketClub/Art/Materials/"+name+".mat";var mat=AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if(!mat){mat=new Material(shader);AssetDatabase.CreateAsset(mat,matPath);}else mat.shader=shader;
            mat.renderQueue=name=="GlassBottle"?3100:3000;mat.enableInstancing=true;EditorUtility.SetDirty(mat);AssetDatabase.SaveAssets();
        }
        [MenuItem("Junkyard Rocket Club/Rebuild glass and liquid Shader Graphs")]
        public static void Build()
        {
            Begin("GlassBottle",false);
            var tint=Property("Color","Glass tint","_GlassTint",new Color(.60f,.86f,.81f,1));ToBlock(tint,0,"BaseColor");
            ToBlock(Scalar("Polished PET finish","_GlassSmoothness",.90f),0,"Smoothness");
            var fresnel=Node("FresnelNode",-400,20);Connect(Scalar("Edge falloff","_EdgePower",3),0,fresnel,2);
            var edge=Node("MultiplyNode",-130,20);Connect(fresnel,3,edge,0);Connect(Scalar("Edge opacity","_EdgeOpacity",.30f),0,edge,1);
            var opacity=Node("AddNode",100,20);Connect(edge,2,opacity,0);Connect(Scalar("Clear wall opacity","_GlassOpacity",.08f),0,opacity,1);var fade=Node("OneMinusNode",90,400);Connect(Scalar("Breakup fade","_Dissolve",0),0,fade,0);
            var alpha=Node("MultiplyNode",320,60);Connect(opacity,2,alpha,0);Connect(fade,1,alpha,1);ToBlock(alpha,2,"Alpha");
            var glow=Node("MultiplyNode",100,220);Connect(fresnel,3,glow,0);Connect(Property("Color","Soft rim reflection","_RimColor",new Color(.08f,.19f,.22f,1)),0,glow,1);ToBlock(glow,2,"Emission");Save("GlassBottle");
            Begin("BottleWater",true);
            var function=Node("CustomFunctionNode",-180,100);Set(function,"functionName","ClubWater");Set(function,"functionSource",AssetDatabase.AssetPathToGUID("Assets/JunkyardRocketClub/Shaders/ClubLiquid.hlsl"));
            AddSlot(function,0,"P",3,false);AddSlot(function,1,"Time",1,false);AddSlot(function,2,"Tint",3,false);AddSlot(function,3,"Top",1,false);AddSlot(function,4,"Slosh",2,false);AddSlot(function,5,"Radius",1,false);AddSlot(function,6,"Surface",1,false);AddSlot(function,7,"Wave",1,false);
            AddSlot(function,8,"Color",3,true);AddSlot(function,9,"Alpha",1,true);AddSlot(function,10,"Normal",3,true);AddSlot(function,11,"Backdrop",3,false);
            var position=Node("PositionNode",-720,-220);EnumSet(position,"space","Object");Connect(position,0,function,0);
            var time=Node("TimeNode",-720,-60);Connect(time,0,function,1);
            Connect(Property("Color","Water colour","_WaterTint",new Color(.04f,.55f,.72f,1)),0,function,2);
            Connect(Scalar("Waterline height (metres)","_LiquidTop",0),0,function,3);
            Connect(Property("Vector2","Inertial slosh","_Slosh",Vector4.zero),0,function,4);
            Connect(Scalar("Bottle internal radius","_Radius",.06f),0,function,5);
            Connect(Scalar("Surface or volume","_IsSurface",0),0,function,6);
            Connect(Scalar("Ripple strength","_WaveStrength",.001f),0,function,7);
            var screen=Node("ScreenPositionNode",-700,-530);
            var normal=Node("NormalVectorNode",-700,-370);EnumSet(normal,"space","View");
            var bend=Node("MultiplyNode",-430,-370);Connect(normal,0,bend,0);Connect(Scalar("Subtle water refraction","_Refraction",.008f),0,bend,1);
            var offset=Node("AddNode",-180,-400);Connect(screen,0,offset,0);Connect(bend,2,offset,1);
            var scene=Node("SceneColorNode",40,-400);Connect(offset,2,scene,0);Connect(scene,1,function,11);
            ToBlock(function,8,"BaseColor");var waterFade=Node("OneMinusNode",120,400);Connect(Scalar("Breakup fade","_Dissolve",0),0,waterFade,0);var waterAlpha=Node("MultiplyNode",340,40);Connect(function,9,waterAlpha,0);Connect(waterFade,1,waterAlpha,1);ToBlock(waterAlpha,2,"Alpha");ToBlock(function,10,"NormalTS");ToBlock(Scalar("Glossy water surface","_WaterSmoothness",.82f),0,"Smoothness");ToBlock(Scalar("Clip empty bottle","_Clip",.01f),0,"AlphaClipThreshold");Save("BottleWater");
        }
        static void AddSlot(object node,int id,string name,int channels,bool output)
        {
            var type=T(SG+"Vector"+channels+"MaterialSlot");var constructor=type.GetConstructors(Flags).First(c=>c.GetParameters().Length>=6&&c.GetParameters()[0].ParameterType==typeof(int));
            var parameters=constructor.GetParameters();var args=new object[parameters.Length];
            for(int i=0;i<args.Length;i++)args[i]=parameters[i].HasDefaultValue?parameters[i].DefaultValue:parameters[i].ParameterType.IsValueType?Activator.CreateInstance(parameters[i].ParameterType):null;
            args[0]=id;args[1]=name;args[2]=name;args[3]=Enum.Parse(parameters[3].ParameterType,output?"Output":"Input");args[4]=channels==1?(object)0f:channels==2?(object)Vector2.zero:Vector3.zero;
            var slot=constructor.Invoke(args);Call(node,"AddSlot",slot,true,true);
        }
    }
}
#endif
