using System;
using UnityEngine;

namespace JunkyardRocketClub
{
    // Baked visual-only derivatives of the official native hand meshes. The
    // live rig still supplies every bone, pose, interactor and collider.
    public sealed class XRHandVisualMeshes:ScriptableObject
    {
        [Serializable]public struct Entry {public Mesh source,visual;}
        public Entry[] entries=Array.Empty<Entry>();
        public Mesh Resolve(Mesh source)
        {foreach(var entry in entries)if(entry.source==source&&entry.visual)return entry.visual;return source;}
    }
}
