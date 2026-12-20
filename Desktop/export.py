import json
import shutil
import bmesh
import sys
from pathlib import Path

import bpy
from mathutils import Matrix, Quaternion, Vector

source, output = map(Path, sys.argv[sys.argv.index("--") + 1:])
basis = Matrix(((1, 0, 0), (0, 0, 1), (0, 1, 0)))
texture_dir = output.with_name(output.name + "_Textures")
images = {}
materials = {}


def vector(value):
    return Vector((value["x"], value["y"], value["z"]))


def material_for(part):
    color = part["color"]
    rgba = tuple(color[channel] for channel in "rgba")
    path = Path(part["texture"]) if part["texture"] else None
    key = (part["name"], rgba, path)
    if key in materials:
        return materials[key]
    name = part["name"]
    if ue and ue["prefixes"] and not name.startswith("M_"):
        name = "M_" + name
    material = bpy.data.materials.new(name)
    materials[key] = material
    material.diffuse_color = rgba
    material.use_nodes = True
    nodes = material.node_tree.nodes
    shader = nodes.get("Principled BSDF")
    shader.inputs["Base Color"].default_value = rgba
    shader.inputs["Alpha"].default_value = rgba[3]
    if path and path.is_file():
        if path not in images:
            texture_dir.mkdir(exist_ok=True)
            copied = texture_dir / path.name
            index = 2
            while copied.exists():
                copied = texture_dir / f"{path.stem}_{index}{path.suffix}"
                index += 1
            shutil.copyfile(path, copied)
            images[path] = bpy.data.images.load(str(copied))
            images[path].filepath = "//" + copied.relative_to(output.parent).as_posix()
        texture = nodes.new("ShaderNodeTexImage")
        texture.image = images[path]
        material.node_tree.links.new(texture.outputs["Color"], shader.inputs["Base Color"])
        material.node_tree.links.new(texture.outputs["Alpha"], shader.inputs["Alpha"])
    return material


def create_light(name, light):
    kind = ("SPOT", "SUN", "POINT", "AREA", "AREA")[light["kind"]]
    data = bpy.data.lights.new(name, kind)
    data.color = vector(light["color"])
    data.energy = light["intensity"] * (1 if kind == "SUN" else 10)
    if kind != "SUN":
        data.use_custom_distance = True
        data.cutoff_distance = max(0.01, light["range"])
    if kind == "SPOT":
        from math import radians
        data.spot_size = radians(light["angle"])
        data.spot_blend = max(0, 1 - light["innerAngle"] / max(0.01, light["angle"]))
    lamp = bpy.data.objects.new(name, data)
    bpy.context.collection.objects.link(lamp)
    lamp.hide_render = lamp.hide_viewport = not light["enabled"]
    # Unity's local +Z becomes Blender +Y. Blender lights point along local -Z.
    lamp.rotation_euler.x = 1.57079632679
    return lamp


