using UnityEditor;
using UnityEditor.Callbacks;
using UnityEngine;

namespace BaviShapeSliders
{
    /// <summary>
    /// Unity's "Clamp BlendShapes (Deprecated)" Player Setting (<c>PlayerSettings.legacyClampBlendShapeWeights</c>)
    /// cuts every shape weight to 0..100. The VRChat SDK turns it on after every script reload (EnvConfig), so in a
    /// VRChat project values past 100 or below 0 do nothing until it is off.
    ///
    /// The first time a shape value outside 0 to 100 is set here, the setting is turned off (the owner: a default, not an
    /// option or a button); from then on <see cref="KeepOff"/> keeps it off after each script reload, and on while in
    /// Play Mode, as Avatar Optimizer's "Configure Clamp BlendShape Weight" does (the two agree, so they never fight).
    /// VRChat itself clamps to 0 to 100 (the reason the SDK turns the setting on), so the panel marks a value outside
    /// it, quietly, as one the uploaded avatar will not use.
    /// </summary>
    [InitializeOnLoad]
    public static class ClampGuard
    {
        // Per project: EditorPrefs are shared by every project on the machine, and a press in one project must not
        // change another project's Player Settings. The key carries a hash of this project's folder.
        static string KeepOffKey => "BaviShapeSliders.KeepClampOff." + ProjectKey();

        static string ProjectKey()
        {
            unchecked
            {
                int h = 23;
                foreach (char c in Application.dataPath.ToLowerInvariant()) h = h * 31 + c;
                return h.ToString("x8");
            }
        }
        static int _countdown = -1;

        static ClampGuard()
        {
            EditorApplication.update += Tick;
            EditorApplication.playModeStateChanged += OnPlayMode;
        }

        /// <summary>Whether this package keeps the clamp off in Edit Mode in this project (on once a value outside 0 to 100 was set).</summary>
        public static bool KeepOff
        {
            get => EditorPrefs.GetBool(KeepOffKey, false);
            set => EditorPrefs.SetBool(KeepOffKey, value);
        }

        /// <summary>True when Unity clamps shape weights to 0..100 in this project now.</summary>
        public static bool IsClamping => PlayerSettings.legacyClampBlendShapeWeights;

        /// <summary>
        /// Called before a value is written: one outside 0 to 100 turns the clamp off now (in Edit Mode) and keeps it off,
        /// so the value shows. Nothing happens for values inside 0 to 100.
        /// </summary>
        public static void BeforeWriting(float value)
        {
            if (!SliderRange.OutsideLegacyRange(value) || EditorApplication.isPlayingOrWillChangePlaymode) return;
            KeepOff = true;
            if (!PlayerSettings.legacyClampBlendShapeWeights) return;
            PlayerSettings.legacyClampBlendShapeWeights = false;
            Debug.Log("[Shape Sliders] A shape value outside 0 to 100 was set, so Clamp BlendShapes (Player Settings) is now off " +
                      "in Edit Mode, and on again in Play Mode. VRChat clamps shape values to 0 to 100 when the avatar is uploaded.");
        }

        [DidReloadScripts(int.MaxValue)]
        static void AfterReload()
        {
            // The VRChat SDK sets the clamp during the reload; wait two editor ticks so it has.
            _countdown = 2;
        }

        static void Tick()
        {
            if (_countdown < 0) return;
            if (_countdown-- > 0) return;
            if (KeepOff && !EditorApplication.isPlayingOrWillChangePlaymode && PlayerSettings.legacyClampBlendShapeWeights)
                PlayerSettings.legacyClampBlendShapeWeights = false;
        }

        static void OnPlayMode(PlayModeStateChange change)
        {
            if (!KeepOff) return;
            if (change == PlayModeStateChange.ExitingEditMode) PlayerSettings.legacyClampBlendShapeWeights = true;
            else if (change == PlayModeStateChange.EnteredEditMode) PlayerSettings.legacyClampBlendShapeWeights = false;
        }
    }
}
