using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace BaviShapeSliders
{
    /// <summary>
    /// Recording in the Animation window. The window writes through SerializedObject, so Unity's own recorder keys
    /// every weight that changes, with its frame-0 key, tangents, undo and the value put back when recording
    /// ends. Two gaps are closed here:
    ///
    /// 1. A mesh that already had the value sends no change, so Unity keys nothing for it, and that mesh would not
    ///    follow in the clip. Each such weight is written once to another value and then back in the same step,
    ///    so the recorder keys it at the same value as the rest (it reads the value from the renderer).
    /// 2. Unity drops, without a word, a change to an object outside the recorded object. While recording, such
    ///    meshes are left alone (changing them would change the scene, not the clip) and the window names them.
    /// </summary>
    public static class ShapeRecording
    {
        /// <summary>The Animation window that records now, or null.</summary>
        public static AnimationWindow RecordingWindow()
        {
            if (!AnimationMode.InAnimationMode()) return null;
            foreach (var w in Resources.FindObjectsOfTypeAll<AnimationWindow>())
                if (w != null && w.recording) return w;
            return null;
        }

        /// <summary>
        /// The object the Animation window records into. Unity has no public way to ask; its window keeps it in an
        /// internal state. If that cannot be read (a later Unity), the nearest Animator or Animation above the
        /// selection, which is how the window picks it.
        /// </summary>
        public static GameObject RecordedRoot(AnimationWindow window)
        {
            if (window == null) return null;
            try
            {
                const BindingFlags any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
                object state = typeof(AnimationWindow).GetProperty("state", any)?.GetValue(window);
                if (state != null)
                {
                    object root = state.GetType().GetProperty("activeRootGameObject", any)?.GetValue(state);
                    if (root is GameObject go) return go;
                }
            }
            catch (System.Exception) { /* fall through to the selection */ }
            return ClosestAnimationPlayer(Selection.activeTransform);
        }

        public static GameObject ClosestAnimationPlayer(Transform t)
        {
            for (; t != null; t = t.parent)
                if (t.GetComponent<Animator>() != null || t.GetComponent<Animation>() != null) return t.gameObject;
            return null;
        }

        public static bool IsUnder(Transform t, GameObject root)
        {
            if (t == null || root == null) return false;
            for (Transform x = t; x != null; x = x.parent) if (x == root.transform) return true;
            return false;
        }

        /// <summary>Splits members into the ones the recorder can key and the ones outside the recorded object.</summary>
        public static void SplitByRoot(IReadOnlyList<ShapeMember> members, GameObject root,
            List<ShapeMember> inside, List<ShapeMember> outside)
        {
            foreach (var m in members)
            {
                if (root == null || IsUnder(m.Renderer.transform, root)) inside.Add(m);
                else outside?.Add(m);
            }
        }

        /// <summary>
        /// Gets the recorder to key weights that already had their value: each is written to another value and back,
        /// in one undo step with the rest of the change.
        /// </summary>
        public static void KeyUnchanged(IReadOnlyList<ShapeMember> unchanged)
        {
            if (unchanged == null || unchanged.Count == 0) return;
            var away = new List<ShapeWriter.Write>(unchanged.Count);
            var back = new List<ShapeWriter.Write>(unchanged.Count);
            foreach (var m in unchanged)
            {
                float v = m.Renderer.GetBlendShapeWeight(m.Index);
                float other = v + 1f;
                if (other.Equals(v)) other = v * 0.5f - 1f;   // a float so large that +1 does not change it
                away.Add(new ShapeWriter.Write(m, other));
                back.Add(new ShapeWriter.Write(m, v));
            }
            // Unity gathers a frame's changes of one object and reports their sum when the frame ends; away and back
            // would sum to no change. Flushing after each write reports both, and the recorder keys the last.
            Undo.FlushUndoRecordObjects();
            ShapeWriter.WriteMany(away);
            Undo.FlushUndoRecordObjects();
            ShapeWriter.WriteMany(back);
            Undo.FlushUndoRecordObjects();
        }
    }
}
