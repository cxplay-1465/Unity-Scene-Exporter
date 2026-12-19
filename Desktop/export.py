import json
import shutil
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
    material = bpy.data.materials.new(part["name"])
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


def create_object(node):
    if not node["vertices"]:
        obj = bpy.data.objects.new(node["name"], None)
        obj.empty_display_type = "PLAIN_AXES"
        return obj
    mesh = bpy.data.meshes.new(node["name"])
    vertices = [basis @ vector(value) for value in node["vertices"]]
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
    mesh.update()
    if len(node["normals"]) == len(vertices):
        mesh.normals_split_custom_set_from_vertices(
            [basis @ vector(normal) for normal in node["normals"]]
        )
    return bpy.data.objects.new(node["name"], mesh)


bpy.ops.object.select_all(action="SELECT")
bpy.ops.object.delete(use_global=False)
objects = []
for node in json.loads(source.read_text(encoding="utf-8-sig"))["nodes"]:
    obj = create_object(node)
    bpy.context.collection.objects.link(obj)
    if node["parent"] >= 0:
        obj.parent = objects[node["parent"]]
    rotation = node["rotation"]
    unity_rotation = Quaternion(tuple(rotation[channel] for channel in "wxyz"))
    obj.location = basis @ vector(node["position"])
    obj.rotation_mode = "QUATERNION"
    obj.rotation_quaternion = (basis @ unity_rotation.to_matrix() @ basis).to_quaternion()
    obj.scale = basis @ vector(node["scale"])
    objects.append(obj)

for image in images.values():
    relative = image.filepath[2:]
    image.filepath = str(output.parent / relative)

bpy.ops.export_scene.fbx(
    filepath=str(output.with_name(output.name + ".fbx")),
    object_types={"EMPTY", "MESH"},
    path_mode="RELATIVE",
)
for image in images.values():
    image.pack()
    image.filepath = "//" + Path(image.filepath).relative_to(output.parent).as_posix()
bpy.ops.wm.save_as_mainfile(filepath=str(output.with_name(output.name + ".blend")), relative_remap=False)


