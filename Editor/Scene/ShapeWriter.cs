using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace BaviShapeSliders
{
    /// <summary>
    /// Writes shape weights the way Unity's own inspector does: through each renderer's SerializedObject. That
    /// records an undo step, marks a prefab override, and, while the Animation window records, lets Unity key the
    /// change. Every write of one call takes exactly the same float, so meshes that follow never differ.
    /// </summary>
    public static class ShapeWriter
    {
        public const string WeightsProperty = "m_BlendShapeWeights";

        /// <summary>One weight to write.</summary>
        public readonly struct Write
        {
            public readonly ShapeMember Member;
            public readonly float Value;
            public Write(ShapeMember member, float value) { Member = member; Value = value; }
        }

        /// <summary>Writes one value to every member. Members that already had it go to <paramref name="unchanged"/>.</summary>
        public static int WriteAll(IReadOnlyList<ShapeMember> members, float value, List<ShapeMember> unchanged = null)
        {
            var writes = new List<Write>(members.Count);
            foreach (var m in members) writes.Add(new Write(m, value));
            return WriteMany(writes, unchanged);
        }

        /// <summary>
        /// Writes many weights, one SerializedObject per renderer. Returns how many weights changed; the ones that
        /// already had their value go to <paramref name="unchanged"/> (the recorder keys only changes, so the window
        /// keys those itself; see <see cref="ShapeRecording"/>).
        /// </summary>
        public static int WriteMany(IReadOnlyList<Write> writes, List<ShapeMember> unchanged = null)
        {
            int changed = 0;
            var byRenderer = new Dictionary<SkinnedMeshRenderer, List<Write>>();
            var order = new List<SkinnedMeshRenderer>();
            foreach (var w in writes)
            {
                if (!w.Member.IsValid || float.IsNaN(w.Value) || float.IsInfinity(w.Value)) continue;
                if (!byRenderer.TryGetValue(w.Member.Renderer, out var list))
                {
                    list = new List<Write>();
                    byRenderer[w.Member.Renderer] = list;
                    order.Add(w.Member.Renderer);
                }
                list.Add(w);
            }

            foreach (var renderer in order)
            {
                var so = new SerializedObject(renderer);
                SerializedProperty weights = so.FindProperty(WeightsProperty);
                if (weights == null || !weights.isArray) continue;
                int count = renderer.sharedMesh.blendShapeCount;
                if (weights.arraySize < count)
                {
                    // A renderer may hold fewer weights than its mesh has shapes (the missing ones read 0): one added by
                    // hand, or given a mesh with more shapes. A new array element copies the last one, so each is set to
                    // 0. This is its own undo record, flushed before the value is written: Unity sums one object's changes
                    // until a flush, and a size change summed with the value is reported as a size change alone, which
                    // the Animation window's recorder does not key. Undo takes both back (a prefab instance keeps no
                    // zero overrides).
                    int was = weights.arraySize;
                    weights.arraySize = count;
                    for (int i = was; i < count; i++) weights.GetArrayElementAtIndex(i).floatValue = 0f;
                    Undo.FlushUndoRecordObjects();
                    so.ApplyModifiedProperties();
                    Undo.FlushUndoRecordObjects();
                    so.Update();
                    weights = so.FindProperty(WeightsProperty);
                }
                foreach (var w in byRenderer[renderer])
                {
                    SerializedProperty p = weights.GetArrayElementAtIndex(w.Member.Index);
                    // Compare bits, not with a tolerance: 99.99999 is not 100, and a value left that close must still be set.
                    if (p.floatValue.Equals(w.Value)) { unchanged?.Add(w.Member); continue; }
                    p.floatValue = w.Value;
                    changed++;
                }
                so.ApplyModifiedProperties();
            }
            return changed;
        }
    }
}
