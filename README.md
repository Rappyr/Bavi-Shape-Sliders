# Bavi Shape Sliders

Better blendshape sliders in the **Skinned Mesh Renderer's inspector**, for VRChat avatars. Change a shape on the body
and the outfit's same-named shape follows. A small companion to
[Bavi-Geometry Tools](https://github.com/Rappyr/Bavi-Geometry-Tools), installed on its own.

<p align="center">
  <img src="https://raw.githubusercontent.com/Rappyr/Bavi-Shape-Sliders/main/.github/media/shape-sliders.gif" alt="Belly_Big dragged on the body: with Sync off the body clips through the skirt; with Sync by name the skirt follows">
</p>

## Install

- **VRChat Creator Companion:** open https://rappyr.github.io/Bavi-Geometry-VPM/ and click **Add to VCC** (or add
  `https://rappyr.github.io/Bavi-Geometry-VPM/index.json` in *Settings ▸ Packages ▸ Add Repository*), then add
  **Bavi Shape Sliders** to your project.
- **Manual:** download `com.bavi.shapesliders-<version>.zip` from
  [Releases](https://github.com/Rappyr/Bavi-Shape-Sliders/releases) and unzip it into `Packages/com.bavi.shapesliders`,
  or import the `.unitypackage`.

## What it does

Open a mesh's **BlendShapes** foldout as usual:

<img align="right" width="380" src="https://raw.githubusercontent.com/Rappyr/Bavi-Shape-Sliders/main/.github/media/shape-sliders-list.png" alt="The shape list in the inspector">

- **Sync by name:** a change sets the same-named shape on the avatar's other meshes, to the same value.
- **Recording:** the Animation window keys every synced mesh.
- **Search**, **categories** from the creator's separator shapes, a **VRC** category, **Non-Zero** and **Shared** filters.
- **Snapping**, and values past 0 and 100.
- **Copy** and **Paste** shape values by name.
- **Save as Clip:** the shape values as an animation clip, straight from the list. Click the clip icon on a category to
  keep it (lashes, face shape) out of the clips you save.
- **Clips…:** preview, paste from and edit the clips your avatar uses for this mesh.

To use Unity's own list instead: **Default Unity List** in the panel's ⋮ menu.

<br clear="right">

## Requirements

| | |
|---|---|
| Unity | 2022.3 (tested 2022.3.22f1) or Unity 6 (tested 6000.0.67f1) |
| Works with | Modular Avatar 1.18 and 1.19 (not required) |
| Note | It replaces the Skinned Mesh Renderer's inspector. If another tool does too, only one of them shows. |

## Credits

Made by Bird. Guided by Bird and generated with AI (Claude Code). No third-party code.
The pictures show the Milltina avatar wearing the NEO Panda outfit, in plain colors.

License: GPL-3.0-or-later ([LICENSE.md](LICENSE.md)).
