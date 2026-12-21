"""Run with blender -b --factory-startup --python-exit-code 1 --python tests/unreal_winding.py"""
import json
import runpy
import sys
import tempfile
from pathlib import Path

import bpy


def xyz(x, y, z):
    return dict(x=x, y=y, z=z)


def test_export(folder, unreal, custom, flip, mirror):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    node = dict(name="Probe", parent=-1, position=xyz(0, 0, 0), scale=xyz(1, 1, 1),
                rotation=dict(w=1, **xyz(0, 0, 0)),
                vertices=[xyz(0, 0, 0), xyz(1, 0, 0), xyz(0, 1, 0)],
                normals=[xyz(0, 0, 1)] * 3 if custom else [],
                uv=[xyz(0, 0, 0), xyz(1, 0, 0), xyz(0, 1, 0)],
                parts=[dict(indices=[0, 1, 2], name="Test", texture=None,
                            color=dict(r=1, g=1, b=1, a=1), scale=xyz(1, 1, 1), offset=xyz(0, 0, 0))])
    opts = dict(prefixes=True, lightUV=False, hull=False) if unreal else None
    src = folder / "scene.json"
    parent = dict(name="Parent", parent=-1, position=xyz(0, 0, 0), scale=xyz(mirror, 1, 1),
                  rotation=node["rotation"], vertices=[])
    node["parent"] = 0
    src.write_text(json.dumps(dict(nodes=[parent, node], unreal=opts, format=1, flipNormals=flip)))
    output = folder / "probe"
    sys.argv = ["export.py", "--", str(src), str(output)]
    runpy.run_path(str(Path(__file__).resolve().parents[1] / "Desktop" / "export.py"))
    mesh = next(iter(bpy.data.meshes))
    expected = [0, 1, 2] if flip else [0, 2, 1]
    assert list(mesh.polygons[0].vertices) == expected
    for loop in mesh.loops:
        uv = mesh.uv_layers[0].data[loop.index].uv
        assert tuple(uv) == [(0, 0), (1, 0), (0, 1)][loop.vertex_index]
    axis = 0 if unreal else 1
    sign = -1 if flip else 1
    assert mesh.polygons[0].normal[axis] * sign > 0.999
    assert all(n.vector[axis] * sign > 0.999 for n in mesh.corner_normals)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(output.with_suffix(".fbx")))
    obj = next(o for o in bpy.context.scene.objects if o.type == "MESH")
    assert obj.matrix_world.to_3x3().determinant() * mirror > 0
    mesh = obj.data
    assert mesh.polygons[0].normal[axis] * sign > 0.999
    assert all(n.vector[axis] * sign > 0.999 for n in mesh.corner_normals)


with tempfile.TemporaryDirectory() as tmp:
    for profile in (False, True):
        for normals in (False, True):
            for flip in (False, True):
                for mirror in (1, -1):
                    test_export(Path(tmp), profile, normals, flip, mirror)
print("16 winding checks passed")
