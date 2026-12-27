import json
import os
import bmesh
import sys
from pathlib import Path

import bpy
from mathutils import Euler, Matrix, Quaternion, Vector

source, output = map(Path, sys.argv[sys.argv.index("--") + 1:])
basis = Matrix(((1, 0, 0), (0, 0, 1), (0, 1, 0)))

images = {}
materials = {}


def vector(value):
    return Vector((value["x"], value["y"], value["z"]))


def material_for(part):
    color = part["color"]
    rgba = tuple(color[channel] for channel in "rgba")
    path = Path(part["texture"]) if part["texture"] else None
    ignore_alpha = part.get("ignoreAlpha", False)
    key = (part["name"], rgba, path, ignore_alpha)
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
            images[path] = bpy.data.images.load(str(path))
        texture = nodes.new("ShaderNodeTexImage")
        texture.image = images[path]
        material.node_tree.links.new(texture.outputs["Color"], shader.inputs["Base Color"])
        if not ignore_alpha:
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
    # Only the coordinate conversion is baked into the vertices. Mirrored
    # object and parent scales remain in the hierarchy and must not flip twice.
    flip = document.get("flipNormals", False)
    reverse = (basis.determinant() < 0) != flip
    triangles, slots = [], []
    for slot, part in enumerate(node["parts"]):
        indices = part["indices"]
        for index in range(0, len(indices), 3):
            a, b, c = indices[index:index + 3]
            triangles.append((a, c, b) if reverse else (a, b, c))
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
            [(basis @ vector(normal)) * (-1 if flip else 1) for normal in node["normals"]]
        )
    obj = bpy.data.objects.new(name, mesh)
    if node.get("shapes"):
        obj.shape_key_add(name="Basis", from_mix=False)
        for shape in node["shapes"]:
            key = obj.shape_key_add(name=shape["name"], from_mix=False)
            key.value = 0.0
            for delta in shape["deltas"]:
                key.data[delta["index"]].co += unit * (basis @ vector(delta["offset"]))
    return obj


import math
import struct
import zlib
from collections import defaultdict
from bisect import bisect_right
from array import array

def unity_matrix(m):
    result = Matrix((m[:3], m[3:6], m[6:9])).transposed()
    result = (basis @ result @ basis.transposed()).to_4x4()
    result.translation = unit * (basis @ Vector(m[9:]))
    return result


def trs(p, q, s):
    result = Matrix.LocRotScale(Vector(p) * unit, Quaternion((q[3], *q[:3])).normalized(), Vector(s))
    return basis.to_4x4() @ result @ basis.transposed().to_4x4()


def paths_for(bones):
    paths = {}
    for key in bones:
        parts = []
        current = key
        while current in bones and len(parts) < len(bones):
            parts.insert(0, bones[current]["name"])
            path = zlib.crc32("/".join(parts).encode())
            if paths.setdefault(path, key) != key:
                paths[path] = None
            current = bones[current]["parent"]
    return paths


def bindings(file, entry, paths, primary, humans, shape_targets):
    # Unity 2022.3 generic muscle clip, 28-byte GenericBinding records.
    base, size = entry["start"], entry["size"]
    file.seek(base)
    length = struct.unpack("<I", file.read(4))[0]
    if length > 4096:
        return
    name = file.read(length).decode("utf8", "replace")
    start = (length + 7) & ~3
    file.seek(base + start)
    header = file.read(68)
    if header[0] or any(header[4:32]):
        return
    offset = start + struct.unpack_from("<I", header, 64)[0] - 320
    if not start + 1332 < offset < size - 4:
        return
    file.seek(base + offset)
    count = struct.unpack("<I", file.read(4))[0]
    if not 0 < count <= 16384 or offset + 4 + 28 * count > size:
        return
    tracks, index = {}, 0
    skeletal = False
    muscles = {}
    morphs = {}
    for path, attr, typ, custom in struct.iter_unpack("<II12xIB3x", file.read(28 * count)):
        width = {1:3, 2:4, 3:3, 4:3}.get(attr) if typ == 4 else 1
        if typ == 95 and custom == 8 and 42 <= attr <= 136:
            skeletal = True
            muscles[attr] = index
        if typ == 4:
            skeletal = True
        if typ == 137 and custom == 20 and (path, attr) in shape_targets:
            morphs[path, attr] = index
        if not width:
            return
        key = paths.get(path)
        if key is not None and typ == 4 and attr in (1, 2, 3, 4):
            tracks.setdefault(key, {})[attr] = (index, width)
        index += width
    if muscles:
        primary = primary.intersection(humans)
        for key, spec in humans.items():
            axes = tuple(muscles.get(c) for c in spec["channels"])
            if any(i is not None for i in axes):
                tracks.setdefault(key, {})[95] = (axes, spec)
    matched = primary.intersection(tracks)
    minimum = 2 if entry.get("allowPartial") else max(2, math.ceil(0.8 * len(primary)))
    # Only explicit shape mode may take facial tracks from an incompatible rig.
    # A standalone shape clip has no skeleton coverage requirement.
    shapes_only = entry.get("shapesOnly") or not skeletal
    if shapes_only:
        if not morphs:
            return
        tracks.clear()
    elif len(matched) < minimum or not any(2 in tracks[k] or 4 in tracks[k] or 95 in tracks[k] for k in matched):
        return
    file.seek(base)
    if entry.get("rotationsOnly"):
        for track in tracks.values():
            track.pop(1, None)
            track.pop(3, None)
    keep = set(morphs.values()) if shapes_only else None
    return name, tracks, decode_curves(file.read(size), start, index, keep), morphs


