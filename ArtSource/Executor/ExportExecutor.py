"""Export the open Executor_EX01 source into the Unity project beside it."""

import json
from pathlib import Path

import bpy


source = Path(bpy.data.filepath)
if source.name != "Executor_EX01.blend":
    raise ValueError("Open the original Executor_EX01.blend before running this export.")

destination = source.parent / "Assets" / "Art" / "Security Route" / "Executor"
destination.mkdir(parents=True, exist_ok=True)

root = bpy.data.objects["EXECUTOR_EX01_Root"]
bpy.context.scene.frame_set(1)
bpy.ops.object.select_all(action="DESELECT")
for part in (root, *root.children_recursive):
    part.select_set(True)
bpy.context.view_layer.objects.active = root

bpy.ops.export_scene.fbx(
    filepath=str(destination / "Executor_EX01.fbx"),
    use_selection=True,
    axis_forward="-Z",
    axis_up="Y",
    object_types={"MESH", "EMPTY"},
    use_mesh_modifiers=True,
    use_custom_props=False,
    bake_anim=True,
    bake_anim_use_nla_strips=False,
    bake_anim_use_all_actions=False,
    bake_anim_step=1.0,
    bake_anim_simplify_factor=0.25,
    add_leaf_bones=False,
    path_mode="STRIP",
)

for filename in ("Decal_MERIDIAN_Albedo.png", "EX-01_Albedo.png"):
    image = bpy.data.images[filename]
    (destination / filename).write_bytes(image.packed_file.data)

materials = []
for material in bpy.data.materials:
    if material.node_tree is None:
        continue
    principled = next(
        (node for node in material.node_tree.nodes if node.type == "BSDF_PRINCIPLED"),
        None,
    )
    if principled is None:
        continue
    inputs = principled.inputs
    materials.append({
        "Name": material.name,
        "Color": list(inputs["Base Color"].default_value),
        "Metallic": inputs["Metallic"].default_value,
        "Smoothness": 1.0 - inputs["Roughness"].default_value,
        "Emission": list(inputs["Emission Color"].default_value),
        "Intensity": inputs["Emission Strength"].default_value,
    })

(destination / "ExecutorSurfaceSource.json").write_text(
    json.dumps({"Materials": materials}, indent=2),
    encoding="utf-8",
)

