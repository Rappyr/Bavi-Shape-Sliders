using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace BaviShapeSliders
{
    /// <summary>
    /// The shapes left out of the clips saved from a mesh (a face's customizing: lashes, pupils, face shape), remembered on
    /// this machine for every scene and project.
    ///
    /// Which mesh a choice is for is never told by its name: the owner's project has 35 meshes named "Body".
    /// 1. The mesh asset (its file's GUID and its id in the file). A creator's package keeps both in every project.
    /// 2. A mesh of another file with the same shapes, or the same and more, when both have 100 or more
    ///    (<see cref="FaceSize"/>): an edited copy of the face, or the avatar's other file (Milltina and Milltina_kisekae).
    ///    In the owner's 139 FBX files that never joins two avatars; two bodies of about 64 shapes would have been joined.
    ///
    /// Such meshes share one choice. A smaller mesh is told by its asset only; one that is not an asset keeps its choice
    /// until scripts reload. Reading writes nothing.
    /// </summary>
    internal static class LeftOutShapes
    {
        internal const string Key = "BaviShapeSliders.LeftOut";
        /// <summary>The stored text's number. A newer one is not read and never written over.</summary>
        internal const int Format = 1;
        /// <summary>From this many shapes on, the shape names tell a mesh.</summary>
        internal const int FaceSize = 100;

        [System.Serializable]
        sealed class Record
        {
            /// <summary>The mesh assets this choice is for: "guid:id".</summary>
            public List<string> meshes = new List<string>();
            /// <summary>The shape names of the mesh it was made on; empty under <see cref="FaceSize"/>.</summary>
            public List<string> shapes = new List<string>();
            public List<string> leftOut = new List<string>();
        }

        [System.Serializable]
        sealed class Stored
        {
            public int format = Format;
            public List<Record> records = new List<Record>();
        }

        static readonly HashSet<string> None = new HashSet<string>();
        // Meshes that are not assets, by instance id, until scripts reload.
        static readonly Dictionary<int, HashSet<string>> Session = new Dictionary<int, HashSet<string>>();

        /// <summary>A choice changed: the panel and the Clips window read theirs again.</summary>
        internal static event System.Action Changed;

        static Stored Load()
        {
            string text = EditorPrefs.GetString(Key, string.Empty);
            if (text.Length == 0) return new Stored();
            try
            {
                return JsonUtility.FromJson<Stored>(text) ?? new Stored();
            }
            catch (System.ArgumentException)
            {
                return new Stored();   // not this tool's text: as if nothing was stored
            }
        }

        static string IdOf(Mesh mesh) =>
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(mesh, out string guid, out long id) && !string.IsNullOrEmpty(guid)
                ? guid + ":" + id : null;

        static HashSet<string> NamesOf(Mesh mesh)
        {
            var names = new HashSet<string>();
            for (int i = 0; i < mesh.blendShapeCount; i++) names.Add(mesh.GetBlendShapeName(i));
            return names;
        }

        /// <summary>The choice for a mesh: its asset's, else the latest one made on the same face.</summary>
        static Record Find(Stored stored, Mesh mesh, string id)
        {
            if (id != null)
                foreach (var r in stored.records) if (r.meshes.Contains(id)) return r;
            if (mesh.blendShapeCount < FaceSize) return null;
            HashSet<string> names = NamesOf(mesh);
            for (int i = stored.records.Count - 1; i >= 0; i--)
            {
                Record r = stored.records[i];
                if (r.shapes.Count < FaceSize || names.Count < FaceSize) continue;
                if (r.shapes.Count <= names.Count ? names.IsSupersetOf(r.shapes) : names.IsSubsetOf(r.shapes)) return r;
            }
            return null;
        }

        /// <summary>The names left out for a mesh (never null; not to be changed).</summary>
        internal static HashSet<string> For(Mesh mesh)
        {
            if (mesh == null) return None;
            Stored stored = Load();
            Record r = stored.format > Format || stored.records.Count == 0 ? null : Find(stored, mesh, IdOf(mesh));
            if (r != null) return new HashSet<string>(r.leftOut);
            return Session.TryGetValue(mesh.GetInstanceID(), out var session) ? session : None;
        }

        /// <summary>Leaves shapes out of the clips saved from these meshes, or takes them back in.</summary>
        internal static void Set(IEnumerable<Mesh> meshes, ICollection<string> shapes, bool leftOut)
        {
            Stored stored = Load();
            bool write = false;
            foreach (Mesh mesh in meshes)
            {
                if (mesh == null) continue;
                HashSet<string> has = NamesOf(mesh);
                string id = IdOf(mesh);
                bool face = has.Count >= FaceSize;
                if (stored.format > Format || (id == null && !face))
                {
                    var set = new HashSet<string>(For(mesh));
                    foreach (string s in shapes) if (has.Contains(s)) { if (leftOut) set.Add(s); else set.Remove(s); }
                    Session[mesh.GetInstanceID()] = set;
                    continue;
                }
                Record r = Find(stored, mesh, id);
                if (r == null)
                {
                    r = new Record();
                    if (face) r.shapes.AddRange(has);
                    // Chosen before the mesh was saved as an asset: kept with it from now on.
                    if (Session.TryGetValue(mesh.GetInstanceID(), out var before)) r.leftOut.AddRange(before);
                }
                else stored.records.Remove(r);
                Session.Remove(mesh.GetInstanceID());
                if (id != null && !r.meshes.Contains(id)) r.meshes.Add(id);
                foreach (string s in shapes)
                {
                    if (!has.Contains(s)) continue;
                    if (!leftOut) r.leftOut.Remove(s);
                    else if (!r.leftOut.Contains(s)) r.leftOut.Add(s);
                }
                // The latest last. Nothing left out: nothing kept, unless another edited copy's choice would then answer for
                // this face (two copies with different added shapes have a choice each).
                if (r.leftOut.Count > 0 || Find(stored, mesh, id) != null) stored.records.Add(r);
                write = true;
            }
            if (write)
            {
                if (stored.records.Count > 0) EditorPrefs.SetString(Key, JsonUtility.ToJson(stored));
                else EditorPrefs.DeleteKey(Key);
            }
            Changed?.Invoke();
        }

        /// <summary>
        /// Marks the table's rows (<see cref="ShapeRow.LeftOut"/>): left out when it is for any selected mesh with the shape.
        /// The synced meshes follow the row.
        /// </summary>
        internal static void Assign(ShapeTable table)
        {
            var sets = new Dictionary<Mesh, HashSet<string>>();
            foreach (var row in table.Rows)
            {
                row.LeftOut = false;
                for (int i = 0; i < row.ListedCount && !row.LeftOut; i++)
                {
                    Mesh mesh = row.Members[i].Renderer != null ? row.Members[i].Renderer.sharedMesh : null;
                    if (mesh == null) continue;
                    if (!sets.TryGetValue(mesh, out var set)) sets[mesh] = set = For(mesh);
                    row.LeftOut = set.Contains(row.Name);
                }
            }
        }

        /// <summary>Leaves these rows' shapes out on every selected mesh that has them, or takes them back in.</summary>
        internal static void Set(IReadOnlyList<ShapeRow> rows, bool leftOut)
        {
            var byMesh = new Dictionary<Mesh, List<string>>();
            foreach (var row in rows)
                for (int i = 0; i < row.ListedCount; i++)
                {
                    Mesh mesh = row.Members[i].Renderer != null ? row.Members[i].Renderer.sharedMesh : null;
                    if (mesh == null) continue;
                    if (!byMesh.TryGetValue(mesh, out var names)) byMesh[mesh] = names = new List<string>();
                    names.Add(row.Name);
                }
            foreach (var pair in byMesh) Set(new[] { pair.Key }, pair.Value, leftOut);
        }

        /// <summary>The shapes of a category: its rows, with its separator when that moves vertices.</summary>
        internal static List<ShapeRow> CategoryRows(ShapeTable table, string section, int categoryId)
        {
            var rows = new List<ShapeRow>();
            foreach (var row in table.Rows)
                if (row.CategoryId == categoryId && row.Section == section && (!row.IsMarker || row.MarkerMoves)) rows.Add(row);
            return rows;
        }
    }
}
