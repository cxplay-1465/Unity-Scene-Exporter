"""Run with blender -b --factory-startup --python-exit-code 1 --python tests/unreal_winding.py"""
import json
import runpy
import sys
import tempfile
from pathlib import Path

import bpy


def xyz(x, y, z):
    return dict(x=x, y=y, z=z)


def test_export(folder, unreal, custom):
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
    src.write_text(json.dumps(dict(nodes=[node], unreal=opts, format=1)))
    output = folder / "probe"
    sys.argv = ["export.py", "--", str(src), str(output)]
    runpy.run_path(str(Path(__file__).resolve().parents[1] / "Desktop" / "export.py"))
    mesh = next(iter(bpy.data.meshes))
    expected = [0, 2, 1] if unreal else [0, 1, 2]
    assert list(mesh.polygons[0].vertices) == expected
    for loop in mesh.loops:
        uv = mesh.uv_layers[0].data[loop.index].uv
        assert tuple(uv) == [(0, 0), (1, 0), (0, 1)][loop.vertex_index]
    if unreal:
        bpy.ops.wm.read_factory_settings(use_empty=True)
        bpy.ops.import_scene.fbx(filepath=str(output.with_suffix(".fbx")))
        mesh = next(iter(bpy.data.meshes))
        assert mesh.polygons[0].normal.x > 0.999
        assert all(n.vector.x > 0.999 for n in mesh.corner_normals)


with tempfile.TemporaryDirectory() as tmp:
    for profile in (False, True):
        for normals in (False, True):
            test_export(Path(tmp), profile, normals)
