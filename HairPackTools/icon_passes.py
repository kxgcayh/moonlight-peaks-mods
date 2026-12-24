"""Renders the passes paint_icon.py needs from a hair collection.

Pieces may carry "Strand" (direction * .5 + .5) and "Info" (position along, position across, 0) color
attributes; the painter uses them for highlights and strand lines.
"""
import json
import math
import os

import bpy
from mathutils import Vector


def V(*a):
    return Vector(a)


def render_passes(hair, folder):
    """Normal, strand, info, depth and piece-ID passes at 2048 px, without anti-aliasing."""
    os.makedirs(folder, exist_ok=True)
    scene = bpy.context.scene
    # the game's icons use a plain egg-shaped head with an ear bump
    bpy.ops.mesh.primitive_uv_sphere_add(segments=64, ring_count=32, radius=1, location=(0, 0, 0))
    head = bpy.context.object
    for v in head.data.vertices:
        z = v.co.z
        taper = 1 - .16 * max(0, -z) ** 2
        v.co = V(v.co.x * .275 * taper, v.co.y * .272 * taper + .005, 1.0 + z * (.300 if z > 0 else .275))
    bpy.ops.mesh.primitive_uv_sphere_add(segments=32, ring_count=16, radius=1, location=(0, 0, 0))
    ear = bpy.context.object
    for v in ear.data.vertices:
        v.co = V(-.285 + v.co.x * .045, .045 + v.co.y * .060, .935 + v.co.z * .070)
    pieces = [head, ear] + sorted((o for o in hair.all_objects if o.type == "MESH"), key=lambda o: o.name)
    for o in (head, ear):
        for key in ("Hair Gradient", "Strand", "Info"):
            o.data.color_attributes.new(key, "FLOAT_COLOR", "POINT")
    for o in scene.objects:
        o.hide_render = o not in pieces
    for o in pieces:
        for p in o.data.polygons:
            p.use_smooth = True
        o.modifiers.new("Smooth", "SUBSURF").render_levels = 1
    yaw, pitch = math.radians(-60), math.radians(12)
    d = V(math.sin(yaw) * math.cos(pitch), -math.cos(yaw) * math.cos(pitch), math.sin(pitch))
    cam = bpy.data.objects.new("Icon camera", bpy.data.cameras.new("Icon camera"))
    scene.collection.objects.link(cam)
    cam.data.type, cam.data.ortho_scale = "ORTHO", 1.5
    cam.location = V(0, .08, .98) + d * 5
    cam.rotation_euler = (-d).to_track_quat("-Z", "Y").to_euler()
    scene.camera = cam
    try:
        scene.render.engine = "BLENDER_EEVEE"
    except TypeError:
        scene.render.engine = "BLENDER_EEVEE_NEXT"
    scene.eevee.taa_render_samples = 1
    r = scene.render
    r.filter_size, r.film_transparent, r.use_freestyle = 0, True, False
    r.resolution_x = r.resolution_y = 2048
    r.resolution_percentage = 100
    r.image_settings.file_format, r.image_settings.color_mode, r.image_settings.color_depth = "PNG", "RGBA", "8"
    scene.view_settings.view_transform = "Raw"
    scene.view_settings.look = "None"
    for name in ("normal", "strand", "info", "depth", "id"):
        mat = bpy.data.materials.new("Pass " + name)
        mat.use_nodes = True
        nodes, link = mat.node_tree.nodes, mat.node_tree.links.new
        nodes.clear()
        out, emit = nodes.new("ShaderNodeOutputMaterial"), nodes.new("ShaderNodeEmission")
        link(emit.outputs[0], out.inputs[0])
        if name == "normal":
            geo, half = nodes.new("ShaderNodeNewGeometry"), nodes.new("ShaderNodeVectorMath")
            half.operation = "MULTIPLY_ADD"
            half.inputs[1].default_value = half.inputs[2].default_value = (.5, .5, .5)
            link(geo.outputs["Normal"], half.inputs[0])
            link(half.outputs[0], emit.inputs[0])
        elif name in ("strand", "info"):
            attr = nodes.new("ShaderNodeVertexColor")
            attr.layer_name = name.capitalize()
            link(attr.outputs[0], emit.inputs[0])
        elif name == "depth":
            view, span = nodes.new("ShaderNodeCameraData"), nodes.new("ShaderNodeMapRange")
            span.inputs["From Min"].default_value, span.inputs["From Max"].default_value = 4.2, 5.8
            link(view.outputs["View Z Depth"], span.inputs["Value"])
            link(span.outputs[0], emit.inputs[0])
        else:
            info = nodes.new("ShaderNodeObjectInfo")
            link(info.outputs["Color"], emit.inputs[0])
        r.image_settings.color_depth = "8" if name == "id" else "16"
        for i, o in enumerate(pieces):
            o.color = ((i * 5 + 5) / 255, 0, 0, 1)
            o.data.materials.clear()
            o.data.materials.append(mat)
        r.filepath = os.path.join(folder, name + ".png")
        bpy.ops.render.render(write_still=True)
    with open(os.path.join(folder, "pieces.json"), "w") as f:
        json.dump(dict(pieces=[o.name for o in pieces], view=list(d)), f)
    print("ICON PASSES", hair.name)
