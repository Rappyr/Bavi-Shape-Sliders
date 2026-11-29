using System.Collections.Generic;
using UnityEngine;

namespace BaviShapeSliders
{
    /// <summary>
    /// Which meshes belong together. The avatar of an object is its topmost ancestor with a VRChat avatar
    /// descriptor, else its topmost ancestor with an Animator, else the top of its hierarchy. An outfit placed
    /// under the avatar keeps its own Animator, so the nearest Animator would be the outfit's: the topmost one is
    /// the avatar's. The descriptor is found by its type's name, so the package needs no VRChat SDK.
    /// </summary>
    public static class AvatarScope
    {
        public static Transform FindRoot(Transform start)
        {
            if (start == null) return null;
            Transform descriptorRoot = null, animatorRoot = null;
            for (Transform t = start; t != null; t = t.parent)
            {
                if (HasAvatarDescriptor(t)) descriptorRoot = t;
                if (t.GetComponent<Animator>() != null) animatorRoot = t;
            }
            if (descriptorRoot != null) return descriptorRoot;
            if (animatorRoot != null) return animatorRoot;
            return start.root;
        }

        static bool HasAvatarDescriptor(Transform t)
        {
            foreach (var c in t.GetComponents<Component>())
            {
                if (c == null) continue;   // a missing script
                string n = c.GetType().Name;
                if (n == "VRCAvatarDescriptor" || n == "VRC_AvatarDescriptor") return true;
            }
            return false;
        }

        /// <summary>Every skinned mesh renderer under the root (inactive ones too) whose mesh has shapes, in hierarchy order.</summary>
        public static List<SkinnedMeshRenderer> Renderers(Transform root)
        {
            var list = new List<SkinnedMeshRenderer>();
            if (root == null) return list;
            foreach (var r in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (r == null) continue;
                Mesh m = r.sharedMesh;
                if (m != null && m.blendShapeCount > 0) list.Add(r);
            }
            return list;
        }

        /// <summary>The renderer's path under the root, for labels ("Outfit/Shirt"); the renderer's name when it is the root.</summary>
        public static string PathUnder(Transform root, Transform t)
        {
            if (t == null) return string.Empty;
            if (root == null || t == root) return t.name;
            var parts = new List<string>();
            for (Transform x = t; x != null && x != root; x = x.parent) parts.Add(x.name);
            parts.Reverse();
            return string.Join("/", parts);
        }
    }
}
