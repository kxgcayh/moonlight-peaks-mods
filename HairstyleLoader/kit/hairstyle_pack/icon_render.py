# SPDX-License-Identifier: GPL-3.0-or-later
"""Render a hairstyle for its grid icon: cel-shaded hair, a hidden head that masks hair behind it,
and a per-piece ID pass for lock outlines. Writes hair.png, ids.png, head.png and bald.png to the output folder;
icon_compose.py turns them into icon.png.

Usage:
  blender --background <file.blend> --python render_icon.py -- --collection "<Collection name>" --out <folder>
Options: --yaw (default -60) and --pitch (default 12) turn the camera, in degrees.
--head-radius, --head-y and --head-z describe the hidden head; the defaults match the player head
in the template's position, so leave them unless your hair sits elsewhere.
The hair is painted in the copper the game uses for every hairstyle icon, whatever its real color.
"""
import argparse, bpy, math, sys
from mathutils import Vector, Euler

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
parser = argparse.ArgumentParser(prog="render_icon.py")
parser.add_argument("--collection", required=True)
parser.add_argument("--out", required=True)
parser.add_argument("--yaw", type=float, default=-60)
parser.add_argument("--pitch", type=float, default=12)
parser.add_argument("--head-radius", type=float, default=0.29)
parser.add_argument("--head-y", type=float, default=0.01)
parser.add_argument("--head-z", type=float, default=1.0)
args = parser.parse_args(argv)
out_dir, yaw, pitch = args.out, args.yaw, args.pitch
head_c = Vector((0.0, args.head_y, args.head_z)); head_r = (args.head_radius,) * 2 + (args.head_radius * 1.12,)

scene = bpy.context.scene
collection = bpy.data.collections.get(args.collection)
if collection is None:
    raise RuntimeError(f"No collection named {args.collection!r}.")
hair = [o for o in collection.all_objects if o.type == "MESH"]
for o in scene.objects:
    o.hide_render = o not in hair

def hexc(h):
    c = [int(h[i:i+2], 16) / 255 for i in (1, 3, 5)]
    return [x ** 2.2 for x in c] + [1]  # sRGB -> linear

# Cel material: diffuse -> ramp (3 bands) + specular band
mat = bpy.data.materials.new("IconToon"); mat.use_nodes = True
nt = mat.node_tree; nt.nodes.clear()
outn = nt.nodes.new("ShaderNodeOutputMaterial")
diff = nt.nodes.new("ShaderNodeBsdfDiffuse")
s2r = nt.nodes.new("ShaderNodeShaderToRGB")
ramp = nt.nodes.new("ShaderNodeValToRGB"); ramp.color_ramp.interpolation = "CONSTANT"
els = ramp.color_ramp.elements
els[0].position, els[0].color = 0.0, hexc("#7c4a3e")
els[1].position, els[1].color = 0.18, hexc("#9c6a5c")
e = els.new(0.38); e.color = hexc("#b88273")
gl = nt.nodes.new("ShaderNodeBsdfGlossy"); gl.inputs["Roughness"].default_value = 0.25
s2r2 = nt.nodes.new("ShaderNodeShaderToRGB")
bw = nt.nodes.new("ShaderNodeRGBToBW")
spec = nt.nodes.new("ShaderNodeValToRGB"); spec.color_ramp.interpolation = "CONSTANT"
spec.color_ramp.elements[0].color = (0, 0, 0, 1)
spec.color_ramp.elements[1].position = 0.42; spec.color_ramp.elements[1].color = (1, 1, 1, 1)
mix = nt.nodes.new("ShaderNodeMix"); mix.data_type = "RGBA"
mix.inputs["B"].default_value = hexc("#d4a698")
emit = nt.nodes.new("ShaderNodeEmission")
L = nt.links.new
L(diff.outputs[0], s2r.inputs[0]); L(s2r.outputs["Color"], ramp.inputs[0])
L(gl.outputs[0], s2r2.inputs[0]); L(s2r2.outputs["Color"], bw.inputs[0]); L(bw.outputs[0], spec.inputs[0])
L(spec.outputs["Color"], mix.inputs["Factor"]); L(ramp.outputs["Color"], mix.inputs["A"])
L(mix.outputs["Result"], emit.inputs[0]); L(emit.outputs[0], outn.inputs["Surface"])
for o in hair:
    o.data.materials.clear(); o.data.materials.append(mat)
    for p in o.data.polygons: p.use_smooth = True

