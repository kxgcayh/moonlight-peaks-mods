# SPDX-License-Identifier: GPL-3.0-or-later
"""MoonlightPeaks Hairstyle Pack: make Hairstyle Loader packs for Moonlight Peaks from inside Blender.

Panel: 3D Viewport > Sidebar (N) > Hairstyle.
"""
import json
import os
import re
import shutil
import subprocess
import tempfile
import uuid

import bpy
from bpy.props import (BoolProperty, CollectionProperty, FloatProperty, FloatVectorProperty, IntProperty,
                       PointerProperty, StringProperty)

from . import fitting, meshfile

HERE = os.path.dirname(os.path.abspath(__file__))
TEMPLATE = os.path.join(HERE, "template.blend")
HAIR_COLLECTION = "Hair"
REFERENCE_COLLECTION = "Reference (not exported)"


# ---------------------------------------------------------------- settings

class HAIRPACK_Color(bpy.types.PropertyGroup):
    name: StringProperty(name="Name", default="New color")
    color: FloatVectorProperty(name="Color", subtype="COLOR_GAMMA", size=3, min=0.0, max=1.0,
                               default=(0.55, 0.23, 0.13),
                               description="The color the hair's overall color becomes. Pick a mid-tone")
    key: StringProperty(name="ID", description="Optional. Keeps players' choice if you rename the color later")


class HAIRPACK_Settings(bpy.types.PropertyGroup):
    collection: PointerProperty(name="Hair collection", type=bpy.types.Collection,
                                description="Every mesh in this collection is exported")
    display_name: StringProperty(name="Name", description="The hairstyle name players see")
    pack_id: StringProperty(name="ID", description="The pack's unique ID. Never change it after release: "
                            "saves use it to remember the hairstyle")
    colors: CollectionProperty(type=HAIRPACK_Color)
    color_index: IntProperty()
    folder: StringProperty(name="Packs folder", subtype="DIR_PATH",
                           description="Where packs are written. Leave empty to use the folder from "
                           "the add-on preferences. Point it at the game's HairstyleLoader/Packs to install directly")
    sway: BoolProperty(name="Sway", default=True,
                       description="Long hair sways with the idle animation. Turn off for short hair or buns")
    sway_amount: FloatProperty(name="Amount", default=1.0, min=0.0, max=1.0, subtype="FACTOR",
                               description="How strongly hanging hair follows the sway")
    front_locks: FloatProperty(name="Front locks", default=0.45, min=0.0, max=1.0, subtype="FACTOR",
                               description="How much face-framing locks follow, compared with hair at the back")
    sway_start: FloatProperty(name="Starts at", default=0.10, min=-0.5, max=0.5, step=1, precision=2,
                              description="Where sway begins, in game units above the back of the crown. "
                              "Lower keeps more of the upper hair still")
    make_icon: BoolProperty(name="Make icon", default=True,
                            description="Render icon.png in the game's hairstyle icon style")
    icon_yaw: FloatProperty(name="Angle", default=-60.0, min=-180.0, max=180.0,
                            description="Camera angle around the head, in degrees")
    icon_pitch: FloatProperty(name="Height", default=12.0, min=-30.0, max=60.0,
                              description="Camera angle above eye level, in degrees")


class HAIRPACK_Preferences(bpy.types.AddonPreferences):
    bl_idname = __package__

    packs_dir: StringProperty(name="Packs folder", subtype="DIR_PATH",
                              description="Default folder packs are written to, for example "
                              "<GameDir>/BepInEx/plugins/HairstyleLoader/Packs")

    def draw(self, context):
        self.layout.prop(self, "packs_dir")
        self.layout.label(text="Tip: use the game's BepInEx/plugins/HairstyleLoader/Packs folder to install directly.")


def settings(context):
    return context.scene.hairstyle_pack


def preferences(context):
    addon = context.preferences.addons.get(__package__)
    return addon.preferences if addon else None


def hair_meshes(collection):
    return [o for o in collection.all_objects if o.type == "MESH"] if collection else []


def to_object_mode(context):
    if context.mode != "OBJECT" and context.view_layer.objects.active is not None:
        bpy.ops.object.mode_set(mode="OBJECT")


# ---------------------------------------------------------------- operators

