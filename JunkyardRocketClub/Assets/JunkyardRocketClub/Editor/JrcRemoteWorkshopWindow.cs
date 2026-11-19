#if UNITY_EDITOR
using System;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using PhantomLab.Remote;
using PhantomLab.Remote.Native;
using UnityEditor;
using UnityEngine;
using RemoteSettings=PhantomLab.Remote.RemoteSettings;

namespace JunkyardRocketClub.Editor
{
    public sealed class JrcRemoteWorkshopWindow : EditorWindow
    {
        readonly RemoteSettings settings=new RemoteSettings{eyeWidth=640,eyeHeight=400,bitrateMbps=6};
        string error;
        JrcRemoteWorkshopHost adapter;
        Texture2D pairingQr;
        string qrKey,qrAddress;
        double nextQr;
        Vector2 scroll;
        [MenuItem("Junkyard Rocket Club/XR Remote/Mac host")]
        public static void Open(){var window=GetWindow<JrcRemoteWorkshopWindow>("XR Remote");window.minSize=new Vector2(380,640);}
        void OnInspectorUpdate()=>Repaint();
        void OnGUI()
        {
            if(!EditorApplication.isPlaying){ClearQr();EditorGUILayout.HelpBox("在现有 XR 工坊场景进入 Play Mode 后启动主机。",MessageType.Info);return;}
            adapter=FindAnyObjectByType<JrcRemoteWorkshopHost>();
            if(!adapter||!adapter.Host)
            {
                ClearQr();
                settings.eyeWidth=EditorGUILayout.IntField("画面宽度",settings.eyeWidth);settings.eyeHeight=EditorGUILayout.IntField("画面高度",settings.eyeHeight);
                settings.bitrateMbps=EditorGUILayout.IntField("码率 Mbps",settings.bitrateMbps);
                if(GUILayout.Button("启动 XR Remote 主机"))
                {
                    try
                    {
                        settings.Validate();var rig=FindAnyObjectByType<WorkshopRig>();
                        var go=new GameObject("XR Remote workshop adapter");adapter=go.AddComponent<JrcRemoteWorkshopHost>();
                        try{adapter.Begin(rig,settings);}catch{Destroy(go);throw;}
                        error=null;
                    }
                    catch(Exception e){error=e.Message;}
                }
            }
            else
            {
                scroll=EditorGUILayout.BeginScrollView(scroll);
                var host=adapter.Host;EditorGUILayout.LabelField("状态",host.State.ToString());
                DrawPairingQr(host);
                EditorGUILayout.LabelField("配对码",host.PairingCode,EditorStyles.boldLabel);
                EditorGUILayout.LabelField("主机指纹",host.Fingerprint.Substring(0,12));
                if(host.StreamWidth>0)EditorGUILayout.LabelField("协商后分辨率",host.StreamWidth+" × "+host.StreamHeight);
                foreach(string address in Addresses())
                {
                    EditorGUILayout.SelectableLabel(host.Invite(address),EditorStyles.textField,GUILayout.Height(36));
                    if(GUILayout.Button("复制邀请 "+address))EditorGUIUtility.systemCopyBuffer=host.Invite(address);
                }
                EditorGUILayout.LabelField("编码 FPS",host.EncodedFps.ToString("F1"));EditorGUILayout.LabelField("编码器",host.Encoder);EditorGUILayout.LabelField(new GUIContent("编码链路耗时",host.Timing.ToString()),new GUIContent(host.EncodeMilliseconds.ToString("F2")+" ms",host.Timing.ToString()));
                if(!string.IsNullOrEmpty(host.Error))EditorGUILayout.HelpBox(host.Error,MessageType.Error);
                if(GUILayout.Button("停止 XR Remote 主机")){adapter.End();Destroy(adapter.gameObject);adapter=null;}
                EditorGUILayout.EndScrollView();
            }
            if(!string.IsNullOrEmpty(error))EditorGUILayout.HelpBox(error,MessageType.Error);
        }
        void DrawPairingQr(NativeRemoteHost host)
        {
            if(host.State==RemoteState.Connected){ClearQr();return;}
            var addresses=Addresses();
            if(addresses.Length==0){EditorGUILayout.HelpBox("没有可用于扫码连接的局域网 IPv4 地址。",MessageType.Warning);ClearQr();return;}
            int index=Array.IndexOf(addresses,qrAddress);if(index<0)index=0;
            index=EditorGUILayout.Popup("扫码连接地址",index,addresses);qrAddress=addresses[index];
            string key=host.Invite(qrAddress)+host.PairingCode;
            if(pairingQr==null||key!=qrKey||EditorApplication.timeSinceStartup>=nextQr)
            {
                ClearQr();pairingQr=RemoteQrCode.Encode(RemoteQrInvite.Create(host.Invite(qrAddress),host.PairingCode).ToString());
                qrKey=key;nextQr=EditorApplication.timeSinceStartup+120;
            }
            float size=Mathf.Clamp(position.width-36,128,512);
            var area=GUILayoutUtility.GetRect(size,size,GUILayout.ExpandWidth(true));
            GUI.DrawTexture(new Rect(area.center.x-size*.5f,area.y,size,size),pairingQr,ScaleMode.StretchToFill);
        }
        void ClearQr(){if(pairingQr)DestroyImmediate(pairingQr);pairingQr=null;qrKey=null;}
        void OnDisable()=>ClearQr();
        static string[] Addresses()
        {
            try{return NetworkInterface.GetAllNetworkInterfaces().Where(n=>n.OperationalStatus==OperationalStatus.Up&&n.NetworkInterfaceType!=NetworkInterfaceType.Loopback)
                .OrderByDescending(n=>n.Name.StartsWith("en",StringComparison.Ordinal)&&n.GetIPProperties().GatewayAddresses.Any(g=>!g.Address.Equals(IPAddress.Any)))
                .ThenByDescending(n=>n.Name.StartsWith("en",StringComparison.Ordinal))
                .ThenByDescending(n=>n.NetworkInterfaceType==NetworkInterfaceType.Ethernet||n.NetworkInterfaceType==NetworkInterfaceType.Wireless80211)
                .SelectMany(n=>n.GetIPProperties().UnicastAddresses).Select(a=>a.Address).Where(a=>a.AddressFamily==AddressFamily.InterNetwork&&!IPAddress.IsLoopback(a)&&
                    !a.ToString().StartsWith("169.254.",StringComparison.Ordinal)&&!a.ToString().StartsWith("198.18.",StringComparison.Ordinal)).Select(a=>a.ToString()).Distinct().ToArray();}
            catch{return new[]{"127.0.0.1"};}
        }
    }
}
#endif
