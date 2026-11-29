using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace BaviShapeSliders
{
    /// <summary>
    /// The avatar's meshes in groups, for the follow list, as Bavi-Geometry's mesh picker groups them: the avatar's own
    /// meshes first, then each prefab instance under the avatar (an outfit), else each child of the avatar. A mesh
    /// belongs to the highest prefab instance between it and the avatar; with none, to the avatar's own group when it
    /// is part of the avatar's own prefab instance (its model's meshes) or right under the avatar, else to the avatar's
    /// child it is under.
    /// </summary>
    public static class MeshGroups
    {
        public enum Kind { Avatar = 0, Prefab = 1, Child = 2 }

        public sealed class Group
        {
            public Kind Kind;
            public string Title;
            /// <summary>The object the group stands for (the avatar, a prefab instance's root, a child of the avatar).</summary>
            public Transform Anchor;
            public readonly List<SkinnedMeshRenderer> Meshes = new List<SkinnedMeshRenderer>();
            /// <summary>Stays the same while the hierarchy does: for remembering whether the group is open.</summary>
            public string Key => Kind + ":" + (Anchor != null ? Anchor.GetInstanceID() : 0);
        }

        public static List<Group> Build(Transform root, IEnumerable<SkinnedMeshRenderer> meshes)
        {
            var groups = new List<Group>();
            var byAnchor = new Dictionary<Transform, Group>();
            Group own = null;
            bool rootIsPrefab = root != null && PrefabUtility.IsPartOfPrefabInstance(root.gameObject);
            foreach (var r in meshes)
            {
                if (r == null) continue;
                Transform anchor = AnchorOf(r.transform, root, rootIsPrefab, out Kind kind);
                Group g;
                if (kind == Kind.Avatar)
                {
                    if (own == null) own = new Group { Kind = Kind.Avatar, Title = root != null ? root.name : r.transform.root.name, Anchor = root };
                    g = own;
                }
                else if (!byAnchor.TryGetValue(anchor, out g))
                {
                    g = new Group { Kind = kind, Title = anchor.name, Anchor = anchor };
                    byAnchor[anchor] = g;
                    groups.Add(g);
                }
                g.Meshes.Add(r);
            }
            if (own != null) groups.Insert(0, own);
            return groups;
        }

        static Transform AnchorOf(Transform mesh, Transform root, bool rootIsPrefab, out Kind kind)
        {
            // The highest prefab instance root strictly between the mesh and the avatar.
            Transform prefab = null;
            for (Transform t = mesh; t != null && t != root; t = t.parent)
                if (PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject)) prefab = t;
            if (prefab != null) { kind = Kind.Prefab; return prefab; }

            // The avatar's own: for a prefab avatar, the meshes of its own prefab instance (its model's); an object added
            // under it is not part of the instance, so it is grouped by the child it is under. For an avatar that is
            // not a prefab (an unpacked model), the meshes right under it.
            bool own = root == null || !mesh.IsChildOf(root) ||
                       (rootIsPrefab
                           ? PrefabUtility.IsPartOfPrefabInstance(mesh.gameObject) &&
                             PrefabUtility.GetOutermostPrefabInstanceRoot(mesh.gameObject) == root.gameObject
                           : mesh.parent == root);
            if (own)
            {
                kind = Kind.Avatar;
                return root;
            }
            Transform child = mesh;
            while (child.parent != null && child.parent != root) child = child.parent;
            kind = Kind.Child;
            return child;
        }
    }
}
