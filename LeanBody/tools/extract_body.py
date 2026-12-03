"""Prepare local mesh data for the LeanBody Unity pack."""
import argparse
import json
import os
from pathlib import Path
from UnityPy.helpers.MeshHelper import MeshHandler
from game_assets import GameAssets
from wardrobe import batch_garments

outfits = {
    "VampireCloakTop01": "fe4ca5a7d2316df803d90417613ac3bf.bundle",
    "GenericCropTop01": "fe4ca5a7d2316df803d90417613ac3bf.bundle",
    "GenericPants11": "b5e2f4aba8c1f0ef8533b17fca28ad2b.bundle",
}
parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("project", type=Path)
parser.add_argument("--game", type=Path, default=os.environ.get("MP_GAME_DIR"), required="MP_GAME_DIR" not in os.environ,
                    help="Moonlight Peaks game folder (default: MP_GAME_DIR)")
parser.add_argument("--cache", type=Path, required=True, help="Folder for the bundle scan")
mode = parser.add_mutually_exclusive_group()
mode.add_argument("--outfit", choices=tuple(outfits))
mode.add_argument("--batch", action="store_true")
args = parser.parse_args()
out = args.project / "body.json"
if args.outfit:
    outfits = {args.outfit: outfits[args.outfit]}
assets = GameAssets(args.game, args.cache)
env = assets.load("0eaf25247755a7f017b75254348148d3.bundle")
parts = {"V3Body", "V3Hips", "V3Arm_L", "V3Arm_R", "V3Leg_L", "V3Leg_R"}
result = {}

def export_mesh(source, name):
    mesh = MeshHandler(source)
    mesh.process()
    def flatten(rows):
        return [value for row in rows for value in row]
    if len(source.m_BindPose) != 203:
        raise ValueError("expected 203 bind poses")
    if not all(len(channel or []) == len(mesh.m_Vertices) for channel in
               (mesh.m_Normals, mesh.m_UV0, mesh.m_BoneWeights, mesh.m_BoneIndices)):
        raise ValueError("missing normals, UVs or per-vertex skin weights")
    submeshes = [[index + submesh.baseVertex for triangle in faces for index in triangle]
                 for submesh, faces in zip(source.m_SubMeshes, mesh.get_triangles(), strict=True)]
    if not submeshes or any(not indices or min(indices) < 0 or max(indices) >= len(mesh.m_Vertices)
                            for indices in submeshes):
        raise ValueError("invalid submesh indices")
    return dict(
        name=name, positions=flatten(mesh.m_Vertices), normals=flatten(mesh.m_Normals),
        uv=flatten(mesh.m_UV0), triangles=flatten(submeshes),
        extraUVs=[{"channel": channel, "dimension": len(values[0]), "values": flatten(values)}
                  for channel in range(1, 8) if (values := getattr(mesh, f"m_UV{channel}"))],
        colors=flatten(mesh.m_Colors or []),
        submeshSizes=[len(indices) for indices in submeshes],
        weights=flatten(mesh.m_BoneWeights), indices=flatten(mesh.m_BoneIndices),
        poses=[getattr(matrix, f"e{row}{col}") for matrix in source.m_BindPose
               for col in range(4) for row in range(4)],
    )

for item in env.objects:
    if item.type.name != "GameObject" or item.peek_name() != "V3BaseBody":
        continue
    transform = item.read().m_Transform.read()
    if not transform.m_Father.path_id or transform.m_Father.read().m_GameObject.read().m_Name != "HumanBodyCustomizations":
        continue
    for child in transform.m_Children:
        obj = child.read().m_GameObject.read()
        if obj.m_Name not in parts:
            continue
        renderer = next(slot.component.read() for slot in obj.m_Component
                        if slot.component.type.name == "SkinnedMeshRenderer")
        source = renderer.m_Mesh.read()
        result[obj.m_Name] = export_mesh(source, obj.m_Name)
    break
assert result.keys() == parts, set(result)
if args.batch:
    meshes, report = batch_garments(env, assets, export_mesh)
    assert meshes, "No compatible outfit meshes were found"
    result.update((part["name"], part) for part in meshes.values())
    (args.project.parent / "coverage.json").write_text(json.dumps(report, indent=2))
    print(f"Batch: {len(meshes)} distinct garment meshes for {len(report['items'])} inspected items")
else:
    for bundle in sorted(set(outfits.values())):
        env = assets.load(bundle)
        for item in env.objects:
            if item.type.name != "Mesh":
                continue
            name = item.peek_name()
            if outfits.get(name) != bundle:
                continue
            key = "Outfit__" + name
            if key not in result:
                result[key] = export_mesh(item.read(), key)

    assert result.keys() == parts | {"Outfit__" + name for name in outfits}, set(result)
out.write_text(json.dumps({"parts": list(result.values())}, allow_nan=False))
if not args.batch:
    for part in result.values():
        print(part["name"], len(part["positions"]) // 3, "vertices")
