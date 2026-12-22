using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace BaviShapeSliders
{
    /// <summary>
    /// Save as Clip, for the panel and the Clips window alike: Unity's save dialog in the folder used last, then a clip
    /// with one key at frame 0 for each value. The clip is shown in the Project window; the selection stays, so the
    /// inspector stays on the mesh.
    /// </summary>
    internal static class ClipSave
    {
        const string FolderKey = "BaviShapeSliders.Clips.Folder";

        /// <summary>The folder a clip was saved in last; Assets when this project has no such folder.</summary>
        internal static string LastFolder
        {
            get
            {
                string f = EditorPrefs.GetString(FolderKey, "Assets");
                return AssetDatabase.IsValidFolder(f) ? f : "Assets";
            }
            private set => EditorPrefs.SetString(FolderKey, value);
        }

        // Clips saved this session, by mesh: the Clips window lists them before the avatar uses them.
        static readonly Dictionary<int, List<AnimationClip>> SavedFor = new Dictionary<int, List<AnimationClip>>();
        static readonly List<AnimationClip> None = new List<AnimationClip>();

        internal static IReadOnlyList<AnimationClip> Saved(SkinnedMeshRenderer mesh) =>
            mesh != null && SavedFor.TryGetValue(mesh.GetInstanceID(), out var list) ? list : None;

        /// <summary>
        /// Asks where, saves, and says what was saved in <paramref name="text"/>. Null when the user cancels.
        /// </summary>
        /// <param name="suggested">The suggested file name, without extension; a free name is made from it.</param>
        /// <param name="what">The dialog's words for the values: "the non-zero values of Body".</param>
        /// <param name="meshes">The meshes whose values these are (not the synced ones).</param>
        internal static AnimationClip Ask(string suggested, string what, IReadOnlyList<SkinnedMeshRenderer> meshes, Transform avatar,
            IReadOnlyList<(string path, string shape, float value)> keys, out string text)
        {
            text = null;
            if (keys.Count == 0) return null;   // never an empty clip, nor one saved over with nothing
            string path = EditorUtility.SaveFilePanelInProject("Save as Clip", FreeName(LastFolder, suggested), "anim",
                "Save " + what + " as a clip.", LastFolder);
            if (string.IsNullOrEmpty(path)) return null;
            LastFolder = System.IO.Path.GetDirectoryName(path)?.Replace('\\', '/') ?? "Assets";
            AnimationClip clip = SaveAt(path, meshes, keys);
            EditorGUIUtility.PingObject(clip);
            text = Summary(System.IO.Path.GetFileName(path), avatar, keys);
            return clip;
        }

        /// <summary>A Save as Clip menu item with the number of shapes it saves; grayed with the reason when there is none.</summary>
        internal static void AddItem(GenericMenu menu, string label, IReadOnlyList<(string path, string shape, float value)> keys,
            string whyNone, GenericMenu.MenuFunction save)
        {
            int shapes = ShapeCount(keys);
            if (shapes > 0) menu.AddItem(new GUIContent(label + " (" + shapes + ")"), false, save);
            else menu.AddDisabledItem(new GUIContent(label + " (" + whyNone + ")"));
        }

        internal static int ShapeCount(IReadOnlyList<(string path, string shape, float value)> keys)
        {
            var shapes = new HashSet<string>();
            foreach (var k in keys) shapes.Add(k.shape);
            return shapes.Count;
        }

        /// <summary>
        /// How many shapes the user's choice kept out: those of <paramref name="all"/> that <paramref name="saved"/> has not on
        /// every mesh (with sync off, a name can be left out on one selected mesh and saved from another).
        /// </summary>
        internal static int LeftOutCount(IReadOnlyList<(string path, string shape, float value)> all,
            IReadOnlyList<(string path, string shape, float value)> saved)
        {
            var has = new HashSet<(string, string)>();
            foreach (var k in saved) has.Add((k.path, k.shape));
            var left = new HashSet<string>();
            foreach (var k in all) if (!has.Contains((k.path, k.shape))) left.Add(k.shape);
            return left.Count;
        }

        /// <summary>Why a menu item has nothing to save, when shapes were left out of clips.</summary>
        internal const string AllLeftOut = "its shapes are left out of clips";

        /// <summary>" 160 left out." after a save's line, or nothing.</summary>
        internal static string LeftOutText(int count) => count > 0 ? " " + count + " left out." : string.Empty;

        /// <summary>Saves without asking (the user has named the file).</summary>
        internal static AnimationClip SaveAt(string path, IReadOnlyList<SkinnedMeshRenderer> meshes,
            IReadOnlyList<(string path, string shape, float value)> keys)
        {
            AnimationClip clip = ClipShapes.CreateClip(path, keys);
            if (ClipPreview.Clip == clip) ClipPreview.Restart();   // saved over the clip the Clips window shows
            ClipIndex.Changed();                                    // and its list and values are read again
            foreach (var mesh in meshes)
            {
                if (mesh == null) continue;
                int id = mesh.GetInstanceID();
                if (!SavedFor.TryGetValue(id, out var list)) SavedFor[id] = list = new List<AnimationClip>();
                if (!list.Contains(clip)) list.Add(clip);
            }
            return clip;
        }

        /// <summary>A file name no clip in the folder has yet, without characters a file name cannot hold.</summary>
        internal static string FreeName(string folder, string suggested)
        {
            var sb = new System.Text.StringBuilder(suggested);
            foreach (char c in System.IO.Path.GetInvalidFileNameChars()) sb.Replace(c, '_');
            string name = sb.ToString().Trim();
            if (name.Length == 0) name = "Shapes";
            string free = AssetDatabase.GenerateUniqueAssetPath(folder + "/" + name + ".anim");
            return string.IsNullOrEmpty(free) ? name : System.IO.Path.GetFileNameWithoutExtension(free);
        }

        /// <summary>"Saved Body Shapes.anim: 5 shapes, keyed on Body and Skirt, one key at frame 0."</summary>
        internal static string Summary(string file, Transform avatar, IReadOnlyList<(string path, string shape, float value)> keys)
        {
            var paths = new List<string>();
            var shapes = new HashSet<string>();
            foreach (var (path, shape, _) in keys)
            {
                shapes.Add(shape);
                if (!paths.Contains(path)) paths.Add(path);
            }
            var names = paths.ConvertAll(p => p.Length == 0 ? (avatar != null ? avatar.name : "the avatar") : p.Substring(p.LastIndexOf('/') + 1));
            if (names.Count == 0) return "Saved " + file + ": no shapes.";
            string on = names.Count == 1 ? names[0]
                : names.Count == 2 ? names[0] + " and " + names[1]
                : names[0] + ", " + names[1] + " and " + (names.Count - 2) + " more";
            return "Saved " + file + ": " + shapes.Count + (shapes.Count == 1 ? " shape" : " shapes") + ", keyed on " + on + ", one key at frame 0.";
        }
    }
}