def decode_curves(data, start, channels, keep=None):
    # Streamed keys store a cubic polynomial per segment, followed by dense and constant curves.
    pos = start + 1328
    words = struct.unpack_from("<I", data, pos)[0]
    pos += 4
    end = pos + words * 4
    streamed, frames, dense, rate, begin, samples = struct.unpack_from("<IIIffI", data, end)
    streamed = (streamed & 65535) + (streamed >> 16)
    if streamed + dense > channels or samples != frames * dense:
        raise ValueError("curve layout")
    dense_pos = end + 24
    const_pos = dense_pos + samples * 4 + 4
    constants = struct.unpack_from("<I", data, const_pos - 4)[0]
    if constants + streamed + dense != channels:
        raise ValueError("channel count")
    first, last = struct.unpack_from("<ff", data, const_pos + constants * 4)
    if not 0 < last - first <= 600 or not 1 <= rate <= 240:
        raise ValueError("clip timing")
    # Keep offsets into the serialized stream instead of millions of Python tuples.
    keys = defaultdict(lambda: (array("f"), array("I")))
    while pos < end:
        time, count = struct.unpack_from("<fI", data, pos)
        pos += 8
        if count > streamed or pos + count * 20 > end:
            raise ValueError("streamed frame")
        for _ in range(count):
            index = struct.unpack_from("<I", data, pos)[0]
            if index >= streamed:
                raise ValueError("streamed channel")
            if keep is None or index in keep:
                times, offsets = keys[index]
                times.append(time)
                offsets.append(pos + 4)
            pos += 20

    def sample(index, t):
        if index < streamed:
            times, offsets = keys[index]
            k = max(0, bisect_right(times, t + 1e-6) - 1)
            time = times[k]
            a, b, c, value = struct.unpack_from("<4f", data, offsets[k])
            dt = max(0, t - time)
            if time < -1e20 or k == len(times)-1 or not math.isfinite(c):
                return value
            return ((a * dt + b) * dt + c) * dt + value
        index -= streamed
        if index < dense:
            x = max(0, min(frames-1, (t-begin)*rate))
            i = int(x)
            left = struct.unpack_from("<f", data, dense_pos + 4*(i*dense + index))[0]
            right = struct.unpack_from("<f", data, dense_pos + 4*(min(i+1, frames-1)*dense + index))[0]
            return left + (right-left)*(x-i)
        return struct.unpack_from("<f", data, const_pos + 4*(index-dense))[0]
    return first, last, rate, sample


def shape_controls(rig, parts):
    # Drive shape keys from the armature Action so switching takes also switches
    # facial animation, including during Blender's FBX all-actions bake.
    controls = []
    for obj, node in parts:
        groups = defaultdict(list)
        for i, shape in enumerate(node.get("shapes") or []):
            if shape.get("channel") is None or shape["weight"] <= 0:
                continue
            key = obj.data.shape_keys.key_blocks[i+1]
            groups[shape["channel"]].append((shape["weight"], key))
        for channel, frames in groups.items():
            frames.sort(key=lambda pair: pair[0])
            group = []
            for weight, key in frames:
                prop = "USE_" + str(len(controls)) + "_" + str(len(group)) + "_" + key.name[:24]
                rig[prop] = 0.0
                path = '["' + bpy.utils.escape_identifier(prop) + '"]'
                key.slider_min, key.slider_max = -10, 10
                driver = key.driver_add("value").driver
                driver.type = 'AVERAGE'
                var = driver.variables.new()
                var.type = 'SINGLE_PROP'
                var.targets[0].id = rig
                var.targets[0].data_path = path
                group.append((weight, path))
            controls.append((node.get("shapePaths", []), channel, group))
    return controls


