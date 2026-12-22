using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace BaviShapeSliders
{
    /// <summary>
    /// A clip's shape keys: reading them for one mesh, its key frames, and writing an edit with the Clips window's frame
    /// rules. Only curves of a Skinned Mesh Renderer's "blendShape.&lt;name&gt;" are read or written; a clip's other
    /// curves (objects turned on and off, materials, transforms) are never touched.
    ///
    /// Key frames are the clip's own key times over all its shape curves; keys on the same frame
    /// count once (a pair keyed at frames 0 and 1 is a "2-frame" clip: two key frames). Writing:
    ///
    /// | Edit with | A shape the clip keys | A shape new to the clip |
    /// |---|---|---|
    /// | All Frames | every key, one value | keyed at every key frame, one value |
    /// | one key frame | its key at that frame only (added if it has none there) | the value at that frame, the mesh's present value at the others |
    ///
    /// Every write is recorded for Undo on the clip.
    /// </summary>
    public static class ClipShapes
    {
        public const string Prefix = "blendShape.";

        /// <summary>The Undo step of saving over a clip.</summary>
        public const string SaveUndoName = "Save as Clip";

        /// <summary>The binding of one shape on the renderer at <paramref name="path"/>.</summary>
        public static EditorCurveBinding Binding(string path, string shape) =>
            EditorCurveBinding.FloatCurve(path ?? string.Empty, typeof(SkinnedMeshRenderer), Prefix + shape);

        public static bool IsShapeBinding(EditorCurveBinding b) =>
            b.type == typeof(SkinnedMeshRenderer) && b.propertyName != null && b.propertyName.StartsWith(Prefix);

        public static string ShapeName(EditorCurveBinding b) => b.propertyName.Substring(Prefix.Length);

        /// <summary>The renderer's path under <paramref name="root"/>, as a clip names it ("" for the root itself).</summary>
        public static string PathOf(Transform root, Transform t) =>
            root == null || t == null ? string.Empty : AnimationUtility.CalculateTransformPath(t, root);

        /// <summary>Every shape binding of the clip.</summary>
        public static List<EditorCurveBinding> ShapeBindings(AnimationClip clip)
        {
            var list = new List<EditorCurveBinding>();
            if (clip == null) return list;
            foreach (var b in AnimationUtility.GetCurveBindings(clip)) if (IsShapeBinding(b)) list.Add(b);
            return list;
        }

        /// <summary>
        /// The object the clip's paths start from, for <paramref name="renderer"/>: the avatar root when the clip keys
        /// shapes on the renderer's path under it; else the nearest parent where one of the clip's shape paths lands on
        /// the renderer (an outfit's clip made relative to the outfit, as Modular Avatar's Merge Animator and VRCFury use
        /// them); else the avatar root (a clip that keys nothing of this mesh yet).
        ///
        /// A path from an outfit can be another mesh's from the avatar root: an outfit that brings a "Body" beside the
        /// avatar's. The clip is then the avatar's, unless something in the outfit uses it.
        /// </summary>
        public static Transform RootFor(AnimationClip clip, Transform avatarRoot, SkinnedMeshRenderer renderer)
        {
            if (renderer == null) return avatarRoot;
            var paths = new HashSet<string>();
            foreach (var b in ShapeBindings(clip)) paths.Add(b.path);
            if (avatarRoot != null && paths.Contains(PathOf(avatarRoot, renderer.transform))) return avatarRoot;
            for (Transform p = renderer.transform.parent; p != null && p != avatarRoot; p = p.parent)
                if (paths.Contains(PathOf(p, renderer.transform)) && !IsAnothers(clip, avatarRoot, p, renderer)) return p;
            return avatarRoot;
        }

        static bool IsAnothers(AnimationClip clip, Transform avatarRoot, Transform outfit, SkinnedMeshRenderer renderer)
        {
            Transform there = avatarRoot != null ? avatarRoot.Find(PathOf(outfit, renderer.transform)) : null;
            if (there == null || there == renderer.transform || there.GetComponent<SkinnedMeshRenderer>() == null) return false;
            return System.Array.IndexOf(EditorUtility.CollectDependencies(new Object[] { outfit.gameObject }), clip) < 0;
        }

        /// <summary>The path the clip uses for <paramref name="renderer"/>: its path under <see cref="RootFor"/>.</summary>
        public static string PathFor(AnimationClip clip, Transform avatarRoot, SkinnedMeshRenderer renderer)
        {
            if (renderer == null) return string.Empty;
            return PathOf(RootFor(clip, avatarRoot, renderer), renderer.transform);
        }

        /// <summary>The clip's shape curves on one path, by shape name.</summary>
        public static Dictionary<string, AnimationCurve> Curves(AnimationClip clip, string path)
        {
            var map = new Dictionary<string, AnimationCurve>();
            if (clip == null) return map;
            foreach (var b in ShapeBindings(clip))
            {
                if (b.path != path) continue;
                AnimationCurve c = AnimationUtility.GetEditorCurve(clip, b);
                if (c != null && c.length > 0) map[ShapeName(b)] = c;
            }
            return map;
        }

        /// <summary>
        /// The clip's key frames over all its shape curves, in seconds; keys on the same frame (less than half a frame
        /// apart) count once. A "2-frame" clip keyed at frames 0 and 1 has two. A clip with no shape key has one: 0.
        /// </summary>
        public static List<float> KeyTimes(AnimationClip clip)
        {
            var times = new List<float>();
            if (clip != null)
                foreach (var b in ShapeBindings(clip))
                {
                    AnimationCurve c = AnimationUtility.GetEditorCurve(clip, b);
                    if (c == null) continue;
                    foreach (var k in c.keys) times.Add(k.time);
                }
            return MergeTimes(times, clip != null && clip.frameRate > 0f ? clip.frameRate : 60f);
        }

        /// <summary>Sorted times with those on the same frame (less than half a frame apart) merged; at least one time (0).</summary>
        public static List<float> MergeTimes(List<float> times, float frameRate)
        {
            times.Sort();
            var merged = new List<float>();
            float gap = 0.5f / frameRate;
            foreach (float t in times)
                if (merged.Count == 0 || t - merged[merged.Count - 1] > gap) merged.Add(t);
            if (merged.Count == 0) merged.Add(0f);
            return merged;
        }

        /// <summary>The index of <paramref name="time"/>'s key frame in <paramref name="keyTimes"/> (the nearest).</summary>
        public static int KeyFrameIndex(IReadOnlyList<float> keyTimes, float time)
        {
            int best = 0;
            for (int i = 1; i < keyTimes.Count; i++)
                if (Mathf.Abs(keyTimes[i] - time) < Mathf.Abs(keyTimes[best] - time)) best = i;
            return best;
        }

        /// <summary>True when the curve's keys do not all hold one value.</summary>
        public static bool Changes(AnimationCurve c)
        {
            if (c == null || c.length < 2) return false;
            float v = c.keys[0].value;
            foreach (var k in c.keys) if (Mathf.Abs(k.value - v) > ShapeRow.MixedTolerance) return true;
            return false;
        }

        /// <summary>True when some shape of the clip changes over it (a blink, a radial menu clip).</summary>
        public static bool AnyChanges(AnimationClip clip)
        {
            foreach (var b in ShapeBindings(clip))
                if (Changes(AnimationUtility.GetEditorCurve(clip, b))) return true;
            return false;
        }

        /// <summary>The clip's shape values on <paramref name="path"/> at <paramref name="time"/>, by shape name.</summary>
        public static Dictionary<string, float> ValuesAt(AnimationClip clip, string path, float time)
        {
            var values = new Dictionary<string, float>();
            foreach (var pair in Curves(clip, path)) values[pair.Key] = pair.Value.Evaluate(time);
            return values;
        }

        /// <summary>One shape to write: where, which, the value, and the mesh's present value (for a shape new to the clip).</summary>
        public readonly struct Edit
        {
            public readonly string Path, Shape;
            public readonly float Value, Present;
            public Edit(string path, string shape, float value, float present) { Path = path; Shape = shape; Value = value; Present = present; }
        }

        /// <summary>
        /// Writes the edits into the clip by the rules above, as one Undo record on the clip (the caller names and
        /// collapses the group). <paramref name="time"/> is the key frame shown; <paramref name="allFrames"/> writes every
        /// key frame. Returns the curves written.
        /// </summary>
        public static int Write(AnimationClip clip, IReadOnlyList<Edit> edits, float time, bool allFrames, string undoName = "Edit Clip")
        {
            if (clip == null || edits == null || edits.Count == 0) return 0;
            List<float> keyTimes = KeyTimes(clip);
            float gap = 0.5f / (clip.frameRate > 0f ? clip.frameRate : 60f);
            Undo.RegisterCompleteObjectUndo(clip, undoName);
            int written = 0;
            foreach (var e in edits)
            {
                if (float.IsNaN(e.Value) || float.IsInfinity(e.Value)) continue;
                EditorCurveBinding b = Binding(e.Path, e.Shape);
                AnimationCurve c = AnimationUtility.GetEditorCurve(clip, b);
                var added = new List<float>();
                if (c == null || c.length == 0)
                {
                    c = new AnimationCurve();
                    foreach (float t in keyTimes)
                    {
                        bool here = allFrames || Mathf.Abs(t - time) <= gap;
                        c.AddKey(new Keyframe(t, here ? e.Value : e.Present));
                        added.Add(t);
                    }
                    if (!allFrames && KeyAt(c, time, gap) < 0) { c.AddKey(new Keyframe(time, e.Value)); added.Add(time); }
                }
                else if (allFrames)
                {
                    for (int i = 0; i < c.length; i++)
                    {
                        Keyframe k = c.keys[i];
                        k.value = e.Value;
                        c.MoveKey(i, k);
                    }
                }
                else
                {
                    int i = KeyAt(c, time, gap);
                    if (i >= 0)
                    {
                        Keyframe k = c.keys[i];
                        k.value = e.Value;
                        c.MoveKey(i, k);
                    }
                    else
                    {
                        // A curve keyed at fewer frames than the clip (Brow_Down keyed at frame 0 only): a new key here
                        // would change what the curve gives at the clip's other key frames (after its last key it holds
                        // that value). Those frames are keyed first at what the curve gives there now.
                        var before = new List<(float t, float v)>();
                        foreach (float t in keyTimes)
                            if (Mathf.Abs(t - time) > gap && KeyAt(c, t, gap) < 0) before.Add((t, c.Evaluate(t)));
                        foreach (var (t, v) in before) { c.AddKey(new Keyframe(t, v)); added.Add(t); }
                        c.AddKey(new Keyframe(time, e.Value));
                        added.Add(time);
                    }
                }
                Smooth(c, added, gap);
                AnimationUtility.SetEditorCurve(clip, b, c);
                written++;
            }
            EditorUtility.SetDirty(clip);
            return written;
        }

        /// <summary>Takes the shapes out of the clip on the given paths, as one Undo record. Returns the curves removed.</summary>
        public static int Remove(AnimationClip clip, IEnumerable<(string path, string shape)> shapes, string undoName = "Remove from Clip")
        {
            if (clip == null) return 0;
            var present = new HashSet<(string, string)>();
            foreach (var b in ShapeBindings(clip)) present.Add((b.path, ShapeName(b)));
            var gone = new List<(string, string)>();
            foreach (var s in shapes) if (present.Contains(s) && !gone.Contains(s)) gone.Add(s);
            if (gone.Count == 0) return 0;
            Undo.RegisterCompleteObjectUndo(clip, undoName);
            foreach (var (path, shape) in gone) AnimationUtility.SetEditorCurve(clip, Binding(path, shape), null);
            EditorUtility.SetDirty(clip);
            return gone.Count;
        }

        /// <summary>
        /// A clip asset at <paramref name="assetPath"/>, one key at frame 0 for each value. The caller asked the user
        /// for the path (Unity's save dialog, which asks before replacing a file). A clip already there gets the new
        /// content and stays the same asset, so a controller that plays it still does, and Undo brings its content back
        /// (a new asset over it destroyed the loaded clip under everything that pointed at it).
        /// </summary>
        public static AnimationClip CreateClip(string assetPath, IReadOnlyList<(string path, string shape, float value)> keys)
        {
            var clip = new AnimationClip { frameRate = 60f };
            foreach (var (path, shape, value) in keys)
            {
                var c = new AnimationCurve(new Keyframe(0f, value));
                AnimationUtility.SetEditorCurve(clip, Binding(path, shape), c);
            }
            var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(assetPath);
            if (existing != null)
            {
                Undo.RegisterCompleteObjectUndo(existing, SaveUndoName);
                clip.name = existing.name;
                EditorUtility.CopySerialized(clip, existing);
                Object.DestroyImmediate(clip);
                EditorUtility.SetDirty(existing);
                AssetDatabase.SaveAssetIfDirty(existing);
                return existing;
            }
            AssetDatabase.CreateAsset(clip, assetPath);
            return AssetDatabase.LoadAssetAtPath<AnimationClip>(assetPath);
        }

        /// <summary>A clip that cannot be written: one inside a model file, or in a read-only package.</summary>
        public static bool IsReadOnly(AnimationClip clip)
        {
            if (clip == null) return true;
            if ((clip.hideFlags & HideFlags.NotEditable) != 0) return true;
            string path = AssetDatabase.GetAssetPath(clip);
            if (string.IsNullOrEmpty(path)) return false;
            if (!path.EndsWith(".anim", System.StringComparison.OrdinalIgnoreCase)) return true;   // in a model file
            return !AssetDatabase.IsOpenForEdit(path, StatusQueryOptions.UseCachedIfPossible);
        }

        static int KeyAt(AnimationCurve c, float time, float gap)
        {
            var keys = c.keys;
            for (int i = 0; i < keys.Length; i++) if (Mathf.Abs(keys[i].time - time) <= gap) return i;
            return -1;
        }

        /// <summary>
        /// A key the edit added gets Unity's Clamped Auto tangents, as the Animation window's recorded keys (a held value
        /// stays flat). The creator's keys keep their tangent mode (Constant, Linear, Free...); setting the same mode again
        /// lets an automatic one follow the new value.
        /// </summary>
        static void Smooth(AnimationCurve c, List<float> added, float gap)
        {
            for (int i = 0; i < c.length; i++)
            {
                float t = c.keys[i].time;
                bool isNew = false;
                foreach (float a in added) if (Mathf.Abs(a - t) <= gap) { isNew = true; break; }
                var left = isNew ? AnimationUtility.TangentMode.ClampedAuto : AnimationUtility.GetKeyLeftTangentMode(c, i);
                var right = isNew ? AnimationUtility.TangentMode.ClampedAuto : AnimationUtility.GetKeyRightTangentMode(c, i);
                // Setting a mode may mark the key broken: its own broken state is put back (a new key: not broken).
                bool broken = !isNew && AnimationUtility.GetKeyBroken(c, i);
                AnimationUtility.SetKeyLeftTangentMode(c, i, left);
                AnimationUtility.SetKeyRightTangentMode(c, i, right);
                AnimationUtility.SetKeyBroken(c, i, broken);
            }
        }
    }
}
