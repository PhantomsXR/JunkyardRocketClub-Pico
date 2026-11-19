using UnityEngine;
using System;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
namespace XRObserver.Transport
{
    public sealed class ObserverInvite
    {
        public string Address,Pin;public int Port;
        public static string Create(string address,int port,string pin)=>"xrobs://"+address+":"+port+"/"+pin;
        public static ObserverInvite Parse(string text)
        {
            if(!Uri.TryCreate(text?.Trim(),UriKind.Absolute,out var uri)||uri.Scheme!="xrobs"||uri.Port<1||uri.Port>65535||!IPAddress.TryParse(uri.Host,out var ip)||!PrivateV4(ip))throw new ArgumentException("Use the complete local observer invite");
            string pin=uri.AbsolutePath.Trim('/');if(pin.Length!=64||pin.Any(c=>!(c>='a'&&c<='f'||c>='0'&&c<='9')))throw new ArgumentException("Invalid certificate fingerprint");
            return new ObserverInvite{Address=uri.Host,Port=uri.Port,Pin=pin};
        }
        public static bool PrivateV4(IPAddress address)
        {if(address.AddressFamily!=AddressFamily.InterNetwork)return false;var b=address.GetAddressBytes();return b[0]==127||b[0]==10||b[0]==192&&b[1]==168||b[0]==172&&b[1]>=16&&b[1]<=31||b[0]==169&&b[1]==254;}
        public static string LocalAddress()
        {
            try{foreach(var nic in NetworkInterface.GetAllNetworkInterfaces().Where(n=>n.OperationalStatus==OperationalStatus.Up&&n.NetworkInterfaceType!=NetworkInterfaceType.Loopback).OrderByDescending(n=>n.Name=="en0"||n.Name.StartsWith("wlan",StringComparison.OrdinalIgnoreCase)))foreach(var item in nic.GetIPProperties().UnicastAddresses)if(PrivateV4(item.Address)&&!IPAddress.IsLoopback(item.Address))return item.Address.ToString();}catch(NetworkInformationException){}
            return "127.0.0.1";
        }
    }
    [Serializable]internal sealed class ObserverWireMessage
    {
        public string type,applicationId,signature,password,session,error,errorCode;
        public bool supportsCalibration,requestsPhysicalAlignment;
        public ObserverReferenceIdentity reference;public int protocol=ObserverProtocol.Version;public ObserverSnapshot snapshot;public string[] sources;

        // Missing protocol is invalid even if the current wire DTO has defaults for writing.
        public static ObserverWireMessage Parse(string json)
        {
            var message = new ObserverWireMessage { protocol = 0 };
            JsonUtility.FromJsonOverwrite(json, message);
            return message;
        }
    }
}
