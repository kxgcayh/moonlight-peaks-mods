"""Resolve apparel item references to the shipped customization prefabs."""
from collections import defaultdict
from pathlib import PurePosixPath
import re
import struct

ITEM = re.compile(r"^Item_Customization_Character_(Top|Bottom|Set|Shoes|Accessory)_")
HANDS = {
    "CustomAccessory03": "hand",
    "CustomAccessory12": "fingerless",
    "CustomAccessory07": "armBand",
    "CustomAccessory15": "armBand",
    "Tae_Armband": "armBand",
    "CustomAccessory17": "bracelet",
    "CustomAccessory09": "bracelet",
    "CustomAccessory11": "bracelet",
}
HAND_ITEMS = tuple("Item_Customization_Character_" + name for name in (
    "Accessory_Armband_Tae", "Accessory_Glove_Left_Black", "Accessory_Gloves_Both_Fingerless",
    "Accessory_Bracelet_Both_01", "Accessory_Bracelet_Both_02", "Accessory_Bracelet_Right_01",
    "Accessory_Bracelet_Left_Rei",
))
ORIGINAL_PREVIEW_MESHES = {
    "GenericCropTop01", "CustomAccessory11",
    "CustomAccessory17",
}


def remove_glove_waist_quad(part):
    # The shipped fingerless gloves include a disconnected quad skinned to the waist.
    faces = list(zip(*[iter(part["triangles"])] * 3, strict=True))
    waist = {i for i, x in enumerate(part["positions"][::3])
            if abs(x) < .1 and part["indices"][4 * i] == 14}
    detached = [face for face in faces if waist.intersection(face)]
    if (len(part["submeshSizes"]) != 1 or len(waist) != 4 or len(detached) != 2
            or set().union(*detached) != waist):
        raise ValueError("fingerless glove waist geometry changed")
    part["triangles"] = [i for face in faces if face not in detached for i in face]
    part["submeshSizes"] = [len(part["triangles"])]


def apparel_prefabs(env, catalog):
    prefabs = defaultdict(list)
    issues = {}
    for path, pointer in env.container.items():
        name = PurePosixPath(path).stem
        category = ITEM.match(name)
        if not category or not path.endswith(".asset"):
            continue
        reader = pointer.deref()
        fields = reader.read_typetree()
        reference = fields.get("<CustomizationAddon>k__BackingField")
        if reference is None:
            continue
        if reference["m_FileID"] != 0 or not reference["m_PathID"]:
            issues[name] = "customization addon is unavailable locally"
            continue
        addon = reader.assets_file.objects[reference["m_PathID"]].read_typetree()
        guid = addon["<CustomizationAssetReference>k__BackingField"]["m_AssetGUID"]
        if not re.fullmatch(r"[0-9a-f]{32}", guid):
            issues[name] = "no prefab reference"
            continue
        matches = set()
        for match in re.finditer(guid.encode(), catalog):
            offset = match.end()
            length, = struct.unpack_from("<I", catalog, offset)
            if 5 < length < 256:
                filename = catalog[offset + 4:offset + 4 + length]
                if re.fullmatch(rb"[\w .-]+\.prefab", filename):
                    matches.add(filename.decode())
        if len(matches) != 1:
            issues[name] = f"catalog resolved to {len(matches)} prefab filenames"
            continue
        prefabs[matches.pop()].append((name, category[1]))
    return prefabs, issues


def batch_garments(item_env, assets, export_mesh):
    prefabs, issues = apparel_prefabs(item_env, assets.catalog.read_bytes())
    wanted = {name: rows for name, rows in prefabs.items()
              if rows[0][1] in {"Top", "Bottom", "Set"} or
              any(item.startswith(HAND_ITEMS) for item, _ in rows)}
    roots = {PurePosixPath(name).stem for name in wanted}
    bundles = defaultdict(set)
    for bundle_name, name in assets.game_objects:
        if name in roots:
            bundles[bundle_name].add(name + ".prefab")

    resolved = {}
    meshes = {}
    bad_meshes = {}
    cache = {}
    for bundle_name, filenames in sorted(bundles.items()):
        pending = filenames - resolved.keys()
        if not pending:
            continue
        env = assets.load(bundle_name)
        for path, pointer in env.container.items():
            filename = PurePosixPath(path).name
            if filename not in pending or filename in resolved:
                continue

            category = wanted[filename][0][1]
            names = set()
            for renderer in skinned_renderers(pointer.read().m_Transform.read()):
                if not renderer.m_Mesh.path_id:
                    continue
                source = renderer.m_Mesh.deref()
                mesh_name = source.peek_name()
                if mesh_name.startswith("V3") or (category == "Accessory" and mesh_name not in HANDS):
                    continue
                names.add(mesh_name)
                if mesh_name in ORIGINAL_PREVIEW_MESHES:
                    bad_meshes[mesh_name] = "original mesh retained after preview artifacts"
                    continue
                source_key = (source.assets_file.name, source.path_id)
                if source_key not in cache:
                    try:
                        mesh = source.read()
                        if mesh.m_Shapes and mesh.m_Shapes.channels:
                            raise ValueError("mesh uses blend shapes")
                        payload = export_mesh(mesh, "Outfit__" + mesh_name)
                        payload["fit"] = garment_fit(mesh_name, category)
                        if mesh_name == "CustomAccessory12":
                            remove_glove_waist_quad(payload)
                        cache[source_key] = payload
                    except (ValueError, AssertionError, TypeError) as error:
                        bad_meshes[mesh_name] = str(error) or "incompatible mesh layout"
                        cache[source_key] = None
                payload = cache[source_key]
                if payload is None:
                    continue
                previous = meshes.setdefault(mesh_name, payload)
                if any(previous[key] != payload[key] for key in ("positions", "poses", "weights", "indices", "triangles")):
                    bad_meshes[mesh_name] = "multiple incompatible assets share this mesh name"
            resolved[filename] = sorted(names)

    for name in bad_meshes:
        meshes.pop(name, None)
    items = {}
    for filename, rows in wanted.items():
        names = resolved.get(filename)
        for item_name, category in rows:
            items[item_name] = {
                "category": category,
                "prefab": filename,
                "refitted": [name for name in names or [] if name in meshes],
                "skipped": {name: bad_meshes.get(name, "no compatible mesh") for name in names or []
                            if name not in meshes},
            }
            if names is None:
                items[item_name]["status"] = "prefab unavailable"
            elif not names:
                items[item_name]["status"] = "prefab has no garment mesh"

    return meshes, {"items": items, "unresolvedItemReferences": issues}


def skinned_renderers(transform):
    game_object = transform.m_GameObject.read()
    for component in game_object.m_Component:
        if component.component.type.name == "SkinnedMeshRenderer":
            yield component.component.read()
    for child in transform.m_Children:
        yield from skinned_renderers(child.read())


def garment_fit(name, category):
    if name in HANDS:
        return HANDS[name]
    if category == "Set" or re.search(r"skirt|dress|cloak|robe|chiton", name, re.I):
        return "drape"
    return "bottom" if category == "Bottom" else "top"