class HAIRPACK_OT_add_template(bpy.types.Operator):
    bl_idname = "hairpack.add_template"
    bl_label = "Add Head and Starter Hair"
    bl_description = ("Add the reference player head and a Hair collection with a starter cap to this scene. "
                      "Model your hairstyle around the head")
    bl_options = {"REGISTER", "UNDO"}

    def execute(self, context):
        scene = context.scene
        in_scene = {c.name for c in scene.collection.children_recursive}
        wanted = [name for name in (HAIR_COLLECTION, REFERENCE_COLLECTION) if name not in in_scene]
        if not wanted:
            self.report({"INFO"}, "This scene already has the Hair and reference collections.")
        # Reuse collections the file already has (from another scene); append the rest from the template.
        added = []
        missing = []
        for name in wanted:
            existing = bpy.data.collections.get(name)
            if existing is not None:
                scene.collection.children.link(existing)
                added.append(existing)
            else:
                missing.append(name)
        if missing:
            with bpy.data.libraries.load(TEMPLATE, link=False) as (source, target):
                target.collections = [name for name in source.collections if name in missing]
            for collection in target.collections:
                if collection is not None:
                    scene.collection.children.link(collection)
                    added.append(collection)
        s = settings(context)
        hair = bpy.data.collections.get(HAIR_COLLECTION)
        current = {c.name for c in scene.collection.children_recursive}
        if hair is not None and (s.collection is None or s.collection.name not in current):
            s.collection = hair
        if added:
            self.report({"INFO"}, "Added: " + ", ".join(c.name for c in added))
        return {"FINISHED"}


class HAIRPACK_OT_new_id(bpy.types.Operator):
    bl_idname = "hairpack.new_id"
    bl_label = "New ID"
    bl_description = "Create a new random ID. Only for a new hairstyle: changing a released pack's ID breaks saves"
    bl_options = {"REGISTER", "UNDO"}

    def execute(self, context):
        settings(context).pack_id = str(uuid.uuid4())
        return {"FINISHED"}


class HAIRPACK_OT_color_add(bpy.types.Operator):
    bl_idname = "hairpack.color_add"
    bl_label = "Add Hair Color"
    bl_options = {"REGISTER", "UNDO"}

    def execute(self, context):
        s = settings(context)
        s.colors.add()
        s.color_index = len(s.colors) - 1
        return {"FINISHED"}


class HAIRPACK_OT_color_remove(bpy.types.Operator):
    bl_idname = "hairpack.color_remove"
    bl_label = "Remove Hair Color"
    bl_options = {"REGISTER", "UNDO"}

    @classmethod
    def poll(cls, context):
        return len(settings(context).colors) > 0

    def execute(self, context):
        s = settings(context)
        s.colors.remove(s.color_index)
        s.color_index = max(0, min(s.color_index, len(s.colors) - 1))
        return {"FINISHED"}


class _FitOperator:
    bl_options = {"REGISTER", "UNDO"}

    @classmethod
    def poll(cls, context):
        return bool(hair_meshes(settings(context).collection))

    def meshes(self, context):
        to_object_mode(context)
        meshes = hair_meshes(settings(context).collection)
        missing = [o.name for o in meshes if not o.data.color_attributes]
        if missing:
            self.report({"ERROR"}, "These meshes have no color attribute: " + ", ".join(missing[:5]))
            return None
        return meshes


class HAIRPACK_OT_cover_ears(_FitOperator, bpy.types.Operator):
    bl_idname = "hairpack.cover_ears"
    bl_label = "Cover Ears"
    bl_description = ("Push hair lying under or inside the ears outward, so the ears don't poke through. "
                      "Use once; Ctrl+Z undoes it")

    def execute(self, context):
        meshes = self.meshes(context)
        if meshes is None:
            return {"CANCELLED"}
        moved = fitting.clear_ears(meshes)
        self.report({"INFO"}, f"Moved {moved} vertices away from the ears.")
        return {"FINISHED"}


class HAIRPACK_OT_nape_shell(_FitOperator, bpy.types.Operator):
    bl_idname = "hairpack.nape_shell"
    bl_label = "Add Nape Shell"
    bl_description = ("Add a smooth hair layer behind the ears and at the nape, colored from the nearest hair, "
                      "so no scalp shows between locks")

    def execute(self, context):
        meshes = self.meshes(context)
        if meshes is None:
            return {"CANCELLED"}
        if any(o.name.startswith("Nape shell") for o in meshes):
            self.report({"ERROR"}, "The collection already has a Nape shell.")
            return {"CANCELLED"}
        shell = fitting.add_nape_shell(meshes, settings(context).collection)
        fitting.clear_ears([shell])
        self.report({"INFO"}, "Added Nape shell.")
        return {"FINISHED"}


def folder_name(display_name):
    name = re.sub(r"[^A-Za-z0-9 _-]", "", display_name).strip()
    return re.sub(r"\s+", "", name) or "Hairstyle"