# Holdout head (hides hair behind the head) and its own mask pass
bpy.ops.mesh.primitive_uv_sphere_add(segments=64, ring_count=32, location=head_c)
head = bpy.context.object; head.scale = head_r
hold = bpy.data.materials.new("Hold"); hold.use_nodes = True
hn = hold.node_tree; hn.nodes.clear()
ho = hn.nodes.new("ShaderNodeOutputMaterial"); hh = hn.nodes.new("ShaderNodeHoldout")
hn.links.new(hh.outputs[0], ho.inputs["Surface"]); head.data.materials.append(hold)
head.visible_shadow = False

# Light and camera
bpy.ops.object.light_add(type="SUN", rotation=Euler((math.radians(40), math.radians(-25), math.radians(-35))))
bpy.context.object.data.energy = 3
bpy.ops.object.camera_add()
cam = bpy.context.object; cam.data.type = "ORTHO"; cam.data.ortho_scale = 1.4
d = 10; y, p = math.radians(yaw), math.radians(pitch)
target = Vector((0, 0, 1.0))
cam.location = target + Vector((math.sin(y) * math.cos(p), -math.cos(y) * math.cos(p), math.sin(p))) * d
cam.rotation_euler = (target - cam.location).to_track_quat("-Z", "Y").to_euler()
scene.camera = cam

r = scene.render
try: r.engine = "BLENDER_EEVEE_NEXT"
except TypeError:
    try: r.engine = "BLENDER_EEVEE"
    except TypeError as err: print(err)
r.resolution_x = r.resolution_y = 1024; r.film_transparent = True
r.image_settings.file_format = "PNG"; r.image_settings.color_mode = "RGBA"
scene.view_settings.view_transform = "Standard"
r.use_freestyle = False; r.line_thickness_mode = "ABSOLUTE"; r.line_thickness = 9
ls = scene.view_layers[0].freestyle_settings.linesets[0]
ls.select_by_visibility = True; ls.select_silhouette = ls.select_border = ls.select_contour = True
ls.select_crease = False
ls.linestyle.color = [c for c in hexc("#6a3a2e")[:3]]
ls.linestyle.thickness = 9
scene.view_layers[0].freestyle_settings.crease_angle = math.radians(120)
r.filepath = out_dir + "/hair.png"
bpy.ops.render.render(write_still=True)

# Piece-ID pass for lock separation lines
import random
random.seed(3)
saved = {}
for i, o in enumerate(hair):
    m = bpy.data.materials.new(f"id{i}"); m.use_nodes = True
    n = m.node_tree; n.nodes.clear()
    a = n.nodes.new("ShaderNodeOutputMaterial"); b = n.nodes.new("ShaderNodeEmission")
    b.inputs[0].default_value = (random.random(), random.random(), random.random(), 1)
    n.links.new(b.outputs[0], a.inputs["Surface"]); o.data.materials[0] = m
r.filter_size = 0
r.filepath = out_dir + "/ids.png"
bpy.ops.render.render(write_still=True)

# Head mask pass
r.use_freestyle = False
for o in hair: o.hide_render = True
white = bpy.data.materials.new("W"); white.use_nodes = True
wn = white.node_tree; wn.nodes.clear()
wo = wn.nodes.new("ShaderNodeOutputMaterial"); we = wn.nodes.new("ShaderNodeEmission")
wn.links.new(we.outputs[0], wo.inputs["Surface"]); head.data.materials[0] = white
r.filepath = out_dir + "/head.png"
bpy.ops.render.render(write_still=True)

# Bald head pass: the hidden head (white) plus ears (red), the shapes compose_icon.py paints as the bare head.
red = bpy.data.materials.new("R"); red.use_nodes = True
rn = red.node_tree; rn.nodes.clear()
ro = rn.nodes.new("ShaderNodeOutputMaterial"); re_ = rn.nodes.new("ShaderNodeEmission")
re_.inputs[0].default_value = (1, 0, 0, 1)
rn.links.new(re_.outputs[0], ro.inputs["Surface"])
for side in (-1, 1):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=32, ring_count=16,
        location=(side * (args.head_radius + 0.02), args.head_y + 0.025, args.head_z - 0.045))
    ear = bpy.context.object; ear.scale = (0.05, 0.06, 0.08)
    ear.data.materials.append(red)
r.filepath = out_dir + "/bald.png"
bpy.ops.render.render(write_still=True)
print("Rendered icon passes to", out_dir)
