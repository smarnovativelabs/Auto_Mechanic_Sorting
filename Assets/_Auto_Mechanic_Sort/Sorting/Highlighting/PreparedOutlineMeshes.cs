using System;
using System.Collections.Generic;
using UnityEngine;

namespace IAmJanitor.Rendering.Highlighting
{
    // Editor-baked normals, shared by all instances. Imported meshes remain GPU-only.
    public sealed class PreparedOutlineMeshes : ScriptableObject
    {
        [Serializable] public struct Entry { public Mesh source, outline; }
        public Entry[] entries = Array.Empty<Entry>();
        static Dictionary<Mesh, Mesh> lookup;
        public static Mesh Find(Mesh source)
        {
            if (!source) return null;
            if (lookup == null)
            {
                lookup = new Dictionary<Mesh, Mesh>();
                var asset = Resources.Load<PreparedOutlineMeshes>("PreparedOutlineMeshes");
                if (asset) foreach (var entry in asset.entries)
                    if (entry.source && entry.outline) lookup[entry.source] = entry.outline;
            }
            return lookup.TryGetValue(source, out var mesh) ? mesh : null;
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { lookup = null; }
    }
}
