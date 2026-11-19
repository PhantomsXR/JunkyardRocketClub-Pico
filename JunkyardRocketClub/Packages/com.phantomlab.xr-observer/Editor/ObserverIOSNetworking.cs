using System.IO;
using System.Linq;
using System.Xml.Linq;
using UnityEditor;
using UnityEditor.Callbacks;
namespace XRObserver.Editor
{
    public static class ObserverIOSNetworking
    {
        // Explicit helper for projects that add host/viewer components at runtime.
        // Merely installing the package does not change permissions or XR loaders.
        public static void ConfigureExport(string output)
        {
            string path=Path.Combine(output,"Info.plist");var doc=XDocument.Load(path);var dict=doc.Root.Element("dict");
            XElement Value(string key)=>dict.Elements("key").FirstOrDefault(e=>e.Value==key)?.ElementsAfterSelf().FirstOrDefault();
            var services=Value("NSBonjourServices");if(services==null){services=new XElement("array");dict.Add(new XElement("key","NSBonjourServices"),services);}
            if(!services.Elements("string").Any(s=>s.Value==Discovery.ObserverDiscovery.ServiceType))services.Add(new XElement("string",Discovery.ObserverDiscovery.ServiceType));
            if(Value("NSLocalNetworkUsageDescription")==null)dict.Add(new XElement("key","NSLocalNetworkUsageDescription"),new XElement("string","Connect to an XR application on the same local network for read-only observation."));
            doc.Save(path);
        }
    }
}
