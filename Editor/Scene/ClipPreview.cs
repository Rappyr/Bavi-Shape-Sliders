using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace BaviShapeSliders
{
    /// <summary>
    /// The Clips window's preview: the avatar shows a clip at a key frame, through Unity's AnimationMode, as the
    /// Animation window previews. AnimationMode keeps each property's own value and puts it back when it stops, so a
    /// preview never writes the renderer's weights (the owner: shapes must never be applied by accident).
    ///
    /// It starts only while nothing else previews (the Animation window's preview or recording wins) and stops on
    /// <see cref="Stop"/> (Done, closing the window, another mesh), when Play Mode starts, before a script reload, before a
    /// scene or a prefab in Prefab Mode is saved, when the clip or the avatar is deleted, when the user goes to the Animation
    /// window (which cannot preview or record while another preview runs), and when the editor quits. An Undo while it shows: <see cref="AfterUndo"/>.
    /// </summary>
    public static class ClipPreview
    {
        static GameObject _root;
        static AnimationClip _clip;
        static float _time;
        static bool _ours, _hooked;

        /// <summary>True while this preview shows a clip.</summary>
        public static bool Active => _ours && AnimationMode.InAnimationMode();

        /// <summary>False while the Animation window previews or records, and in Play Mode: the preview then does not start.</summary>
        public static bool CanStart => WhyNot == null;

        /// <summary>Why the preview cannot start now, as a sentence; null when it can.</summary>
        public static string WhyNot =>
            EditorApplication.isPlayingOrWillChangePlaymode ? "A clip is not shown on the avatar in Play Mode."
            : !_ours && AnimationMode.InAnimationMode() ? "The Animation window is previewing a clip: stop its preview to see this clip on the avatar."
            : null;

        /// <summary>True when the preview ended because the user went to the Animation window: it may come back after.</summary>
        public static bool GaveWay { get; private set; }

        /// <summary>True while the preview shows some shape of this mesh.</summary>
        public static bool Shows(SkinnedMeshRenderer mesh)
        {
            if (!Active || mesh == null) return false;
            int id = mesh.GetInstanceID();
            foreach (var key in Registered.Keys) if (key.renderer == id) return true;
            return false;
        }

        public static AnimationClip Clip => Active ? _clip : null;

        /// <summary>Shows <paramref name="clip"/> on <paramref name="root"/> at <paramref name="time"/>. False when it cannot start.</summary>
        public static bool Show(GameObject root, AnimationClip clip, float time)
        {
            if (root == null || clip == null) { Stop(); return false; }
            // A prefab file or a model: a preview would change the asset itself.
            if (EditorUtility.IsPersistent(root)) { Stop(); return false; }
            if (!CanStart) return false;
            // Another clip or avatar: start again, so no shape of the last one stays shown.
            if (_ours && (_clip != clip || _root != root)) Stop();
            if (!_ours)
            {
                AnimationMode.StartAnimationMode();
                _ours = true;
                Hook(true);
            }
            GaveWay = false;
            _root = root;
            _clip = clip;
            _time = time;
            Sample();
            return true;
        }

        /// <summary>Shows the clip again after it changed (an edit, Undo). A removed shape needs <see cref="Restart"/>.</summary>
        public static void Resample()
        {
            if (Active) Sample();
        }

        /// <summary>Starts again from the scene's values: after a shape was taken out of the clip.</summary>
        public static void Restart()
        {
            if (!Active) return;
            GameObject root = _root;
            AnimationClip clip = _clip;
            float time = _time;
            Stop();
            Show(root, clip, time);
        }

        /// <summary>
        /// Runs <paramref name="read"/> with the meshes' own values in place: a preview that shows ends first and starts
        /// again after, so a clip's values are never read as the mesh's.
        /// </summary>
        public static void WithOwnValues(System.Action read)
        {
            if (!Active) { read(); return; }
            GameObject root = _root;
            AnimationClip clip = _clip;
            float time = _time;
            Stop();
            try { read(); }
            finally { Show(root, clip, time); }
        }

        /// <summary>Ends the preview: every previewed property takes its own value again.</summary>
        public static void Stop()
        {
            if (_ours)
            {
                _ours = false;
                Hook(false);
                if (AnimationMode.InAnimationMode()) AnimationMode.StopAnimationMode();
                // Every view: the inspector's list shows the meshes' own values again, the eye goes off.
                UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
            }
            GaveWay = false;
            _root = null;
            _clip = null;
            Registered.Clear();
        }

        // Each weight this preview shows, with its own value from before the preview (read once, when first shown).
        // AnimationMode puts back, at the end of a sampling pass, every weight not registered again in that pass, so each
        // is registered on every pass, always with this own value.
        static readonly Dictionary<(int renderer, int index), string> Registered = new Dictionary<(int, int), string>();

        /// <summary>
        /// Shows the clip's shape values only. Sampling the whole clip through the avatar's Animator
        /// (<c>AnimationMode.SampleAnimationClip</c>) also put a humanoid avatar in its default muscle pose (crouched) and its
        /// root at 0 (the owner, 2026-12-21: both pull the eye away). So each shape weight the clip keys is registered with
        /// AnimationMode, as the Animation window registers what it previews (its own value kept, put back on Stop), and set
        /// to the clip's value at the key frame. Nothing else of the avatar moves: no pose, no position, no object curve.
        /// </summary>
        static void Sample()
        {
            if (_root == null || _clip == null) return;
            AnimationMode.BeginSampling();
            foreach (var b in ClipShapes.ShapeBindings(_clip))
            {
                Transform t = b.path.Length == 0 ? _root.transform : _root.transform.Find(b.path);
                var r = t != null ? t.GetComponent<SkinnedMeshRenderer>() : null;
                if (r == null || r.sharedMesh == null) continue;
                int i = r.sharedMesh.GetBlendShapeIndex(ClipShapes.ShapeName(b));
                if (i < 0) continue;
                AnimationCurve c = AnimationUtility.GetEditorCurve(_clip, b);
                if (c == null || c.length == 0) continue;
                var key = (r.GetInstanceID(), i);
                if (!Registered.TryGetValue(key, out string own))
                {
                    own = r.GetBlendShapeWeight(i).ToString("R", System.Globalization.CultureInfo.InvariantCulture);
                    Registered[key] = own;
                }
                AnimationMode.AddPropertyModification(b, new PropertyModification
                {
                    target = r, propertyPath = "m_BlendShapeWeights.Array.data[" + i + "]", value = own,
                }, true);
                r.SetBlendShapeWeight(i, c.Evaluate(_time));
            }
            AnimationMode.EndSampling();
            SceneView.RepaintAll();
        }

        /// <summary>The Undo names of the Clips window's writes that change a clip only, never a mesh.</summary>
        public static readonly HashSet<string> ClipOnlyUndoNames = new HashSet<string>
        {
            "Edit Clip", "Remove from Clip", "Paste Shape Values into Clip", "Add Shape Values to Clip", ClipShapes.SaveUndoName,
        };

        /// <summary>True while <see cref="AfterUndo"/> replays an Undo step (the Undo events it raises are its own).</summary>
        public static bool Replaying { get; private set; }

        /// <summary>
        /// After an Undo or Redo while previewing. AnimationMode keeps each previewed weight's own value from when the
        /// preview started and puts it back when it stops, so an Undo of a write to a mesh made before then (Paste onto the
        /// mesh, a panel slider) would be lost when the preview ends; comparing values cannot tell (the Undo may land on
        /// the very value the preview shows). So for any step but a clip edit the preview stops, the step is played again
        /// with no preview (Redo then Undo, or Undo then Redo: the same end state), and the preview starts again from the
        /// mesh as the Undo history says it is. A clip edit's step changes no weight: the clip is only shown again.
        /// </summary>
        public static void AfterUndo(string undoName, bool isRedo)
        {
            if (!Active || Replaying) return;
            GameObject root = _root;
            AnimationClip clip = _clip;
            float time = _time;
            Stop();
            if (undoName == null || !ClipOnlyUndoNames.Contains(undoName))
            {
                Replaying = true;
                try
                {
                    if (isRedo) { Undo.PerformUndo(); Undo.PerformRedo(); }
                    else { Undo.PerformRedo(); Undo.PerformUndo(); }
                }
                finally { Replaying = false; }
            }
            Show(root, clip, time);
        }

        static void Hook(bool on)
        {
            if (on == _hooked) return;
            _hooked = on;
            if (on)
            {
                EditorApplication.playModeStateChanged += OnPlayMode;
                AssemblyReloadEvents.beforeAssemblyReload += Stop;
                EditorSceneManager.sceneSaving += OnSceneSaving;
                PrefabStage.prefabSaving += OnPrefabSaving;
                EditorApplication.quitting += Stop;
                EditorApplication.update += OnUpdate;
            }
            else
            {
                EditorApplication.playModeStateChanged -= OnPlayMode;
                AssemblyReloadEvents.beforeAssemblyReload -= Stop;
                EditorSceneManager.sceneSaving -= OnSceneSaving;
                PrefabStage.prefabSaving -= OnPrefabSaving;
                EditorApplication.quitting -= Stop;
                EditorApplication.update -= OnUpdate;
            }
        }

        static void OnUpdate()
        {
            // The clip's file or the avatar deleted: nothing is left to show, and its values must not stay on the meshes.
            if (_clip == null || _root == null) { Stop(); return; }
            // Unity grays the Animation window's Preview and Record while another preview runs.
            if (EditorWindow.focusedWindow is AnimationWindow) { Stop(); GaveWay = true; }
        }

        /// <summary>A save in Prefab Mode (Ctrl+S, Auto Save): the previewed weights must not be saved into the prefab.</summary>
        static void OnPrefabSaving(GameObject prefabRoot) => Stop();

        static void OnPlayMode(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.ExitingEditMode) Stop();
        }

        static void OnSceneSaving(UnityEngine.SceneManagement.Scene scene, string path) => Stop();
    }
}