def render_icon(context, s, out_path):
    """Render and compose icon.png in a separate Blender, so this scene is left untouched."""
    try:
        from . import icon_compose
    except ImportError as error:  # Pillow missing
        return f"icon skipped ({error})"
    work = tempfile.mkdtemp(prefix="hairpack-icon-")
    try:
        copy = os.path.join(work, "scene.blend")
        bpy.ops.wm.save_as_mainfile(filepath=copy, copy=True, check_existing=False)
        command = [bpy.app.binary_path, "--background", "--factory-startup", copy, "--python-exit-code", "1",
                   "--python", os.path.join(HERE, "icon_render.py"), "--",
                   "--collection", s.collection.name, "--out", work,
                   "--yaw", str(s.icon_yaw), "--pitch", str(s.icon_pitch)]
        result = subprocess.run(command, capture_output=True, text=True, timeout=600)
        if result.returncode != 0:
            tail = (result.stderr or result.stdout).strip().splitlines()[-3:]
            return "icon render failed: " + " | ".join(tail)
        icon_compose.compose(work, out_path)
        return None
    finally:
        shutil.rmtree(work, ignore_errors=True)


class HAIRPACK_OT_export(bpy.types.Operator):
    bl_idname = "hairpack.export"
    bl_label = "Export Pack"
    bl_description = "Write pack.json, hair.mesh and icon.png into a folder named after the hairstyle"

    def execute(self, context):
        s = settings(context)
        meshes = hair_meshes(s.collection)
        if not meshes:
            self.report({"ERROR"}, "Choose a Hair collection that has meshes.")
            return {"CANCELLED"}
        if not s.display_name.strip():
            self.report({"ERROR"}, "Enter the hairstyle name.")
            return {"CANCELLED"}
        prefs = preferences(context)
        root = bpy.path.abspath(s.folder or (prefs.packs_dir if prefs else ""))
        if not root:
            self.report({"ERROR"}, "Choose a Packs folder (here or in the add-on preferences).")
            return {"CANCELLED"}
        if not s.pack_id:
            s.pack_id = str(uuid.uuid4())
        try:
            pack_id = str(uuid.UUID(s.pack_id))
        except ValueError:
            self.report({"ERROR"}, "The ID isn't a valid UUID. Click New ID for a new hairstyle.")
            return {"CANCELLED"}

        target = os.path.join(root, folder_name(s.display_name))
        manifest_path = os.path.join(target, "pack.json")
        if os.path.exists(manifest_path):
            try:
                with open(manifest_path, encoding="utf-8") as f:
                    existing = json.load(f).get("id", "")
            except (OSError, ValueError):
                existing = ""
            if existing and existing.lower() != pack_id:
                self.report({"ERROR"}, f"{target} holds a different pack (ID {existing}). "
                            "Rename the hairstyle or use that ID.")
                return {"CANCELLED"}
        for other in sorted(os.listdir(root)) if os.path.isdir(root) else []:
            other_manifest = os.path.join(root, other, "pack.json")
            if os.path.normcase(os.path.join(root, other)) == os.path.normcase(target) or not os.path.isfile(other_manifest):
                continue
            try:
                with open(other_manifest, encoding="utf-8") as f:
                    other_id = str(json.load(f).get("id", "")).lower()
            except (OSError, ValueError):
                continue
            if other_id == pack_id:
                self.report({"ERROR"}, f"The pack in {other} already uses this ID. Click New ID for a new "
                            "hairstyle, or rename this one back to update that pack.")
                return {"CANCELLED"}
        to_object_mode(context)
        os.makedirs(target, exist_ok=True)

        try:
            temp = os.path.join(target, "hair.mesh.tmp")
            count, vertices = meshfile.write(s.collection, temp, context.evaluated_depsgraph_get())
            os.replace(temp, os.path.join(target, "hair.mesh"))
        except RuntimeError as error:
            self.report({"ERROR"}, str(error))
            return {"CANCELLED"}

        manifest = {"format": 1, "id": pack_id, "displayName": s.display_name.strip()}
        colors = []
        for item in s.colors:
            entry = {"name": item.name.strip(), "color": "#%02X%02X%02X" % tuple(round(c * 255) for c in item.color)}
            if item.key.strip():
                entry["id"] = item.key.strip()
            if entry["name"]:
                colors.append(entry)
        if colors:
            manifest["colors"] = colors
        rig = {}
        if not s.sway:
            rig["sway"] = False
        else:
            for key, value, default in (("swayAmount", s.sway_amount, 1.0), ("frontLocks", s.front_locks, 0.45),
                                        ("swayStart", s.sway_start, 0.10)):
                if abs(value - default) > 1e-4:
                    rig[key] = round(value, 3)
        if rig:
            manifest["rig"] = rig
        with open(manifest_path, "w", encoding="utf-8") as f:
            json.dump(manifest, f, indent=2)
            f.write("\n")

        note = None
        if s.make_icon:
            note = render_icon(context, s, os.path.join(target, "icon.png"))
        message = f"Exported {count} meshes ({vertices} vertices) to {target}"
        if note:
            self.report({"WARNING"}, f"{message}; {note}")
        else:
            self.report({"INFO"}, message)
        return {"FINISHED"}


