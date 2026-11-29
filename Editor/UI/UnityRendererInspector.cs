using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BaviShapeSliders
{
    /// <summary>
    /// Unity's own Skinned Mesh Renderer inspector (the internal <c>SkinnedMeshRendererEditor</c>), drawn in two parts so
    /// the shape panel can stand where Unity's BlendShapes list stands. Unity 2022.3 draws: Edit Bounds, Bounds,
    /// BlendShapes, Quality, Update When Offscreen, Mesh, Root Bone, Materials, Lighting, Ray Tracing, Additional
    /// Settings; Unity 6 draws Mesh before BlendShapes. Every part but BlendShapes is Unity's own code, called on
    /// Unity's own editor object, so it looks and works exactly as without this package.
    ///
    /// The parts are internal to Unity and found by name. If one is missing (another Unity version), <see cref="InPlace"/>
    /// is false and the caller draws the panel above Unity's whole inspector instead, which always works.
    /// </summary>
    internal sealed class UnityRendererInspector : IDisposable
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        static bool _resolved, _supported;
        static Type _editorType;
        static MethodInfo _onMeshUI, _drawMaterials, _lighting, _rayTracing, _other, _onSceneGUI, _editModeButton;
        static object _colliderMode;
        static GUIContent _editModeIcon, _boundsLabel, _qualityLabel, _updateLabel, _rootBoneLabel;
        static string _missing;

        public readonly Editor Editor;
        readonly SerializedProperty _aabb, _dirtyAabb, _quality, _updateWhenOffscreen, _rootBone;

        /// <summary>The renderers' weights list (its foldout state is Unity's BlendShapes foldout state).</summary>
        public readonly SerializedProperty Weights;

        /// <summary>True when every part was found: the panel stands in place of Unity's BlendShapes list.</summary>
        public bool InPlace => _supported;

        /// <summary>Why the panel is not in place, for the Console (null when it is).</summary>
        public static string Missing { get { Resolve(); return _missing; } }

        UnityRendererInspector(Editor editor)
        {
            Editor = editor;
            var so = editor.serializedObject;
            _aabb = so.FindProperty("m_AABB");
            _dirtyAabb = so.FindProperty("m_DirtyAABB");
            _quality = so.FindProperty("m_Quality");
            _updateWhenOffscreen = so.FindProperty("m_UpdateWhenOffscreen");
            _rootBone = so.FindProperty("m_RootBone");
            Weights = so.FindProperty(ShapeWriter.WeightsProperty);
        }

        /// <summary>Unity's editor for these renderers, or null if this Unity has none to make.</summary>
        public static UnityRendererInspector Create(Object[] targets)
        {
            Resolve();
            if (_editorType == null || targets == null || targets.Length == 0) return null;
            Editor editor = Editor.CreateEditor(targets, _editorType);
            return editor != null ? new UnityRendererInspector(editor) : null;
        }

        static void Resolve()
        {
            if (_resolved) return;
            _resolved = true;
            var missing = new List<string>();
            Assembly editorAssembly = typeof(Editor).Assembly;
            _editorType = editorAssembly.GetType("UnityEditor.SkinnedMeshRendererEditor");
            if (_editorType == null) { _missing = "SkinnedMeshRendererEditor"; return; }

            _onMeshUI = FindMethod(_editorType, "OnMeshUI", missing);
            _drawMaterials = FindMethod(_editorType, "DrawMaterials", missing);
            _lighting = FindMethod(_editorType, "LightingSettingsGUI", missing);
            _rayTracing = FindMethod(_editorType, "RayTracingSettingsGUI", missing);
            _other = FindMethod(_editorType, "OtherSettingsGUI", missing);
            _onSceneGUI = FindMethod(_editorType, "OnSceneGUI", null);

            Type styles = _editorType.GetNestedType("Styles", BindingFlags.Public | BindingFlags.NonPublic);
            _boundsLabel = StyleContent(styles, "bounds", missing);
            _qualityLabel = StyleContent(styles, "quality", missing);
            _updateLabel = StyleContent(styles, "updateWhenOffscreen", missing);
            _rootBoneLabel = StyleContent(styles, "rootBone", missing);

            Type editMode = editorAssembly.GetType("UnityEditorInternal.EditMode");
            Type modeEnum = editMode?.GetNestedType("SceneViewEditMode", BindingFlags.Public | BindingFlags.NonPublic);
            if (modeEnum != null && Enum.IsDefined(modeEnum, "Collider")) _colliderMode = Enum.Parse(modeEnum, "Collider");
            if (editMode != null)
                foreach (var m in editMode.GetMethods(Any))
                {
                    if (m.Name != "DoEditModeInspectorModeButton") continue;
                    var p = m.GetParameters();
                    if (p.Length == 4 && p[0].ParameterType == modeEnum && p[1].ParameterType == typeof(string) &&
                        p[2].ParameterType == typeof(GUIContent) && p[3].ParameterType.IsAssignableFrom(_editorType))
                    { _editModeButton = m; break; }
                }
            var icon = typeof(UnityEditor.IMGUI.Controls.PrimitiveBoundsHandle).GetProperty("editModeButton", Any);
            _editModeIcon = icon?.GetValue(null) as GUIContent;
            if (_editModeButton == null || _colliderMode == null || _editModeIcon == null) missing.Add("Edit Bounds button");

            _supported = missing.Count == 0;
            _missing = _supported ? null : string.Join(", ", missing);
        }

        static MethodInfo FindMethod(Type type, string name, List<string> missing)
        {
            for (Type t = type; t != null; t = t.BaseType)
            {
                MethodInfo best = null;
                foreach (var m in t.GetMethods(Any | BindingFlags.DeclaredOnly))
                    if (m.Name == name && (best == null || m.GetParameters().Length < best.GetParameters().Length)) best = m;
                if (best != null) return best;
            }
            missing?.Add(name);
            return null;
        }

        static GUIContent StyleContent(Type styles, string name, List<string> missing)
        {
            object value = styles?.GetField(name, Any)?.GetValue(null) ?? styles?.GetProperty(name, Any)?.GetValue(null);
            if (value is GUIContent c) return c;
            missing.Add("Styles." + name);
            return null;
        }

        /// <summary>Calls one of Unity's methods with the given leading arguments, the rest at their defaults.</summary>
        void Call(MethodInfo method, params object[] leading)
        {
            var p = method.GetParameters();
            var args = new object[p.Length];
            for (int i = 0; i < p.Length; i++)
            {
                if (i < leading.Length) args[i] = leading[i];
                else if (p[i].HasDefaultValue) args[i] = p[i].DefaultValue;
                else args[i] = p[i].ParameterType.IsValueType ? Activator.CreateInstance(p[i].ParameterType) : null;
            }
            method.Invoke(method.IsStatic ? null : (object)Editor, args);
        }

        /// <summary>Unity's inspector up to where its BlendShapes list would be.</summary>
        public void DrawBefore()
        {
            Editor.serializedObject.Update();
            _editModeButton.Invoke(null, new object[] { _colliderMode, "Edit Bounds", _editModeIcon, Editor });
            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(_aabb, _boundsLabel);
            if (EditorGUI.EndChangeCheck() && _dirtyAabb != null) _dirtyAabb.boolValue = false;
#if UNITY_6000_0_OR_NEWER
            Call(_onMeshUI);
#endif
        }

        /// <summary>Unity's inspector after its BlendShapes list.</summary>
        public void DrawAfter()
        {
            EditorGUILayout.PropertyField(_quality, _qualityLabel);
            EditorGUILayout.PropertyField(_updateWhenOffscreen, _updateLabel);
#if !UNITY_6000_0_OR_NEWER
            Call(_onMeshUI);
#endif
            EditorGUILayout.PropertyField(_rootBone, _rootBoneLabel);
            Call(_drawMaterials);
            Call(_lighting, false);
            Call(_rayTracing);
            Call(_other, false, true);
            Editor.serializedObject.ApplyModifiedProperties();
        }

        /// <summary>Unity's whole inspector, BlendShapes list included (the panel turned off, or not in place).</summary>
        public void DrawAll() => Editor.OnInspectorGUI();

        public void OnSceneGUI()
        {
            if (_onSceneGUI != null) Call(_onSceneGUI);
        }

        public void Dispose()
        {
            if (Editor != null) Object.DestroyImmediate(Editor);
        }
    }
}
