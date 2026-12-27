"""Run with blender -b --factory-startup --python-exit-code 1 -P tests/animation_tracks.py"""
import json
from pathlib import Path
import runpy
import struct
import sys
import tempfile

import bpy


def xyz(x, y, z):
    return dict(x=x, y=y, z=z)


zero, one = xyz(0, 0, 0), xyz(1, 1, 1)
rotation = dict(w=1, **zero)
matrix = [1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0]


def bone(i):
    human = dict(channels=[-1, -1, 42+i], pre=rotation, post=rotation,
                 sign=one, min=xyz(-1, -1, -1), max=one)
    return dict(name=f"Joint{i}", id=i, parent=-1, position=zero, rotation=rotation,
                scale=one, scene=matrix, rest=matrix, human=human)


def clip(folder, name, muscles=False, isolate=False, path=7):
    # The shape channel follows the optional muscle channels.
    bindings = [(0, 42, 95, 8), (0, 43, 95, 8)] if muscles else []
    bindings.append((path, 11, 137, 20))
    values = [v for k in (0, 1, 0) for v in ([0.5*k, -0.5*k] if muscles else []) + [100*k]]
    data = bytearray(struct.pack("<I", len(name)) + name.encode())
    data.extend(bytes(-len(data) % 4))
    start = len(data)
    data.extend(bytes(1328))
    if isolate:
        # The streamed decoder must retain channel 2 without renumbering it.
        stream = bytearray()
        for frame in range(3):
            stream.extend(struct.pack("<fI", frame / 2, len(bindings)))
            for index in range(len(bindings)):
                value = values[frame * len(bindings) + index]
                stream.extend(struct.pack("<I4f", index, 0, 0, 0, value))
        data.extend(struct.pack("<I", len(stream) // 4))
        data.extend(stream)
        data.extend(struct.pack("<IIIffIIff", len(bindings), 0, 0, 2, 0, 0, 0, 0, 1))
    else:
        data.extend(struct.pack("<IIIIffI", 0, 0, 3, len(bindings), 2, 0, len(values)))
        data.extend(struct.pack(f"<{len(values)}fIff", *values, 0, 0, 1))
    data.extend(bytes(64))
    struct.pack_into("<I", data, start + 64, len(data)-start+320)
    data.extend(struct.pack("<I", len(bindings)))
    for row in bindings:
        data.extend(struct.pack("<II12xIB3x", *row))
    file = folder / name
    file.write_bytes(data)
    return dict(path=str(file), start=0, size=len(data), shapesOnly=isolate)


def check(file):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    fbx = file.suffix == ".fbx"
    if fbx:
        bpy.ops.import_scene.fbx(filepath=str(file))
    else:
        bpy.ops.wm.open_mainfile(filepath=str(file))
    rig = next(obj for obj in bpy.context.scene.objects if obj.type == "ARMATURE")
    keys = next(obj.data.shape_keys for obj in bpy.context.scene.objects if obj.type == "MESH")
    assert not any("Missing" in a.name for a in bpy.data.actions)
    for title in ("Solo", "Isolate", "Together"):
        def action(kind):
            return next(a for a in bpy.data.actions if title in a.name and a.slots[0].target_id_type == kind)
        take = action("OBJECT")
        rig.animation_data_create().action = take
        if fbx:
            keys.animation_data_create().action = action("KEY")
        first, last = take.frame_range
        bpy.context.scene.frame_set(round(first))
        initial = rig.pose.bones["Joint0"].matrix_basis.to_quaternion()
        assert abs(keys.key_blocks["Blink"].value) < 0.001
        bpy.context.scene.frame_set(round((first+last)/2))
        angle = initial.rotation_difference(rig.pose.bones["Joint0"].matrix_basis.to_quaternion()).angle
        assert abs(angle - (0.5 if title == "Together" else 0)) < 0.002, (title, angle)
        assert abs(keys.key_blocks["Blink"].value - 1) < 0.001
        bpy.context.scene.frame_set(round(last))
        assert abs(keys.key_blocks["Blink"].value) < 0.001
        print(file.suffix, title, "OK")


with tempfile.TemporaryDirectory() as tmp:
    folder = Path(tmp)
    part = dict(name="Test", indices=[0, 1, 2], texture=None, color=dict(r=1, g=1, b=1, a=1),
                scale=one, offset=zero)
    shape = dict(name="Blink", channel=11, weight=100, deltas=[dict(index=1, offset=xyz(0, 0.2, 0))])
    node = dict(name="Probe", parent=-1, position=zero, rotation=rotation, scale=one,
                vertices=[zero, xyz(1, 0, 0), xyz(0, 1, 0)], normals=[], uv=[], parts=[part],
                bones=[bone(0), bone(1)], weights=[[dict(bone=i % 2, weight=1)] for i in range(3)],
                skinSize=2, shapes=[shape], shapePaths=[7])
    clips = [clip(folder, "Solo"), clip(folder, "Isolate", True, True),
             clip(folder, "Together", True), clip(folder, "Missing", path=99)]
    src = folder / "test.json"
    src.write_text(json.dumps(dict(nodes=[node], clips=clips, animations=True)))
    output = folder / "test"
    sys.argv = ["export.py", "--", str(src), str(output)]
    runpy.run_path(str(Path(__file__).resolve().parents[1] / "Desktop" / "export.py"))
    for extension in (".blend", ".fbx"):
        check(output.with_suffix(extension))
