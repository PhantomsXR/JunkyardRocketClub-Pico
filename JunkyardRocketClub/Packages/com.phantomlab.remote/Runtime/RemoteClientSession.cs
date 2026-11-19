using System.Threading.Tasks;
using UnityEngine;

namespace PhantomLab.Remote
{
    public enum RemoteState { Stopped, Pairing, Negotiating, Connected, Failed }
    public abstract class RemoteClientSession : MonoBehaviour
    {
        public abstract RemoteState State {get;protected set;}
        public abstract string Error {get;protected set;}
        public abstract Task Connect(Camera camera,Transform trackingOrigin,string invite,string code);
        public abstract void Disconnect();
    }
}
