using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace BaviShapeSliders
{
    /// <summary>
    /// Which clips the Clips window lists for a mesh: the clips <b>this avatar uses</b> that key a shape of the mesh (the
    /// owner, 2026-12-21: a project holds several bases and every base has a "Body"; other bases' blinks only confuse), and
    /// the clips of a tool kept on an object beside the avatar that points at it (FaceEmo).
    ///
    /// Kept cheap, since a base can use hundreds of clips that key hundreds of shapes each:
    /// - the avatar's clips come from Unity's native dependency walk (every reference of every component: its descriptor's controllers, Merge
    ///   Animator, VRCFury, an Animator; a controller's states and blend trees), not from walking scripts' fields;
    /// - a clip is matched by its curve names only (no curve is read), against the mesh's shape names in a hash set;
    /// - each clip's curve names, and its key frame count, are kept until the clip changes (its dirty count or file);
    /// - the key frame count is read only for a clip whose row is drawn.
    /// The window's search reaches the rest of the project by name, only when something is typed.
    /// </summary>
    public static class ClipIndex
    {
        /// <summary>A clip that keys the mesh.</summary>
        public sealed class Entry
        {
            public AnimationClip Clip;
            public string Name;
            public string AssetPath;
        }

        sealed class Known
        {
            public int Dirty;
            public long Version;
            public (string path, string shape)[] Shapes;
            public int KeyFrames = -1;
        }

        static readonly Dictionary<int, Known> Cache = new Dictionary<int, Known>();

        /// <summary>Raised by <see cref="ClipAssetWatcher"/> when a clip or controller file changed: cached answers are read again.</summary>
        public static long Version { get; private set; }

        /// <summary>Raised when <see cref="Version"/> goes up: the Clips window reads its clip and list again.</summary>
        internal static event System.Action VersionChanged;

        internal static void Changed()
        {
            Version++;
            VersionChanged?.Invoke();
        }

        /// <summary>
        /// The clips the avatar under <paramref name="avatarRoot"/> uses that key a shape of <paramref name="renderer"/>
        /// (at its path under the avatar root, or under one of its parents: an outfit-relative clip), sorted by name.
        /// </summary>
        public static List<Entry> ClipsFor(SkinnedMeshRenderer renderer, Transform avatarRoot)
        {
            var result = new List<Entry>();
            if (renderer == null || renderer.sharedMesh == null || avatarRoot == null) return result;
            var candidatePaths = new HashSet<string> { ClipShapes.PathOf(avatarRoot, renderer.transform) };
            for (Transform p = renderer.transform.parent; p != null && p != avatarRoot; p = p.parent)
                candidatePaths.Add(ClipShapes.PathOf(p, renderer.transform));
            Mesh mesh = renderer.sharedMesh;
            var names = new HashSet<string>();
            for (int i = 0; i < mesh.blendShapeCount; i++) names.Add(mesh.GetBlendShapeName(i));

            foreach (AnimationClip clip in AvatarClips(avatarRoot))
            {
                bool match = false;
                foreach (var (path, shape) in Of(clip).Shapes)
                    if (candidatePaths.Contains(path) && names.Contains(shape)) { match = true; break; }
                // A path from an outfit can be another mesh's from the avatar (two meshes named "Body"): RootFor decides.
                if (match && !KeysAt(clip, ClipShapes.PathFor(clip, avatarRoot, renderer), names)) match = false;
                if (match) result.Add(new Entry { Clip = clip, Name = clip.name, AssetPath = AssetDatabase.GetAssetPath(clip) });
            }
            result.Sort((a, b) => string.Compare(a.Name, b.Name, System.StringComparison.OrdinalIgnoreCase));
            return result;
        }

        static bool KeysAt(AnimationClip clip, string path, HashSet<string> names)
        {
            foreach (var (p, shape) in Of(clip).Shapes) if (p == path && names.Contains(shape)) return true;
            return false;
        }

        /// <summary>The clip's key frame count over its shape curves (read once per change of the clip).</summary>
        public static int KeyFrames(AnimationClip clip)
        {
            if (clip == null) return 1;
            Known k = Of(clip);
            if (k.KeyFrames < 0) k.KeyFrames = ClipShapes.KeyTimes(clip).Count;
            return k.KeyFrames;
        }

        /// <summary>The clip's shape curves (path and name), kept until the clip changes.</summary>
        static Known Of(AnimationClip clip)
        {
            int id = clip.GetInstanceID(), dirty = EditorUtility.GetDirtyCount(clip);
            if (Cache.TryGetValue(id, out Known k) && k.Dirty == dirty && k.Version == Version) return k;
            var list = new List<(string, string)>();
            foreach (var b in AnimationUtility.GetCurveBindings(clip))
                if (ClipShapes.IsShapeBinding(b)) list.Add((b.path, ClipShapes.ShapeName(b)));
            k = new Known { Dirty = dirty, Version = Version, Shapes = list.ToArray() };
            Cache[id] = k;
            return k;
        }

        /// <summary>
        /// Every clip the avatar uses: Unity's dependency walk (every reference of every component, whatever tool made it;
        /// a controller's motions included), clips only, of
        /// - the avatar itself (its descriptor's layers, Modular Avatar, VRCFury, an Animator, anything under it), and
        /// - each object of the scene outside any avatar whose references reach this avatar: a tool that keeps its setup
        ///   on an object of its own beside the avatar (FaceEmo, expression tools). Another avatar is never walked, so its
        ///   clips are not listed.
        /// </summary>
        public static HashSet<AnimationClip> AvatarClips(Transform avatarRoot)
        {
            var clips = new HashSet<AnimationClip>();
            if (avatarRoot == null) return clips;
            Collect(EditorUtility.CollectDependencies(new Object[] { avatarRoot.gameObject }), clips);
            if (!avatarRoot.gameObject.scene.IsValid()) return clips;   // a prefab file: no scene, nothing beside it
            foreach (GameObject root in avatarRoot.gameObject.scene.GetRootGameObjects())
            {
                if (root == null || avatarRoot.IsChildOf(root.transform) || IsAvatar(root.transform)) continue;
                // An object with no script (lights, cameras, an environment's meshes) holds no tool's setup.
                MonoBehaviour[] scripts = root.GetComponentsInChildren<MonoBehaviour>(true);
                if (scripts.Length == 0 || !PointsAt(scripts, avatarRoot)) continue;
                Collect(EditorUtility.CollectDependencies(new Object[] { root }), clips);
            }
            return clips;
        }

        static void Collect(Object[] deps, HashSet<AnimationClip> clips)
        {
            foreach (Object o in deps)
                if (o is AnimationClip clip && !clip.name.StartsWith("__preview__")) clips.Add(clip);
        }

        /// <summary>
        /// True when a script's field points at an object of <paramref name="avatarRoot"/>'s hierarchy (FaceEmo's object
        /// at its avatar's descriptor). Unity's dependency walk lists assets, not the scene objects a field points at, so the
        /// fields are read here; only the scripts of objects beside the avatars, which are few.
        /// </summary>
        static bool PointsAt(MonoBehaviour[] scripts, Transform avatarRoot)
        {
            foreach (var s in scripts)
            {
                if (s == null) continue;
                SerializedProperty p = new SerializedObject(s).GetIterator();
                while (p.Next(true))
                {
                    if (p.propertyType != SerializedPropertyType.ObjectReference) continue;
                    Object o = p.objectReferenceValue;
                    Transform t = o is Component c ? c.transform : o is GameObject g ? g.transform : null;
                    if (t != null && t.IsChildOf(avatarRoot)) return true;
                }
            }
            return false;
        }

        /// <summary>A scene root that is an avatar of its own (a VRChat descriptor, or an Animator on it): not walked.</summary>
        static bool IsAvatar(Transform root) => root.GetComponent<Animator>() != null || HasDescriptor(root);

        static bool HasDescriptor(Transform t)
        {
            foreach (var c in t.GetComponents<Component>())
                if (c != null && (c.GetType().Name == "VRCAvatarDescriptor" || c.GetType().Name == "VRC_AvatarDescriptor")) return true;
            return false;
        }

        /// <summary>Project clips whose name matches the search, for "Other Clips" (model files' clips too). At most <paramref name="most"/>.</summary>
        public static List<AnimationClip> Search(string query, int most = 40)
        {
            var list = new List<AnimationClip>();
            var search = new ShapeSearch(query);
            if (search.IsEmpty) return list;
            // Unity's own name search narrows thousands of clips first; only its finds are loaded and checked word by word.
            var seen = new HashSet<string>();
            foreach (string guid in AssetDatabase.FindAssets(query.Trim() + " t:AnimationClip"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!seen.Add(path)) continue;
                Object[] found = path.EndsWith(".anim", System.StringComparison.OrdinalIgnoreCase)
                    ? new Object[] { AssetDatabase.LoadAssetAtPath<AnimationClip>(path) }
                    : AssetDatabase.LoadAllAssetRepresentationsAtPath(path);
                foreach (Object o in found)
                {
                    if (!(o is AnimationClip clip) || clip.name.StartsWith("__preview__")) continue;
                    if (!search.Matches(clip.name)) continue;
                    list.Add(clip);
                    if (list.Count >= most) return list;
                }
            }
            return list;
        }
    }
}
