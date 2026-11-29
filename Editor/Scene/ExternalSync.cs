using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace BaviShapeSliders
{
    /// <summary>
    /// Shapes another tool already drives. Modular Avatar's Blendshape Sync copies a shape from a reference mesh
    /// onto its own mesh on every editor tick (and copies the animations at build), so a value written here would be
    /// put back at once. With ⚙ Settings ▸ Leave MA-synced shapes on (off by default), such shapes are left to it: they
    /// are not synced, and a slider for one is grayed with the reason. Found by the component's type name and its
    /// serialized fields, so the package needs no Modular Avatar. The component and its edit-mode copy are the same in
    /// Modular Avatar 1.18.7 and 1.19.0 (tested with both).
    /// </summary>
    public static class ExternalSync
    {
        public const string BlendshapeSyncType = "ModularAvatarBlendshapeSync";

        /// <summary>The local shape names the renderer's Blendshape Sync components drive (empty when none).</summary>
        public static HashSet<string> DrivenNames(SkinnedMeshRenderer renderer)
        {
            var names = new HashSet<string>();
            if (renderer == null) return names;
            foreach (var c in renderer.GetComponents<Component>())
            {
                if (c == null || c.GetType().Name != BlendshapeSyncType) continue;
                try
                {
                    var so = new SerializedObject(c);
                    SerializedProperty bindings = so.FindProperty("Bindings");
                    if (bindings == null || !bindings.isArray) continue;
                    for (int i = 0; i < bindings.arraySize; i++)
                    {
                        SerializedProperty b = bindings.GetArrayElementAtIndex(i);
                        string reference = b.FindPropertyRelative("Blendshape")?.stringValue;
                        string local = b.FindPropertyRelative("LocalBlendshape")?.stringValue;
                        string name = string.IsNullOrWhiteSpace(local) ? reference : local;
                        if (!string.IsNullOrEmpty(name)) names.Add(name);
                    }
                }
                catch (System.Exception) { /* a changed component: treat as driving nothing */ }
            }
            return names;
        }
    }
}
