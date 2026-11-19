using UnityEngine;
using XRObserver;
namespace XRObserver.Samples
{
    // Optional sample: call from your existing UI/placement flow. No auto-start.
    public sealed class ObserverApplicationIntegration:MonoBehaviour
    {
        public ObserverHost host;public ObserverViewer viewer;
        public async void StartObservation(){try{await host.StartHosting();Debug.Log(host.Invite);}catch(System.Exception e){Debug.LogWarning(e.Message);}}
        public async void ConnectViewer(string invite){try{await viewer.Connect(invite);}catch(System.Exception e){Debug.LogWarning(e.Message);}}
    }
}
