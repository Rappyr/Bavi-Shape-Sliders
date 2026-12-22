# Bavi ShapeList+

Bavi ShapeList+ syncs blendshapes across the meshes of a VRChat avatar. Change a shape on the body, and the shapes with the
same name on the outfit change with it. It is free, and takes the place of Unity's list in the
**Skinned Mesh Renderer's inspector**. Formerly Bavi Shape Sliders.

**[Add it with the VRChat Creator Companion](https://rappyr.github.io/Bavi-Geometry-VPM/)** · [Install](#install) · [All features](https://github.com/Rappyr/Bavi-ShapeListPlus/blob/main/Documentation~/features.md) · [Download](https://github.com/Rappyr/Bavi-ShapeListPlus/releases) · [What's new](CHANGELOG.md)

<img src="https://raw.githubusercontent.com/Rappyr/Bavi-ShapeListPlus/main/.github/media/hero.gif" width="830" alt="Bavi ShapeList+: sync blendshapes across your avatar's body and outfit. With Sync by name off, Waist_wide goes to 100 on the body only, and the body shows through the skirt. With Sync by name on, the body, top, belts and skirt all go to 100, and the outfit still fits.">

## Sync the body and the outfit

When you make the waist wider, the skirt has to get wider too, or the body shows through it. Tick **Sync by name**, and one
slider sets the shape on every mesh that has a shape with the same name.

- **You choose the meshes.** The number beside a shape, such as **+6**, says how many other meshes change with it.
- **It works while you record.** Move one slider with the Animation window recording, and every synced mesh gets a key.
- **The names have to be the same.** A shape with a different name on the outfit does not follow.

## Filter a long list

<img src="https://raw.githubusercontent.com/Rappyr/Bavi-ShapeListPlus/main/.github/media/filter.gif" width="830" alt="Filter hundreds of shapes in two ways. By search: mouth wa is typed, only the matching shapes stay, and mouth_wa_1 opens the mouth. By category: the heading PUPIL is opened, and pupil_white inside it changes the pupils.">

- **By search:** type parts of a name. `mouth wa` finds `mouth_wa_1`.
- **By category:** many avatar creators put headings such as EYE, MOUTH and BROW in the list. Each heading becomes a group
  that you click to open or fold.
- **Non-Zero:** show only the shapes in use, for example to see what an expression is made of.

## Save and edit expression clips

Make a face with the sliders and press **Save as Clip**. A clip sets every shape that is saved in it. If you chose different
pupils or lashes for your avatar, leave those categories out, and your expressions do not change them.

<img src="https://raw.githubusercontent.com/Rappyr/Bavi-ShapeListPlus/main/.github/media/clips.png" width="830" alt="Save an expression as a clip. The same smile is saved both ways. With the PUPIL category saved, the smile brings heart pupils back. With PUPIL left out, she smiles and her pupils stay as they are. Below, the clip Smile is edited with sliders in the Clips window.">

**Clips…** opens a window with the clips your avatar uses. Click one to see it on the avatar, or press **Edit Clip** and
change it with the same sliders.

## More features

- **Snapping and range:** snap to 0 and 100 or to steps, and set values from -200 to 200 in Unity.
- **Copy and Paste:** move shape values from one mesh to another by name.
- **Default Unity List:** go back to Unity's list at any time.

**[Read how each feature works](https://github.com/Rappyr/Bavi-ShapeListPlus/blob/main/Documentation~/features.md)**

## Install

- **VRChat Creator Companion:** open https://rappyr.github.io/Bavi-Geometry-VPM/ and click **Add to VCC** (or add
  `https://rappyr.github.io/Bavi-Geometry-VPM/index.json` in *Settings ▸ Packages ▸ Add Repository*), then add
  **Bavi ShapeList+** to your project.
- **Manual:** download `com.bavi.shapesliders-<version>.zip` from
  [Releases](https://github.com/Rappyr/Bavi-ShapeListPlus/releases) and unzip it into `Packages/com.bavi.shapesliders`,
  or import the `.unitypackage`.

Then select a mesh and open its **BlendShapes** foldout.

## Requirements

| | |
|---|---|
| Unity | 2022.3 (tested 2022.3.22f1) or Unity 6 (tested 6000.0.67f1) |
| Works with | Modular Avatar 1.18 and 1.19 (not required) |
| Note | It replaces the Skinned Mesh Renderer's inspector. If another tool does too, only one of them shows. |

It needs no other package. For mesh editing, shape transfer and weight transfer, see its companion,
[Bavi-Geometry Tools](https://github.com/Rappyr/Bavi-Geometry-Tools).

## Credits

Made by Bird. Guided by Bird and generated with AI (Claude Code). No third-party code.
The pictures show the avatar [Milltina](https://booth.pm/en/items/6538026) by DOLOS art (@DOLOS_VRChat) wearing the
outfit [NEO Panda](https://booth.pm/en/items/8921754) by BITE. Both belong to their creators and are not part of this
package.

License: GPL-3.0-or-later ([LICENSE.md](LICENSE.md)).
