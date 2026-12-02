"""The one-off fit that was baked into wolf-cut.blend on 2026-12-02. Kept for reference.

After fit_player_reference, the ears and nape shell were done with Hairstyle Loader's
kit/hair_tools.py (--cover-ears --nape-shell).

wolf-cut-authoring.blend is the shape before these steps. wolf-cut.blend already contains the result,
so the export doesn't run them. Don't run them again on wolf-cut.blend, or the hair is fitted twice.
They only make sense if you start over from wolf-cut-authoring.blend, or need to adapt to a changed player head.
"""
import bpy
from mathutils import Vector


def fit_player_reference(meshes):
    for obj in meshes:
        world = obj.matrix_world.copy()
        inverse = world.inverted()
        for vertex in obj.data.vertices:
            x, y, z = world @ vertex.co
            # Taper the vertical scale below the nape so the locks end around the upper torso.
            height = 1.08 + (z - 0.30) * (0.68 if z >= 0.30 else 0.36)
            # Bring the crown closer to the shared body's head while holding the fringe in place.
            crown = max(0.0, min(1.0, (z - 0.55) / 0.65))
            height -= 0.10 * crown * crown * (3.0 - 2.0 * crown)
            # Pull the cap and side locks inward based on the in-game preview.
            # Keep the lower ends near their existing shoulder clearance.
            cap_weight = max(0.0, min(1.0, (z + 0.32) / 0.75))
            cap_weight *= cap_weight * (3.0 - 2.0 * cap_weight)
            height -= 0.095 * cap_weight + 0.055 * crown
            vertex.co = inverse @ Vector((
                0.009 + x * (0.73 - 0.115 * cap_weight),
                0.041 + y * (0.78 - 0.12 * cap_weight),
                height,
            ))
        obj.data.update()
