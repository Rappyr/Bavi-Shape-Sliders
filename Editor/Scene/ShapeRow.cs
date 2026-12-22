using System.Collections.Generic;
using UnityEngine;

namespace BaviShapeSliders
{
    /// <summary>
    /// One slider: a shape name and every shape it writes. <see cref="Members"/>[0] is the lead, the shape of the
    /// listed mesh whose value the slider shows; with sync on, the other members are the same-named shapes of the
    /// meshes that follow. One value is written to all of them, so they never differ after a change.
    /// </summary>
    public sealed class ShapeRow
    {
        public readonly string Name;
        public readonly List<ShapeMember> Members = new List<ShapeMember>(2);

        /// <summary>How many of <see cref="Members"/> are on the listed meshes (the rest follow by name).</summary>
        public int ListedCount;

        /// <summary>The lowest and highest frame weight over every member (the slider reaches both).</summary>
        public float FrameMin, FrameMax;

        /// <summary>The category this row is under (its separator's title), or null.</summary>
        public string Category;

        /// <summary>The category's id within its section: the row index of its heading; -1 when under none.</summary>
        public int CategoryId = -1;

        /// <summary>A separator shape: drawn as the heading of a category that folds.</summary>
        public bool IsMarker;

        /// <summary>A separator whose shape moves vertices: its heading keeps a slider.</summary>
        public bool MarkerMoves;

        /// <summary>The section this row belongs to (a mesh's title when each mesh is listed apart), or null.</summary>
        public string Section;

        /// <summary>True when the lead shape is driven by Modular Avatar's Blendshape Sync: the slider is grayed.</summary>
        public bool LeadDriven;

        /// <summary>Same-named shapes on following meshes left out because Blendshape Sync drives them.</summary>
        public int DrivenFollowers;

        /// <summary>How many of the listed (selected) meshes have a shape of this name: the Shared filter shows 2 or more.</summary>
        public int OnListedMeshes = 1;

        /// <summary>Left out of the clips saved from the selected meshes (LeftOutShapes sets it).</summary>
        public bool LeftOut;

        public ShapeRow(string name) { Name = name; }

        string _searchKey;
        /// <summary>The name in the search's form, made once (a filtered list is built again every frame).</summary>
        public string SearchKey => _searchKey ??= ShapeSearch.Normalize(Name);

        public ShapeMember Lead => Members[0];

        public float Value => Members.Count > 0 ? Members[0].Weight : 0f;

        /// <summary>The number of other meshes this row writes to.</summary>
        public int FollowerCount => Members.Count - ListedCount;

        /// <summary>True when some member's value differs from the lead's (more than float noise).</summary>
        public bool IsMixed
        {
            get
            {
                if (Members.Count < 2) return false;
                float v = Members[0].Weight;
                for (int i = 1; i < Members.Count; i++)
                    if (Mathf.Abs(Members[i].Weight - v) > MixedTolerance) return true;
                return false;
            }
        }

        public const float MixedTolerance = 1e-4f;

        internal void AddMember(ShapeMember m, bool listed)
        {
            Mesh mesh = m.Renderer.sharedMesh;
            int frames = mesh.GetBlendShapeFrameCount(m.Index);
            float lo = 0f, hi = 0f;
            for (int f = 0; f < frames; f++)
            {
                float w = mesh.GetBlendShapeFrameWeight(m.Index, f);
                lo = Mathf.Min(lo, w);
                hi = Mathf.Max(hi, w);
            }
            if (Members.Count == 0) { FrameMin = lo; FrameMax = hi; }
            else { FrameMin = Mathf.Min(FrameMin, lo); FrameMax = Mathf.Max(FrameMax, hi); }

            if (listed)
            {
                Members.Insert(ListedCount, m);
                ListedCount++;
            }
            else Members.Add(m);
        }
    }
}
