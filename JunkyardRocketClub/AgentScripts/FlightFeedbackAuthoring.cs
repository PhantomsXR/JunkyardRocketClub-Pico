using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using JunkyardRocketClub;

public static class FlightFeedbackAuthoring
{
    public static string Run()
    {
        if(EditorApplication.isPlaying)throw new System.Exception("Stop Play first.");
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        const string root="Assets/JunkyardRocketClub/";
        var assets=AssetDatabase.LoadAssetAtPath<WorkshopAssets>(root+"Data/WorkshopAssets.asset");var entries=assets.references.ToList();
        foreach(var path in Directory.GetFiles(root+"Audio","*.wav"))
        {
            var importer=(AudioImporter)AssetImporter.GetAtPath(path);importer.forceToMono=true;
            var settings=importer.defaultSampleSettings;settings.compressionFormat=AudioCompressionFormat.PCM;settings.loadType=AudioClipLoadType.DecompressOnLoad;settings.sampleRateSetting=AudioSampleRateSetting.PreserveSampleRate;importer.defaultSampleSettings=settings;importer.SaveAndReimport();
            string key="Audio/"+Path.GetFileNameWithoutExtension(path);entries.RemoveAll(e=>e.key==key);entries.Add(new WorkshopAssets.Entry{key=key,asset=AssetDatabase.LoadAssetAtPath<AudioClip>(path)});
        }
        string tp=root+"Art/Textures/FlightMist.asset";var texture=AssetDatabase.LoadAssetAtPath<Texture2D>(tp);
        if(!texture){texture=new Texture2D(64,64,TextureFormat.RGBA32,false);texture.name="Soft aerated spray";texture.wrapMode=TextureWrapMode.Clamp;texture.filterMode=FilterMode.Bilinear;
            var pixels=new Color[4096];for(int y=0;y<64;y++)for(int x=0;x<64;x++){float r=new Vector2((x-31.5f)/31.5f,(y-31.5f)/31.5f).magnitude;pixels[y*64+x]=new Color(1,1,1,Mathf.Pow(Mathf.Clamp01(1-r*r),2));}texture.SetPixels(pixels);texture.Apply();AssetDatabase.CreateAsset(texture,tp);}
        string mp=root+"Art/Materials/FlightMist.mat";var material=AssetDatabase.LoadAssetAtPath<Material>(mp);
        if(!material){material=new Material(AssetDatabase.LoadAssetAtPath<Material>(root+"Art/Materials/WaterMist.mat"));AssetDatabase.CreateAsset(material,mp);}
        material.SetTexture("_BaseMap",texture);material.SetFloat("_Cull",0);EditorUtility.SetDirty(material);
        entries.RemoveAll(e=>e.key=="Materials/FlightMist");entries.Add(new WorkshopAssets.Entry{key="Materials/FlightMist",asset=material});
        assets.references=entries.ToArray();EditorUtility.SetDirty(assets);AssetDatabase.SaveAssets();return "Audio bank imported as mono PCM; flight mist material and catalog references saved.";
    }
}
