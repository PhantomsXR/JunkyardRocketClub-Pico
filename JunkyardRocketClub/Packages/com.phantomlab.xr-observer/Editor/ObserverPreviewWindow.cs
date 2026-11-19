using System;
using UnityEditor;
using UnityEngine;
namespace XRObserver.Editor
{
    // Editor controls only. The package never installs an in-headset menu.
    public sealed class ObserverPreviewWindow:EditorWindow
    {
        string invite="",password="",status="Enter Play Mode in the isolated example scene";bool animate;double previous;
        [MenuItem("XR Observer/Preview controls")]
        public static void Open()=>GetWindow<ObserverPreviewWindow>("XR Observer");
        async void Host()
        {
            try{var host=FindObjectOfType<ObserverHost>();if(!host)throw new InvalidOperationException("No ObserverHost in this scene");await host.StartHosting(password);invite=host.Invite;status="Hosting";}catch(Exception e){status=e.Message;}Repaint();
        }
        async void Connect()
        {
            try{var viewer=FindObjectOfType<ObserverViewer>();if(!viewer)throw new InvalidOperationException("No ObserverViewer in this scene");await viewer.Connect(invite,password);status="Connecting";}catch(Exception e){status=e.Message;}Repaint();
        }
        void OnGUI()
        {
            EditorGUILayout.HelpBox(status,MessageType.Info);invite=EditorGUILayout.TextField("Invite",invite);password=EditorGUILayout.PasswordField("Password",password);
            using(new EditorGUI.DisabledScope(!EditorApplication.isPlaying))
            {
                if(GUILayout.Button("Start host"))Host();if(GUILayout.Button("Connect viewer"))Connect();
                animate=EditorGUILayout.Toggle("Animate source",animate);
                if(GUILayout.Button("Disconnect")){FindObjectOfType<ObserverViewer>()?.Disconnect();FindObjectOfType<ObserverHost>()?.StopHosting();status="Disconnected";}
            }
        }
        void Update()
        {
            var now=EditorApplication.timeSinceStartup;float dt=(float)Math.Min(.05,now-previous);previous=now;if(!EditorApplication.isPlaying)return;
            if(animate){var entity=FindObjectOfType<ObservableEntity>();if(entity)entity.transform.Rotate(Vector3.up,dt*35,Space.World);}
            var viewer=FindObjectOfType<ObserverViewer>();if(viewer&&viewer.Connected)status=viewer.WaitingForReference?"Waiting for shared reference":"Read-only viewer connected";
        }
    }
}
