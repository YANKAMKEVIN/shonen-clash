# Convertit un VRM (VRoid Studio, VRM 0.x ou 1.0) en FBX binaire + textures PNG pour l'import humanoïde du projet.
#
# Usage :
#   blender -b --python tools/vrm-to-fbx.py -- <modele.vrm> <dossier_sortie> <nomBase>
# Produit <dossier_sortie>/<nomBase>_TPose.fbx et les textures à côté (le FBX les référence par nom relatif),
# puis un résumé (os, maillages, triangles, pose, textures). Placer le dossier sous
# Assets/ShonenClash/Characters/Import/VRoid/<nomBase>/ et ajouter une ligne dans CharacterImportSettings.Models.
#
# Prérequis : extension officielle « VRM format » installée dans Blender
#   blender -b --command extension install vrm --enable
import os
import sys

import bpy
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
if len(argv) != 3:
    print(__doc__ or "arguments : <modele.vrm> <dossier_sortie> <nomBase>")
    sys.exit(2)
src, out_dir, base = argv
src = os.path.abspath(src)
out_dir = os.path.abspath(out_dir)
os.makedirs(out_dir, exist_ok=True)
fbx_path = os.path.join(out_dir, base + "_TPose.fbx")

bpy.ops.wm.read_homefile(use_empty=True)  # garde les préférences (extension VRM activée)
bpy.ops.import_scene.vrm(filepath=src)

armatures = [o for o in bpy.data.objects if o.type == "ARMATURE"]
meshes = [o for o in bpy.data.objects if o.type == "MESH"]
if not armatures or not meshes:
    print(f"ERREUR : import VRM sans armature ({len(armatures)}) ou sans maillage ({len(meshes)})")
    sys.exit(1)
arm = armatures[0]

# Pose de liaison : T-pose attendue par l'import humanoïde (VRM 0.x la garantit ; VRM 1.0 aussi en pratique).
upper = next((b for b in arm.data.bones if "upperarm" in b.name.lower() and ("_l_" in b.name.lower() or b.name.lower().endswith("_l") or ".l" in b.name.lower() or "left" in b.name.lower())), None)
pose = "inconnue"
if upper is not None:
    d = (upper.tail_local - upper.head_local)
    pose = "T-pose" if abs(d.x) > abs(d.y) * 1.2 else ("A-pose" if abs(d.x) > abs(d.y) * 0.4 else "bras baissés")

# Matériaux : couleur de base, mode alpha, double face, lus dans l'extension MToon (VRoid) ou, à défaut, dans le
# Principled BSDF (matériaux glTF simples). Écrits dans <nomBase>_materials.json avec la correspondance humanoïde ;
# l'import Unity (CharacterImportSettings) crée les matériaux toon texturés et l'avatar à partir de ce fichier.
import json

def snake_to_camel(n):
    parts = n.split("_")
    return parts[0] + "".join(x.capitalize() for x in parts[1:])

def base_color_of(m):
    """(image, [r,g,b,a], alphaMode, cutoff, doubleSided)"""
    try:
        mt = m.vrm_addon_extension.mtoon1
        if mt.enabled:
            pbr = mt.pbr_metallic_roughness
            img = pbr.base_color_texture.index.source
            return img, [float(x) for x in pbr.base_color_factor], str(mt.alpha_mode), float(mt.alpha_cutoff), bool(mt.double_sided)
    except Exception:
        pass
    img, color = None, [1.0, 1.0, 1.0, 1.0]
    alpha = "OPAQUE"
    if m.node_tree is not None:
        for n in m.node_tree.nodes:
            if n.type == "BSDF_PRINCIPLED":
                inp = n.inputs.get("Base Color")
                if inp is not None:
                    color = [float(x) for x in inp.default_value]
                    for l in inp.links:
                        src = l.from_node
                        while src is not None and src.type != "TEX_IMAGE" and src.inputs and src.inputs[0].links:
                            src = src.inputs[0].links[0].from_node
                        if src is not None and src.type == "TEX_IMAGE":
                            img = src.image
                break
    try:
        if m.blend_method in ("CLIP",):
            alpha = "MASK"
        elif m.blend_method in ("BLEND", "HASHED"):
            alpha = "BLEND"
    except Exception:
        pass
    return img, color, alpha, 0.5, not getattr(m, "use_backface_culling", True)

# Correspondance humanoïde (VRM 1.0, sinon 0.x) : nom VRM (camelCase) -> nom d'os.
human_bones = []
vrm_version = "1"
try:
    hb = arm.data.vrm_addon_extension.vrm1.humanoid.human_bones
    for prop in hb.bl_rna.properties:
        if prop.identifier in ("rna_type", "name"):
            continue
        slot = getattr(hb, prop.identifier, None)
        node = getattr(slot, "node", None)
        bone = getattr(node, "bone_name", "")
        if bone:
            human_bones.append({"human": snake_to_camel(prop.identifier), "bone": bone})
except Exception as e:
    print("humanoid vrm1 :", e)
