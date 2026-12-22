# Bavi ShapeList+: features

How each feature works, with its options and limits. To install the package, see the
[main page](https://github.com/Rappyr/Bavi-ShapeListPlus#install).

Everything here is in the **BlendShapes** foldout of the Skinned Mesh Renderer's inspector. Select a mesh to see it. Undo
works for shape values and for clip edits.

- [Sync by name](#sync-by-name)
- [Recording](#recording)
- [Search and categories](#search-and-categories)
- [Non-Zero and Shared](#non-zero-and-shared)
- [Snapping](#snapping)
- [Range](#range)
- [Copy and Paste](#copy-and-paste)
- [Save as Clip](#save-as-clip)
- [Leave shapes out of clips](#leave-shapes-out-of-clips)
- [Clips window](#clips-window)
- [Modular Avatar](#modular-avatar)
- [Default Unity List](#default-unity-list)

## Sync by name

Changes a shape on several meshes at once, so the outfit keeps fitting the body.

1. Select the body, or any other mesh of the avatar.
2. Leave **Sync by name** ticked.
3. Move a slider. Each synced mesh that has a shape with exactly the same name gets the same value.

The number after a name, such as **+6**, says how many other meshes change with it. Hold the pointer over the name to see
which.

### Choose the synced meshes

<img src="https://raw.githubusercontent.com/Rappyr/Bavi-ShapeListPlus/main/.github/media/sync-groups.png" width="830" alt="Choose which meshes are synced. The pull-down lists the avatar and the outfit as groups. The outfit is open, and Waist belt2 is not ticked, so it keeps its values. Below, an orange +4 beside Waist_wide shows that the values differ, and Match Meshes makes them the same.">

By default, all meshes of the avatar are synced. Open the **N meshes synced** pull-down to change that. It lists the avatar's
other meshes in groups: the avatar's meshes, each outfit prefab, and each other child object. Tick a group to sync all of
it, or open it to tick single meshes. The choice is remembered for each mesh.

### Match Meshes

The **+** number is orange when the meshes have different values. **Match Meshes** sets every synced mesh to the selected
mesh's value, for each shape that differs. For one shape, use **Match Meshes to This Value** in its ⋮ menu.

**Limit:** the names must be exactly the same. A shape named `Waist_wide` on the body does not change `waist wide` on a
skirt.

## Recording

Animates a shape on the body and the outfit together, for example for a body slider in your avatar's menu.

<img src="https://raw.githubusercontent.com/Rappyr/Bavi-ShapeListPlus/main/.github/media/recording.png" width="830" alt="Record one slider, key every mesh. Waist_wide is moved to 100 while the Animation window records, and the body, skirt, top and three belts each have a key at that frame.">

1. Press record in Unity's Animation window.
2. Move a slider. Every synced mesh gets a key at the same value, also a mesh that already had that value.

**Limit:** the Animation window records only what is under its object. A mesh outside it is not changed, and the panel says
so.

## Search and categories

Finds a shape in a long list.

<img src="https://raw.githubusercontent.com/Rappyr/Bavi-ShapeListPlus/main/.github/media/filter.gif" width="830" alt="Filter hundreds of shapes in two ways. By search: mouth wa is typed, only the matching shapes stay, and mouth_wa_1 opens the mouth. By category: the heading PUPIL is opened, and pupil_white inside it changes the pupils.">

**Search** takes words in any order. Upper and lower case, full-width characters and separators (`_ - .` and space) do not
count, so `mouth wa` finds `mouth_wa_1`.

**Categories** come from the separator shapes many avatar creators put in the list, such as `===== Eye =====`. Click a
heading to fold it. Shapes that start with `vrc.` get a **VRC** category. **Expand All** and **Collapse All** are over the
list, beside the **Categories** button that turns the headings off and on. Drag the grip under the list to show more rows.

| ⚙ Settings | What it does | Default |
|---|---|---|
| Separator shapes | The creator's separator shapes make categories. | On |
| VRC shapes | VRChat's shapes get a VRC category. | On |
| Long lists start folded | A list of over 60 shapes opens with its categories closed. | On |
| Row shading | Every other row is a shade lighter. | Off |

**Limit:** a mesh without separator shapes has no categories, except VRC. Its list stays in the creator's order.

## Non-Zero and Shared

**Non-Zero** shows only the shapes whose value is not 0. Use it to see what an expression or a body is made of.

**Shared** is there when you select several meshes. It shows only the shapes that more than one of them has. Each selected
mesh has a section and a color in the list; **Mesh colors** in ⚙ Settings turns the colors off. With **Sync by name** on, a
shape they share is listed once, under the first mesh that has it.

Both work together with the search. **Set Shown Shapes to 0** in the panel's ⋮ menu then resets only what you see. Without a
search or filter it is **Set All Shapes to 0**.

## Snapping

Makes a dragged slider land on round values. Choose it in ⚙ Settings ▸ **Snap**.

| Snap | The slider lands on |
|---|---|
| Off | Any value |
| 0 and 100 (default) | 0, 100, -100 and the ends of the range, when the slider comes close |
| Ticks (Ends, Quarters and 0) | The ends of the range, its quarters and 0, when the slider comes close |
| Every 1, 5, 10 or 25 | Steps of that size |

Hold **Ctrl** (Cmd on a Mac) while you drag to turn snapping off for that drag. When Snap is Off, Ctrl turns it on.

## Range

Sets how far the sliders go: **0 to 100**, **-100 to 100**, **0 to 200** or **-200 to 200**, in ⚙ Settings ▸ **Range**. The number
field takes any value, whatever the range is.

Unity can clamp shape values to 0 to 100 with its **Clamp BlendShapes** Player Setting. The first time you set a value outside
0 to 100, the package turns that setting off in Edit Mode, so you can see the value. It is on again in Play Mode.

**Limit:** VRChat clamps shape values to 0 to 100. The uploaded avatar uses 0 or 100 in place of a value outside that, so the
number field of such a value is tinted orange.

## Copy and Paste

Moves shape values between meshes, avatars or projects. They are copied as text, by name.

| Menu | Choices |
|---|---|
| **Copy ▾** | All, non-zero or shown values |
| **Paste ▾** | Replace the values, or add to them. With a search or filter: only for the shown shapes |

Paste changes only the mesh (or meshes) you selected. The synced meshes stay as they are. A copied name that has no shape on the mesh is
listed in the Console.

For one shape, its ⋮ menu has **Copy Value** and **Paste Value**.

## Save as Clip

*New in 1.1.0.* Saves shape values as an animation clip, without the Animation window.

<img src="https://raw.githubusercontent.com/Rappyr/Bavi-ShapeListPlus/main/.github/media/clips.png" width="830" alt="Save an expression as a clip. The same smile is saved both ways. With the PUPIL category saved, the smile brings heart pupils back. With PUPIL left out, she smiles and her pupils stay as they are. Below, the clip Smile is edited with sliders in the Clips window.">

1. Make the face or body with the sliders.
2. Press **Save as Clip ▾** under the list, and choose which values to save.
3. Name the file.

| Choice | Saves |
|---|---|
| Non-Zero Values… | The shapes whose value is not 0 |
| All Values… | Every shape, also those at 0 |
| Shown Values… | The shapes the search or a filter shows |
| Clipboard Values… | Copied values. This one is in the Clips window's **Save as Clip ▾** |

The number after each choice is how many shapes it saves. The clip has one key at frame 0 for each shape, on the selected
mesh and on each synced mesh with that shape. To save one shape alone, use **Save as Clip…** in its ⋮ menu.

If you save over a clip, it stays the same asset, so an animator that uses it plays the new values. Undo brings back what it
held.

## Leave shapes out of clips

*New in 1.1.0.* Keeps your face customization, such as lashes, pupils and face shape, out of the expressions you save.

- **A category:** click the clip icon on its heading. Crossed out means its shapes are left out. Click again to save them.
- **One shape:** choose **Leave Out of Clips** in its ⋮ menu.

This applies to every **Save as Clip** choice for that mesh. The one exception is **Save as Clip…** in a shape's ⋮ menu,
which always saves that shape. The panel says how many shapes a save left out.

The choice is remembered on your computer for the mesh, in every scene and project. For a face with 100 or more shapes, an
edited copy with the same shapes uses the same choice.

**Limit:** clips you already have do not change.

## Clips window

*New in 1.1.0.* Shows, edits and takes values from the clips your avatar uses for the selected mesh.

<img src="https://raw.githubusercontent.com/Rappyr/Bavi-ShapeListPlus/main/.github/media/clips-window.gif" width="830" alt="Preview and edit clips in the Clips window. Happy is shown on the avatar, Blink is stepped through its three key frames, and the mouth of Wink is opened with a slider.">

Open it with **Clips…** under the list, or drop a clip on the list. At the left are the avatar's clips that key this mesh.
Search there to find the project's other clips too.

### Preview

Click a clip to see its shape values on the avatar. The mesh is not changed, and the avatar is not posed. The eye button
turns the preview on and off. A clip with several key frames has **Frame** buttons that step through them.

### Paste onto the mesh

1. Tick the shapes you want.
2. Press **Paste N onto Body** (the button names your mesh).

This sets the clip's values on that mesh only. The synced meshes stay as they are.

### Edit Clip

1. Press **Edit Clip**. The clip's side turns red.
2. Move the sliders. Each change is keyed in the clip at once, on this mesh and on each synced mesh with the shape.
3. Press **Done**.

| Button | What it does |
|---|---|
| Mesh Shapes | Also lists the shapes the clip does not key. Move one to add it. |
| All Frames | A change sets the shape at every key frame. When it is off, only at the key frame shown. |
| ⋮ ▸ Remove from Clip | Takes the shape out of the clip. |
| Paste ▾ | Puts copied values into the clip, for this mesh only. |

**Limits:** a clip inside a model file can be previewed, not edited. The preview needs the avatar in the scene; it does not
show on a prefab file.

## Modular Avatar

The package works with Modular Avatar and does not need it. Modular Avatar's **Blendshape Sync** copies a shape from one mesh to
another. By default, such a shape is changed here like any other.

Turn on ⚙ Settings ▸ **Leave MA-synced shapes** to leave those shapes to Modular Avatar. Their sliders are then grayed,
and Save as Clip leaves them out.

## Default Unity List

To use Unity's BlendShapes list, choose **Default Unity List** in the panel's ⋮ menu. To come back, choose **ShapeList+ ▸
Bavi ShapeList+** in the Skinned Mesh Renderer's ⋮ menu.

Unity's features work in both lists: a prefab override is bold with a blue bar, an animated shape has the Animation window's
tint, and a right-click on a row opens Unity's menu.

[Back to the main page](https://github.com/Rappyr/Bavi-ShapeListPlus#readme)
