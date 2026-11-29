using UnityEngine;

namespace BaviShapeSliders
{
    /// <summary>One shape on one renderer: the renderer and the shape's index in its mesh.</summary>
    public readonly struct ShapeMember
    {
        public readonly SkinnedMeshRenderer Renderer;
        public readonly int Index;

        public ShapeMember(SkinnedMeshRenderer renderer, int index)
        {
            Renderer = renderer;
            Index = index;
        }

        public bool IsValid
        {
            get
            {
                if (Renderer == null) return false;
                Mesh mesh = Renderer.sharedMesh;
                return mesh != null && Index >= 0 && Index < mesh.blendShapeCount;
            }
        }

        /// <summary>The weight the renderer has now (the animated one while the Animation window previews).</summary>
        public float Weight => IsValid ? Renderer.GetBlendShapeWeight(Index) : 0f;

        /// <summary>The serialized path of this weight, as the Animation window and the Undo system name it.</summary>
        public string PropertyPath => "m_BlendShapeWeights.Array.data[" + Index + "]";
    }
}
