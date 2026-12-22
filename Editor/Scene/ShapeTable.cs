using System.Collections.Generic;
using UnityEngine;

namespace BaviShapeSliders
{
    /// <summary>
    /// The rows of the panel: which shapes get a slider and what each slider writes.
    ///
    /// The listed meshes (the renderers the inspector shows) give the rows, in their own order. With several listed,
    /// each mesh has a section of its own. With sync on, a name found on two listed meshes is one row (in the section
    /// of the first), and every following mesh that has a shape of exactly the same name joins that row, so one value
    /// goes to all of them. A following mesh's other shapes get no row (select that mesh to see them). With sync off,
    /// nothing links them: each listed mesh keeps its own rows.
    ///
    /// A shape Modular Avatar's Blendshape Sync drives is left to it. A row leads with the first listed shape that is
    /// not driven; it is grayed only when every listed shape of its name is driven.
    /// </summary>
    public sealed class ShapeTable
    {
        public readonly List<ShapeRow> Rows = new List<ShapeRow>();
        static readonly HashSet<string> NoNames = new HashSet<string>();
        readonly Dictionary<string, ShapeRow> _byName = new Dictionary<string, ShapeRow>();

        /// <summary>The meshes the rows come from and the meshes that follow them, as built.</summary>
        public readonly List<SkinnedMeshRenderer> Listed = new List<SkinnedMeshRenderer>();
        public readonly List<SkinnedMeshRenderer> Followers = new List<SkinnedMeshRenderer>();
        public bool Sync { get; private set; }

        readonly List<(SkinnedMeshRenderer renderer, Mesh mesh, int count)> _signature = new List<(SkinnedMeshRenderer, Mesh, int)>();

        public static ShapeTable Build(IReadOnlyList<SkinnedMeshRenderer> listed, IReadOnlyList<SkinnedMeshRenderer> followers,
            bool sync, System.Func<SkinnedMeshRenderer, string> sectionTitle = null, bool leaveDriven = false)
        {
            var t = new ShapeTable { Sync = sync };
            bool sections = CountValid(listed) > 1;
            var drivenListed = new Dictionary<ShapeRow, List<ShapeMember>>();
            var nameMeshes = new Dictionary<string, HashSet<SkinnedMeshRenderer>>();
            var seen = new Dictionary<ShapeRow, HashSet<SkinnedMeshRenderer>>();
            foreach (var r in listed)
            {
                if (!Usable(r) || t.Listed.Contains(r)) continue;
                t.Listed.Add(r);
                t._signature.Add((r, r.sharedMesh, r.sharedMesh.blendShapeCount));
                Mesh mesh = r.sharedMesh;
                HashSet<string> driven = leaveDriven ? ExternalSync.DrivenNames(r) : NoNames;
                string section = sections ? (sectionTitle != null ? sectionTitle(r) : r.name) : null;
                for (int i = 0; i < mesh.blendShapeCount; i++)
                {
                    string name = mesh.GetBlendShapeName(i);
                    if (!nameMeshes.TryGetValue(name, out var holders)) nameMeshes[name] = holders = new HashSet<SkinnedMeshRenderer>();
                    holders.Add(r);
                    string key = sync ? name : section + "\n" + name;
                    if (!t._byName.TryGetValue(key, out ShapeRow row))
                    {
                        row = new ShapeRow(name) { Section = section };
                        t._byName[key] = row;
                        t.Rows.Add(row);
                        seen[row] = new HashSet<SkinnedMeshRenderer>();
                    }
                    if (!seen[row].Add(r)) continue;   // a mesh with a name twice: the first shape only
                    var member = new ShapeMember(r, i);
                    if (driven.Contains(name))
                    {
                        if (!drivenListed.TryGetValue(row, out var list)) drivenListed[row] = list = new List<ShapeMember>();
                        list.Add(member);
                    }
                    else row.AddMember(member, listed: true);
                }
            }
            foreach (var row in t.Rows) row.OnListedMeshes = nameMeshes.TryGetValue(row.Name, out var on) ? on.Count : 1;
            foreach (var pair in drivenListed)
            {
                ShapeRow row = pair.Key;
                if (row.Members.Count == 0)
                {
                    // Every listed shape of this name is driven: the row shows the first, grayed.
                    row.AddMember(pair.Value[0], listed: true);
                    row.LeadDriven = true;
                    row.DrivenFollowers += pair.Value.Count - 1;
                }
                else row.DrivenFollowers += pair.Value.Count;
            }

            if (sync && followers != null)
            {
                foreach (var r in followers)
                {
                    if (!Usable(r) || t.Listed.Contains(r) || t.Followers.Contains(r)) continue;
                    t.Followers.Add(r);
                    t._signature.Add((r, r.sharedMesh, r.sharedMesh.blendShapeCount));
                    Mesh mesh = r.sharedMesh;
                    HashSet<string> driven = leaveDriven ? ExternalSync.DrivenNames(r) : NoNames;
                    for (int i = 0; i < mesh.blendShapeCount; i++)
                    {
                        string name = mesh.GetBlendShapeName(i);
                        if (!t._byName.TryGetValue(name, out ShapeRow row)) continue;
                        if (ContainsRenderer(row, r)) continue;
                        if (driven.Contains(name)) { row.DrivenFollowers++; continue; }
                        row.AddMember(new ShapeMember(r, i), listed: false);
                    }
                }
            }
            return t;
        }