def create_object(node):
    if not node["vertices"]:
        obj = bpy.data.objects.new(node["name"], None)
        obj.empty_display_type = "PLAIN_AXES"
        return obj
    name = node["name"]
    if ue and ue["prefixes"]:
        name = ("SK_" if node.get("bones") else "SM_") + (name[3:] if name.startswith(("SM_", "SK_")) else name)
    mesh = bpy.data.meshes.new(name)
    vertices = [unit * (basis @ vector(value)) for value in node["vertices"]]
    triangles, slots = [], []
    for slot, part in enumerate(node["parts"]):
        indices = part["indices"]
        for index in range(0, len(indices), 3):
            a, b, c = indices[index:index + 3]
            triangles.append((a, b, c))
            slots.append(slot)
    mesh.from_pydata(vertices, [], triangles)
    for part in node["parts"]:
        mesh.materials.append(material_for(part))
    for polygon, slot in zip(mesh.polygons, slots):
        polygon.material_index = slot
        polygon.use_smooth = len(node["normals"]) == len(vertices)
    if len(node["uv"]) == len(vertices):
        uv = mesh.uv_layers.new()
        for loop in mesh.loops:
            value = node["uv"][loop.vertex_index]
            part = node["parts"][slots[loop.index // 3]]
            uv.data[loop.index].uv = tuple(
                value[axis] * part["scale"][axis] + part["offset"][axis] for axis in "xy"
            )
    if ue and len(node.get("uv2", [])) == len(vertices):
        if not mesh.uv_layers:
            mesh.uv_layers.new(name="UV0")
        second = mesh.uv_layers.new(name="UV1")
        for loop in mesh.loops:
            coord = node["uv2"][loop.vertex_index]
            second.data[loop.index].uv = (coord["x"], coord["y"])
        mesh.uv_layers.active_index = 0
    mesh.update()
    if len(node["normals"]) == len(vertices):
        mesh.normals_split_custom_set_from_vertices(
            [basis @ vector(normal) for normal in node["normals"]]
        )
    obj = bpy.data.objects.new(name, mesh)
    if node.get("shapes"):
        obj.shape_key_add(name="Basis", from_mix=False)
        for shape in node["shapes"]:
            key = obj.shape_key_add(name=shape["name"], from_mix=False)
            for delta in shape["deltas"]:
                key.data[delta["index"]].co += unit * (basis @ vector(delta["offset"]))
    return obj


def attach_rig(parts):
    first = parts[0][0]
    armature = bpy.data.armatures.new(first.name + "_Rig")
    rig = bpy.data.objects.new(armature.name, armature)
    bpy.context.collection.objects.link(rig)
    rig.parent = first.parent
    rig.matrix_world = first.matrix_world.copy()
    bpy.context.view_layer.update()
    inverse = rig.matrix_world.inverted_safe()
    bpy.context.view_layer.objects.active = rig
    rig.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT")
    edits, names, parents = {}, {}, {}
    for obj, node in parts:
        relative = inverse @ obj.matrix_world
        for bone in node["bones"]:
            key = bone["id"]
            if key in edits:
                continue
            edit = armature.edit_bones.new(bone["name"])
            edit.head = relative @ (unit * (basis @ vector(bone["position"])))
            q = Quaternion(tuple(bone["rotation"][axis] for axis in "wxyz"))
            rotation = relative.to_3x3() @ basis @ q.to_matrix() @ basis.transposed()
            edit.tail = edit.head + rotation.col[1].normalized() * (0.08 * unit)
            edit.align_roll(rotation.col[2])
            edits[key] = edit
            names[key] = edit.name
            parents[key] = bone["parent"]
    for key, edit in edits.items():
        if parents[key] in edits:
            edit.parent = edits[parents[key]]
            length = (edit.head - edit.parent.head).length
            if length > 0.0001:
                edit.length = length * 0.6
    bpy.ops.object.mode_set(mode="OBJECT")
    for obj, node in parts:
        groups = {}
        for index, row in enumerate(node["weights"]):
            total = sum(entry["weight"] for entry in row)
            for entry in row:
                key = entry["bone"]
                if key not in groups:
                    groups[key] = obj.vertex_groups.new(name=names[key])
                groups[key].add([index], entry["weight"] / total, "REPLACE")
        obj.modifiers.new("Armature", "ARMATURE").object = rig
        world = obj.matrix_world.copy()
        obj.parent = rig
        obj.matrix_parent_inverse = inverse
        obj.matrix_basis = world
    rig.select_set(False)


def link_skeletons(parts):
    # A mesh can bridge several previously disjoint subsets of the same skeleton.
    groups = []
    for obj, node in parts:
        keys = {bone["id"] for bone in node["bones"]}
        members = [(obj, node)]
        remaining = []
        for other, meshes in groups:
            if keys.isdisjoint(other):
                remaining.append((other, meshes))
            else:
                keys.update(other)
                members.extend(meshes)
        groups = remaining + [(keys, members)]
    for _, meshes in groups:
        attach_rig(meshes)


bpy.ops.object.select_all(action="SELECT")
bpy.ops.object.delete(use_global=False)
# Keep a matrix for skipped joint transforms so attachments retain their world space.
parents = []
skinned = []
document = json.loads(source.read_text(encoding="utf-8-sig"))
fmt = document.get("format", 0)
ue = document.get("unreal")
unit = 100.0 if ue else 1.0
if ue:
    # Unreal's FBX importer reflects Y. Map Unity forward/right/up to X/-Y/Z first.
    basis = Matrix(((0, 0, 1), (-1, 0, 0), (0, 1, 0)))
    bpy.context.scene.unit_settings.system = "METRIC"
    bpy.context.scene.unit_settings.scale_length = 0.01
for node in document["nodes"]:
    parent, inherited = parents[node["parent"]] if node["parent"] >= 0 else (None, Matrix.Identity(4))
    rotation = node["rotation"]
    unity_rotation = Quaternion(tuple(rotation[channel] for channel in "wxyz"))
    location = unit * (basis @ vector(node["position"]))
    orientation = (basis @ unity_rotation.to_matrix() @ basis.transposed()).to_quaternion()
    scale = basis @ vector(node["scale"])
    if ue:
        scale.y = -scale.y
    if node.get("skipJoint"):
        parents.append((parent, inherited @ Matrix.LocRotScale(location, orientation, scale)))
        continue
    obj = create_object(node)
    bpy.context.collection.objects.link(obj)
    obj.parent = parent
    obj.matrix_parent_inverse = inherited
    obj.location = location
    obj.rotation_mode = "QUATERNION"
    obj.rotation_quaternion = orientation
    obj.scale = scale
    if node.get("light"):
        lamp = create_light(node["name"] + "_Light", node["light"])
        lamp.parent = obj
    if node.get("bones"):
        skinned.append((obj, node))
    parents.append((obj, Matrix.Identity(4)))

bpy.context.view_layer.update()
link_skeletons(skinned)
bpy.context.view_layer.update()

if ue:
    for obj in list(bpy.context.scene.objects):
        if obj.type != "MESH" or not obj.data.polygons or obj.find_armature():
            continue
        if ue["lightUV"]:
            layers = obj.data.uv_layers
            if not layers:
                layers.new(name="UV0")
            if len(layers) == 1:
                layers.new(name="Lightmap")
                layers.active_index = 1
                bpy.ops.object.select_all(action="DESELECT")
                obj.select_set(True)
                bpy.context.view_layer.objects.active = obj
                bpy.ops.object.mode_set(mode="EDIT")
                bpy.ops.mesh.select_all(action="SELECT")
                bpy.ops.uv.smart_project(island_margin=0.02)
                bpy.ops.object.mode_set(mode="OBJECT")
                layers.active_index = 0
                layers[0].active_render = True
        if ue["hull"] and len(obj.data.vertices) >= 4:
            bm = bmesh.new()
            for v in obj.data.vertices:
                bm.verts.new(v.co)
            bmesh.ops.remove_doubles(bm, verts=list(bm.verts), dist=0.001)
            if len(bm.verts) >= 4:
                result = bmesh.ops.convex_hull(bm, input=list(bm.verts))
                bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")
                if bm.faces and all(e.is_manifold for e in bm.edges) and abs(bm.calc_volume()) > 1e-6:
                    hull = bpy.data.meshes.new("UCX_" + obj.name + "_00")
                    bm.to_mesh(hull)
                    helper = bpy.data.objects.new(hull.name, hull)
                    bpy.context.collection.objects.link(helper)
                    helper.parent = obj.parent
                    helper.matrix_world = obj.matrix_world.copy()
            bm.free()
    bpy.context.view_layer.update()

for image in images.values():
    relative = image.filepath[2:]
    image.filepath = str(output.parent / relative)

if fmt != 2:
    bpy.ops.export_scene.fbx(
        filepath=str(output.with_name(output.name + ".fbx")),
        object_types={"EMPTY", "MESH", "ARMATURE", "LIGHT"},
        add_leaf_bones=False,
        use_mesh_modifiers=False,
        bake_anim=False,
        path_mode="RELATIVE",
        **(dict(axis_forward="Y", axis_up="Z", apply_unit_scale=True,
                apply_scale_options="FBX_SCALE_UNITS", mesh_smooth_type="FACE",
                use_tspace=True) if ue else {}),
    )
if fmt != 1:
    for image in images.values():
        image.pack()
        image.filepath = "//" + Path(image.filepath).relative_to(output.parent).as_posix()
    bpy.ops.wm.save_as_mainfile(filepath=str(output.with_name(output.name + ".blend")), relative_remap=False)