# ---------------------------------------------------------------- UI

class HAIRPACK_UL_colors(bpy.types.UIList):
    def draw_item(self, context, layout, data, item, icon, active_data, active_property, index):
        row = layout.row(align=True)
        row.prop(item, "color", text="")
        row.prop(item, "name", text="", emboss=False)


class _Panel:
    bl_space_type = "VIEW_3D"
    bl_region_type = "UI"
    bl_category = "Hairstyle"


class HAIRPACK_PT_main(_Panel, bpy.types.Panel):
    bl_label = "MoonlightPeaks Hairstyle Pack"

    def draw(self, context):
        s = settings(context)
        layout = self.layout
        layout.operator("hairpack.add_template", icon="USER")
        layout.prop(s, "collection")
        count = len(hair_meshes(s.collection))
        if s.collection and s.collection.name not in {c.name for c in context.scene.collection.children_recursive}:
            layout.label(text="This collection isn't in the current scene", icon="ERROR")
        elif s.collection:
            layout.label(text=f"{count} meshes will be exported", icon="INFO")


class HAIRPACK_PT_fit(_Panel, bpy.types.Panel):
    bl_label = "Fit"
    bl_parent_id = "HAIRPACK_PT_main"
    bl_options = {"DEFAULT_CLOSED"}

    def draw(self, context):
        col = self.layout.column(align=True)
        col.operator("hairpack.cover_ears", icon="MOD_SHRINKWRAP")
        col.operator("hairpack.nape_shell", icon="MOD_SOLIDIFY")
        self.layout.label(text="Use each once. Ctrl+Z undoes.")


class HAIRPACK_PT_pack(_Panel, bpy.types.Panel):
    bl_label = "Pack"
    bl_parent_id = "HAIRPACK_PT_main"

    def draw(self, context):
        s = settings(context)
        layout = self.layout
        layout.prop(s, "display_name")
        row = layout.row(align=True)
        row.prop(s, "pack_id")
        row.operator("hairpack.new_id", text="", icon="FILE_REFRESH")

        layout.label(text="Hair Colors (after Original):")
        row = layout.row()
        row.template_list("HAIRPACK_UL_colors", "", s, "colors", s, "color_index", rows=3)
        col = row.column(align=True)
        col.operator("hairpack.color_add", text="", icon="ADD")
        col.operator("hairpack.color_remove", text="", icon="REMOVE")
        if not s.colors:
            layout.label(text="Empty: players get the default colors.", icon="INFO")
        elif 0 <= s.color_index < len(s.colors):
            layout.prop(s.colors[s.color_index], "key", text="Color ID (optional)")

        prefs = preferences(context)
        layout.prop(s, "folder")
        if not s.folder and prefs and prefs.packs_dir:
            layout.label(text="Using: " + prefs.packs_dir)


class HAIRPACK_PT_movement(_Panel, bpy.types.Panel):
    bl_label = "Movement"
    bl_parent_id = "HAIRPACK_PT_main"
    bl_options = {"DEFAULT_CLOSED"}

    def draw(self, context):
        s = settings(context)
        layout = self.layout
        layout.prop(s, "sway")
        col = layout.column()
        col.enabled = s.sway
        col.prop(s, "sway_amount")
        col.prop(s, "front_locks")
        col.prop(s, "sway_start")


class HAIRPACK_PT_export(_Panel, bpy.types.Panel):
    bl_label = "Export"
    bl_parent_id = "HAIRPACK_PT_main"

    def draw(self, context):
        s = settings(context)
        layout = self.layout
        layout.prop(s, "make_icon")
        if s.make_icon:
            row = layout.row(align=True)
            row.prop(s, "icon_yaw")
            row.prop(s, "icon_pitch")
        layout.operator("hairpack.export", icon="EXPORT")


classes = (
    HAIRPACK_Color, HAIRPACK_Settings, HAIRPACK_Preferences,
    HAIRPACK_OT_add_template, HAIRPACK_OT_new_id, HAIRPACK_OT_color_add, HAIRPACK_OT_color_remove,
    HAIRPACK_OT_cover_ears, HAIRPACK_OT_nape_shell, HAIRPACK_OT_export,
    HAIRPACK_UL_colors, HAIRPACK_PT_main, HAIRPACK_PT_fit, HAIRPACK_PT_pack, HAIRPACK_PT_movement, HAIRPACK_PT_export,
)


def register():
    for cls in classes:
        bpy.utils.register_class(cls)
    bpy.types.Scene.hairstyle_pack = PointerProperty(type=HAIRPACK_Settings)


def unregister():
    del bpy.types.Scene.hairstyle_pack
    for cls in reversed(classes):
        bpy.utils.unregister_class(cls)
