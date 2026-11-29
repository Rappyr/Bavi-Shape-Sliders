using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace BaviShapeSliders
{
    /// <summary>
    /// The window's preferences, in EditorPrefs (this machine, every project): sync, snapping, range, the first-word
    /// groups, and the meshes left out of sync. None of them is stored in a project, so none needs migrating; the
    /// keys never change once released, and an enum's number never changes meaning.
    /// </summary>
    internal static class SliderPrefs
    {
        const string P = "BaviShapeSliders.";

        public static bool Sync
        {
            get => EditorPrefs.GetBool(P + "Sync", true);
            set => EditorPrefs.SetBool(P + "Sync", value);
        }

        public static SnapMode Snap
        {
            get
            {
                int v = EditorPrefs.GetInt(P + "Snap", (int)ShapeSnap.Default);
                return System.Enum.IsDefined(typeof(SnapMode), v) ? (SnapMode)v : ShapeSnap.Default;
            }
            set => EditorPrefs.SetInt(P + "Snap", (int)value);
        }

        public static int Range
        {
            get => SliderRange.Clamp(EditorPrefs.GetInt(P + "Range", 0));
            set => EditorPrefs.SetInt(P + "Range", SliderRange.Clamp(value));
        }

        /// <summary>
        /// Shapes Modular Avatar's Blendshape Sync copies from another mesh are left to it: not synced, not pasted to, and
        /// grayed when shown. Off by default (the owner, 2026-11-29: a nuance most users would not follow); off, they are
        /// changed like any other shape, and Modular Avatar copies its own value over them again on its next tick.
        /// </summary>
        public static bool LeaveMaSyncedShapes
        {
            get => EditorPrefs.GetBool(P + "LeaveMaSyncedShapes", false);
            set => EditorPrefs.SetBool(P + "LeaveMaSyncedShapes", value);
        }

        /// <summary>The Categories button on the search row: off, one list in the creator's order, no headings.</summary>
        public static bool ShowCategories
        {
            get => EditorPrefs.GetBool(P + "ShowCategories", true);
            set => EditorPrefs.SetBool(P + "ShowCategories", value);
        }

        /// <summary>The creator's separator shapes ("===== Eye =====") head categories.</summary>
        public static bool SeparatorCategories
        {
            get => EditorPrefs.GetBool(P + "SeparatorCategories", true);
            set => EditorPrefs.SetBool(P + "SeparatorCategories", value);
        }

        /// <summary>VRChat's own shapes ("vrc.") get a VRC category.</summary>
        public static bool VrcCategory
        {
            get => EditorPrefs.GetBool(P + "VrcCategory", true);
            set => EditorPrefs.SetBool(P + "VrcCategory", value);
        }

        /// <summary>A long list (over 60 shapes) with categories opens with them folded.</summary>
        public static bool StartFolded
        {
            get => EditorPrefs.GetBool(P + "StartFolded", true);
            set => EditorPrefs.SetBool(P + "StartFolded", value);
        }

        /// <summary>Every other row a shade lighter. Off by default since 1.0.1 (the owner: the contrast makes it hard to focus).</summary>
        public static bool RowShading
        {
            get => EditorPrefs.GetBool(P + "RowShading", false);
            set => EditorPrefs.SetBool(P + "RowShading", value);
        }

        /// <summary>With several meshes selected, each mesh's rows carry its color.</summary>
        public static bool MeshColors
        {
            get => EditorPrefs.GetBool(P + "MeshColors", true);
            set => EditorPrefs.SetBool(P + "MeshColors", value);
        }

        /// <summary>False: the renderer's inspector is Unity's own, BlendShapes list included.</summary>
        public static bool PanelOn
        {
            get => EditorPrefs.GetBool(P + "PanelOn", true);
            set
            {
                EditorPrefs.SetBool(P + "PanelOn", value);
                UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
            }
        }

        public const int LeastRows = 4, MostRows = 60;

        /// <summary>How many rows the list shows before it scrolls (its grip sets it).</summary>
        public static int ListRows
        {
            get => Mathf.Clamp(EditorPrefs.GetInt(P + "ListRows", 14), LeastRows, MostRows);
            set => EditorPrefs.SetInt(P + "ListRows", Mathf.Clamp(value, LeastRows, MostRows));
        }

        // ── Meshes left out of sync, by their global object id ──

        static HashSet<string> _excluded;
        static readonly Dictionary<int, string> _ids = new Dictionary<int, string>();

        static HashSet<string> Excluded
        {
            get
            {
                if (_excluded != null) return _excluded;
                _excluded = new HashSet<string>();
                foreach (string s in EditorPrefs.GetString(P + "Excluded", string.Empty).Split('\n'))
                    if (s.Length > 0) _excluded.Add(s);
                return _excluded;
            }
        }

        // A mesh in a scene never saved has no file id yet (every such object would share one id): it is left out by
        // its instance, for this session only, and never written to EditorPrefs (instance ids are reused later).
        static readonly HashSet<int> _excludedThisSession = new HashSet<int>();

        /// <summary>The mesh's saved id, or null while it has none (only saved ids are cached: a save gives it one).</summary>
        static string SavedId(Object o)
        {
            int key = o.GetInstanceID();
            if (_ids.TryGetValue(key, out string id)) return id;
            GlobalObjectId g = GlobalObjectId.GetGlobalObjectIdSlow(o);
            if (g.assetGUID.Empty() || g.targetObjectId == 0) return null;
            id = g.ToString();
            _ids[key] = id;
            return id;
        }

        public static bool IsExcluded(SkinnedMeshRenderer r)
        {
            if (r == null) return false;
            string id = SavedId(r);
            if (_excludedThisSession.Contains(r.GetInstanceID()))
            {
                if (id != null) SetExcluded(r, true);   // saved since: remember it from now on
                return true;
            }
            return id != null && Excluded.Contains(id);
        }

        public static void SetExcluded(SkinnedMeshRenderer r, bool excluded)
        {
            if (r == null) return;
            string id = SavedId(r);
            if (id == null)
            {
                if (excluded) _excludedThisSession.Add(r.GetInstanceID());
                else _excludedThisSession.Remove(r.GetInstanceID());
                return;
            }
            _excludedThisSession.Remove(r.GetInstanceID());
            bool changed = excluded ? Excluded.Add(id) : Excluded.Remove(id);
            if (changed) EditorPrefs.SetString(P + "Excluded", string.Join("\n", Excluded));
        }
    }
}
