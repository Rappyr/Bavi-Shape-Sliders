using UnityEditor;

namespace BaviShapeSliders
{
    /// <summary>
    /// Tells <see cref="ClipIndex"/> when a clip or controller file was imported, deleted or moved (only those: any other
    /// change of the project leaves the Clips window's list as it is).
    /// </summary>
    internal sealed class ClipAssetWatcher : AssetPostprocessor
    {
        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            if (Any(imported) || Any(deleted) || Any(moved) || Any(movedFrom)) ClipIndex.Changed();
        }

        static bool Any(string[] paths)
        {
            foreach (string p in paths)
            {
                string l = p.ToLowerInvariant();
                if (l.EndsWith(".anim") || l.EndsWith(".controller") || l.EndsWith(".overridecontroller") || l.EndsWith(".fbx") || l.EndsWith(".prefab"))
                    return true;
            }
            return false;
        }
    }
}