if not any(h["human"] == "hips" for h in human_bones):
    human_bones = []
    vrm_version = "0"
    try:
        for h in arm.data.vrm_addon_extension.vrm0.humanoid.human_bones:
            if h.node.bone_name:
                human_bones.append({"human": h.bone, "bone": h.node.bone_name})
    except Exception as e:
        print("humanoid vrm0 :", e)

used_materials = []
for o in meshes:
    for slot in o.material_slots:
        if slot.material is not None and slot.material not in used_materials:
            used_materials.append(slot.material)

# Variantes cachées : certains VRM (ex. extractions de jeux) gardent des maillages alternatifs (cheveux Super Saiyan…)
# masqués par une couleur de base d'alpha 0. Le toon du jeu ignore cet alpha : on supprime ces faces à la conversion.
hidden = [m for m in used_materials if base_color_of(m)[1][3] <= 0.001]
if hidden:
    import bmesh
    for o in meshes:
        idx = {i for i, s in enumerate(o.material_slots) if s.material in hidden}
        if not idx:
            continue
        bm = bmesh.new()
        bm.from_mesh(o.data)
        faces = [f for f in bm.faces if f.material_index in idx]
        bmesh.ops.delete(bm, geom=faces, context="FACES")
        bm.to_mesh(o.data)
        bm.free()
        print(f"faces masquées supprimées : {len(faces)} dans {o.name} ({', '.join(m.name for m in hidden)})")
    used_materials = [m for m in used_materials if m not in hidden]

# Facteur d'exposition global : certains exporteurs (UniVRM ancien sur des extractions de jeux) posent le même gris
# (r = g = b < 1) comme couleur de base sur tous les matériaux texturés ; MToon compense par son éclairage, pas le toon
# du jeu. On le remet à blanc quand il est identique partout.
_colors = {tuple(round(c, 3) for c in base_color_of(m)[1][:3]) for m in used_materials if base_color_of(m)[0] is not None}
grey_factor = None
if len(_colors) == 1:
    _c = next(iter(_colors))
    if _c[0] == _c[1] == _c[2] and 0.2 < _c[0] < 0.999:
        grey_factor = _c[0]
        print(f"facteur gris uniforme {grey_factor} remis à 1 sur {len(used_materials)} matériaux")

materials_json = []
images = {}
for m in used_materials:
    img, color, alpha, cutoff, double_sided = base_color_of(m)
    if grey_factor is not None and img is not None:
        color = [1.0, 1.0, 1.0, color[3]]
    file = None
    if img is not None:
        safe = "".join(ch if ch.isalnum() or ch in "-_." else "_" for ch in img.name)
        if not safe.lower().endswith(".png"):
            safe += ".png"
        images[img] = safe
        file = safe
    materials_json.append({"name": m.name, "baseMap": file, "alphaMode": alpha, "cutoff": cutoff,
                           "doubleSided": double_sided, "baseColor": color})

# Textures de couleur de base seulement, écrites en PNG à côté du FBX.
for img, safe in images.items():
    path = os.path.join(out_dir, safe)
    img.file_format = "PNG"
    img.filepath_raw = path
    try:
        img.save()
    except RuntimeError:
        img.save_render(path)

with open(os.path.join(out_dir, base + "_materials.json"), "w", encoding="utf-8") as f:
    json.dump({"vrmVersion": vrm_version, "humanBones": human_bones, "materials": materials_json}, f, ensure_ascii=False, indent=1)

# Normalise : échelle appliquée, rotations figées (le VRM est en mètres, Y vers le haut côté glTF ; Blender gère).
bpy.ops.object.select_all(action="SELECT")
bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)

tris = sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for o in meshes)
height = max((arm.matrix_world @ Vector(c)).z for o in meshes for c in o.bound_box)

bpy.ops.object.select_all(action="SELECT")
bpy.ops.export_scene.fbx(
    filepath=fbx_path,
    use_selection=True,
    object_types={"ARMATURE", "MESH"},
    use_mesh_modifiers=True,
    mesh_smooth_type="FACE",
    use_tspace=False,
    add_leaf_bones=False,
    primary_bone_axis="Y",
    secondary_bone_axis="X",
    armature_nodetype="NULL",
    bake_anim=False,
    apply_unit_scale=True,
    apply_scale_options="FBX_SCALE_ALL",
    axis_forward="-Z",
    axis_up="Y",
    path_mode="RELATIVE",
    embed_textures=False,
    use_custom_props=False,
)

textures = sorted(f for f in os.listdir(out_dir) if f.lower().endswith((".png", ".jpg", ".jpeg")))
size_mb = os.path.getsize(fbx_path) / 1e6
print("---- vrm-to-fbx ----")
print(f"source      : {src}")
print(f"fbx         : {fbx_path} ({size_mb:.1f} Mo)")
print(f"armature    : {arm.name}, {len(arm.data.bones)} os, pose de liaison {pose}")
print(f"maillages   : {len(meshes)} ({', '.join(o.name for o in meshes)})")
print(f"triangles   : {tris}, hauteur {height:.2f} m")
print(f"materiaux   : {len(used_materials)} utilisés ({sum(1 for x in materials_json if x['baseMap'])} texturés), VRM {vrm_version}, {len(human_bones)} os humanoïdes")
print(f"textures    : {len(textures)} → {', '.join(textures)}")