        /// <summary>
        /// Finds the categories of each section (see <see cref="ShapeCategories"/>) and which separators move
        /// vertices (those keep a slider on their heading).
        /// </summary>
        public void AssignCategories(bool separators = true, bool vrc = true)
        {
            int start = 0;
            while (start < Rows.Count)
            {
                int end = start + 1;
                while (end < Rows.Count && Rows[end].Section == Rows[start].Section) end++;
                ShapeCategories.Assign(Rows.GetRange(start, end - start), separators, vrc);
                start = end;
            }
            var buffers = new Dictionary<Mesh, Vector3[][]>();
            foreach (var row in Rows)
            {
                if (!row.IsMarker) continue;
                row.MarkerMoves = false;
                foreach (var m in row.Members)
                    if (Moves(m, buffers)) { row.MarkerMoves = true; break; }
            }
        }

        /// <summary>
        /// A separator shape that moves nothing: never copied or saved. Told by its name and its vertices, so it does not
        /// depend on whether the list shows categories.
        /// </summary>
        public static bool IsEmptySeparator(ShapeRow row)
        {
            if (!ShapeCategories.IsMarker(row.Name)) return false;
            var buffers = new Dictionary<Mesh, Vector3[][]>();
            foreach (var m in row.Members) if (Moves(m, buffers)) return false;
            return true;
        }

        // Whether a separator moves vertices reads every vertex of every frame: kept per mesh and shape, since the
        // window builds its table again on every hierarchy change. A mesh edited in place keeps its answer until the
        // next domain reload; only separators are asked, and only to decide whether their heading has a slider.
        static readonly Dictionary<(int mesh, int index, int vertices), bool> MovesCache = new Dictionary<(int, int, int), bool>();

        static bool Moves(ShapeMember m, Dictionary<Mesh, Vector3[][]> buffers)
        {
            if (!m.IsValid) return false;
            Mesh mesh = m.Renderer.sharedMesh;
            var key = (mesh.GetInstanceID(), m.Index, mesh.vertexCount);
            if (MovesCache.TryGetValue(key, out bool known)) return known;
            bool moves = MovesNow(mesh, m.Index, buffers);
            MovesCache[key] = moves;
            return moves;
        }

        static bool MovesNow(Mesh mesh, int index, Dictionary<Mesh, Vector3[][]> buffers)
        {
            if (!buffers.TryGetValue(mesh, out var b))
            {
                int n = mesh.vertexCount;
                b = new[] { new Vector3[n], new Vector3[n], new Vector3[n] };
                buffers[mesh] = b;
            }
            // Most separators that move vertices at all move them by export noise (on the owner's 24 bases: MAYO 21 of
            // its 25, Milfy 13 of 14, SiuSiu 9 of 9); about 13 of 447 move something you can see. A separator keeps a
            // slider only when its largest move is over a thousandth of the mesh's size (1.7 mm on a 1.7 m avatar).
            float least = SeparatorMoveShare * mesh.bounds.size.magnitude;
            float leastSq = least * least;
            int frames = mesh.GetBlendShapeFrameCount(index);
            for (int f = 0; f < frames; f++)
            {
                mesh.GetBlendShapeFrameVertices(index, f, b[0], b[1], b[2]);
                foreach (var v in b[0])
                    if (v.sqrMagnitude > leastSq) return true;
            }
            return false;
        }

        /// <summary>A separator's largest vertex move, as a share of the mesh's bounds, above which it keeps a slider.</summary>
        public const float SeparatorMoveShare = 0.001f;

        static int CountValid(IReadOnlyList<SkinnedMeshRenderer> list)
        {
            int n = 0;
            if (list != null) foreach (var r in list) if (Usable(r)) n++;
            return n;
        }

        static bool Usable(SkinnedMeshRenderer r) => r != null && r.sharedMesh != null && r.sharedMesh.blendShapeCount > 0;

        static bool ContainsRenderer(ShapeRow row, SkinnedMeshRenderer r)
        {
            foreach (var m in row.Members) if (m.Renderer == r) return true;
            return false;
        }

        /// <summary>The row for a shape name (the first section's, when each mesh has its own), or null.</summary>
        public ShapeRow Find(string name)
        {
            if (_byName.TryGetValue(name, out ShapeRow row)) return row;
            foreach (var r in Rows) if (r.Name == name) return r;
            return null;
        }

        /// <summary>
        /// False when a renderer was destroyed or got another mesh, or a mesh gained or lost shapes since the
        /// table was built: the window builds it again.
        /// </summary>
        public bool IsCurrent()
        {
            foreach (var (renderer, mesh, count) in _signature)
            {
                if (renderer == null) return false;
                Mesh now = renderer.sharedMesh;
                if (now != mesh || now == null || now.blendShapeCount != count) return false;
            }
            return true;
        }

        /// <summary>Rows whose followers do not all have the lead's value.</summary>
        public int CountMixed()
        {
            int n = 0;
            foreach (var r in Rows) if (!r.IsMarker && r.IsMixed) n++;
            return n;
        }
    }
}