def write_actions(rig, names, bones, scene, rest, primary, native, parts):
    if not document.get("animations"):
        return
    paths = paths_for(bones)
    humans = {key: bone["human"] for key, bone in bones.items() if bone.get("human")}
    data = rig.animation_data_create()
    fps = bpy.context.scene.render.fps
    transforms = {}
    for key, name in names.items():
        bone = bones[key]
        parent = bone["parent"]
        actual = rig.data.bones[name].matrix_local
        correction = rest[key].inverted_safe() @ actual
        local = scene[key]
        p = tuple(vector(bone["position"]))
        q = tuple(bone["rotation"][axis] for axis in "xyzw")
        s = tuple(vector(bone["scale"]))
        if parent in names:
            local = scene[parent].inverted_safe() @ local
            parent_rest = rest[parent]
        else:
            parent_rest = Matrix.Identity(4)
        left = actual.inverted_safe() @ parent_rest @ local @ trs(p,q,s).inverted_safe()
        transforms[key] = left, correction, (p,q,s)

    controls = shape_controls(rig, parts)
    targets = {(p, channel) for paths_, channel, _ in controls for p in paths_}
    animated_paths = set()
    baked = []

    def bake(title, tracks, timing=None, morphs=None):
        first,last,rate,sample = timing or (0,0,1,None)
        steps = round((last-first)*rate)
        if steps * (len(tracks) + len(morphs or {})) > 2000000:
            raise ValueError("clip too large")
        # Mirror MotionClip.ChooseOrder using the same samples and scene rotations.
        gain = 0.0
        for key, track in tracks.items():
            if 4 not in track:
                continue
            index, _ = track[4]
            q = transforms[key][2][1]
            reference = Quaternion((q[3], *q[:3]))
            for t in (first, (first+last)/2, last):
                angles = tuple(math.radians(sample(index+j, t)) for j in range(3))
                gain += abs(reference.dot(Euler(angles, 'XYZ').to_quaternion()))
                gain -= abs(reference.dot(Euler(angles, 'ZXY').to_quaternion()))
        order = 'XYZ' if gain > 0.05 else 'ZXY'
        action = bpy.data.actions.new(title)
        action.use_fake_user = True
        slot = action.slots.new('OBJECT', rig.name)
        bag = action.layers.new('Pose').strips.new(type='KEYFRAME').channelbags.new(slot)
        try:
            for key, (left,right,defaults) in transforms.items():
                track = tracks.get(key,{})
                pose = rig.pose.bones[names[key]]
                previous = None
                values = [[] for _ in range(10)]
                for step in range(steps+1 if track else 1):
                    t = min(last, first + step/rate)
                    xyz = list(defaults)
                    for attr,(index,width) in track.items():
                        if attr == 95:
                            if 2 not in track and 4 not in track:
                                def quat(field):
                                    return Quaternion(tuple(width[field][axis] for axis in "wxyz"))
                                angles = []
                                for axis, channel in zip("xyz", index):
                                    v = sample(channel,t) if channel is not None else 0
                                    angles.append(width["sign"][axis]*abs(v)*width["max" if v>=0 else "min"][axis])
                                rot = quat("pre") @ Euler(angles, 'ZXY').to_quaternion() @ quat("post").conjugated()
                                xyz[1] = (rot.x, rot.y, rot.z, rot.w)
                            continue
                        components = tuple(sample(index+j,t) for j in range(width))
                        if attr == 4:
                            if 2 not in track:
                                rot = Euler(tuple(map(math.radians, components)), order).to_quaternion()
                                xyz[1] = (rot.x, rot.y, rot.z, rot.w)
                        else:
                            xyz[attr-1] = components
                    p,q,s = (left @ trs(*xyz) @ right).decompose()
                    if previous is not None and previous.dot(q)<0:
                        q.negate()
                    previous = q
                    for row,value in zip(values, (*p,*q,*s)):
                        if not math.isfinite(value):
                            raise ValueError("invalid pose")
                        row.extend((1+(t-first)*fps, value))
                for i,row in enumerate(values):
                    prop,axis = ('location',i) if i<3 else ('rotation_quaternion',i-3) if i<7 else ('scale',i-7)
                    curve = bag.fcurves.new(pose.path_from_id(prop), index=axis)
                    if max(row[1::2])-min(row[1::2]) < 1e-7:
                        row = row[:2]
                    curve.keyframe_points.add(len(row)//2)
                    curve.keyframe_points.foreach_set("co",row)
                    for point in curve.keyframe_points:
                        point.interpolation = 'LINEAR'
                    curve.update()
            for candidates, channel, group in controls:
                index = next((morphs[p, channel] for p in candidates if (p, channel) in (morphs or {})), None)
                rows = [[] for _ in group]
                for step in range(steps+1 if index is not None else 1):
                    t = min(last, first + step/rate)
                    value = sample(index, t) if index is not None else 0
                    if not math.isfinite(value):
                        raise ValueError("invalid shape weight")
                    hi = 0
                    while hi+1 < len(group) and group[hi][0] < value:
                        hi += 1
                    lower = group[hi-1][0] if hi else 0
                    factor = (value-lower)/(group[hi][0]-lower) if group[hi][0]>lower else 0
                    for j, row in enumerate(rows):
                        row.extend((1+(t-first)*fps, factor if j==hi else 1-factor if j==hi-1 else 0))
                for (_, path), row in zip(group, rows):
                    if any(abs(v)>1e-7 for v in row[1::2]):
                        animated_paths.add(path)
                    if max(row[1::2])-min(row[1::2]) < 1e-7:
                        row = row[:2]
                    curve = bag.fcurves.new(path)
                    curve.keyframe_points.add(len(row)//2)
                    curve.keyframe_points.foreach_set("co", row)
                    for point in curve.keyframe_points:
                        point.interpolation = 'LINEAR'
                    curve.update()
        except Exception:
            bpy.data.actions.remove(action)
            raise
        baked.append(action)
        action_names.append(action.name)
        return action

    bake("Scene Pose", {})
    by_file = defaultdict(list)
    for entry in document["clips"]:
        if native and entry.get("key") not in native:
            continue
        by_file[entry["path"]].append(entry)
    for path, entries in by_file.items():
        with open(path, "rb") as file:
            for entry in entries:
                try:
                    clip = bindings(file, entry, paths, primary, humans, targets)
                    if clip:
                        bake(*clip)
                        exported.add((path, entry["start"]))
                except (ValueError, IndexError, struct.error, OverflowError) as error:
                    print("Skipped clip", entry["start"], error)
    data.action = None
    # FBX skips actions containing paths to deleted properties.
    unused = {path for _, _, group in controls for _, path in group} - animated_paths
    if unused:
        for action in baked:
            curves = action.layers[0].strips[0].channelbags[0].fcurves
            for curve in list(curves):
                if curve.data_path in unused:
                    curves.remove(curve)
    # Keep manual sliders editable when no exported clip animates this channel.
    for obj, node in parts:
        if not node.get("shapes"):
            continue
        keys = obj.data.shape_keys
        if not keys.animation_data:
            continue
        for driver in list(keys.animation_data.drivers):
            path = driver.driver.variables[0].targets[0].data_path
            if path not in animated_paths:
                value_path = driver.data_path
                keys.driver_remove(value_path)
                keys.path_resolve(value_path[:-6]).value = 0.0
    for _, _, group in controls:
        for _, path in group:
            prop = bpy.utils.unescape_identifier(path[2:-2])
            if path not in animated_paths:
                del rig[prop]
            else:
                rig[prop] = 0.0



def attach_rig(parts):
    parts.sort(key=lambda pair: pair[1]["skinSize"], reverse=True)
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
    bones, scene, rest = {}, {}, {}
    for obj, node in parts:
        relative = inverse @ obj.matrix_world
        for bone in node["bones"]:
            key = bone["id"]
            if key in edits:
                continue
            edit = armature.edit_bones.new(bone["name"])
            bones[key] = bone
            scene[key] = relative @ unity_matrix(bone["scene"])
            rest[key] = relative @ unity_matrix(bone["rest"])
            edit.head = rest[key].translation
            rotation = rest[key].to_quaternion().to_matrix()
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
    write_actions(rig,names,bones,scene,rest,{b["id"] for b in parts[0][1]["bones"]},
                  set(parts[0][1].get("nativeClips") or []), parts)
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
action_names = []
exported = set()
link_skeletons(skinned)
bpy.context.view_layer.update()
if skinned and document.get("animations"):
    report = "Actions: " + ", ".join(action_names)
    if document.get("manual"):
        skipped = [entry.get("name") or str(entry["start"]) for entry in document["clips"]
                   if (entry["path"], entry["start"]) not in exported]
        if skipped:
            report += "\nSkipped / Пропущено: " + ", ".join(skipped)
    (source.parent / "actions.txt").write_text(report, encoding="utf-8")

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

if fmt != 2:
    bpy.ops.export_scene.fbx(
        filepath=str(output.with_name(output.name + ".fbx")),
        object_types={"EMPTY", "MESH", "ARMATURE", "LIGHT"},
        add_leaf_bones=False,
        use_mesh_modifiers=False,
        bake_anim=bool(action_names),
        bake_anim_use_nla_strips=False,
        bake_anim_use_all_actions=True,
        path_mode="RELATIVE",
        **(dict(axis_forward="Y", axis_up="Z", apply_unit_scale=True,
                apply_scale_options="FBX_SCALE_UNITS", mesh_smooth_type="FACE",
                use_tspace=True) if ue else {}),
    )
if fmt != 1:
    for image in images.values():
        image.pack()
        image.filepath = "//" + Path(os.path.relpath(image.filepath, output.parent)).as_posix()
    bpy.ops.wm.save_as_mainfile(filepath=str(output.with_name(output.name + ".blend")), relative_remap=False)
