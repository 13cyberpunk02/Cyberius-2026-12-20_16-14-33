"""
Batch-converts the Neo-Eden GLB library to FBX for Unity.

Usage (from a shell):
  blender -b --factory-startup -P convert_glb.py -- <src_models_dir> <out_dir>

<src_models_dir> holds city/ and cars/ with .glb files (meshopt-compressed is fine).
Output:
  <out_dir>/City/<id>.fbx, <out_dir>/Cars/<id>.fbx  - meshes, material slot names preserved
  <out_dir>/Textures/<id>__<image>.png               - textures that were embedded in the GLBs
  <out_dir>/materials.json                           - glTF material parameters per model/material

Static buildings are joined into one mesh (one submesh per material), so Unity gets a single renderer.
Anything that animates (cars, trains, fish, the sky planet, landmarks) keeps its node hierarchy.
"""
import bpy, sys, os, json, struct

argv = sys.argv[sys.argv.index("--") + 1:]
SRC, OUT = argv[0], argv[1]
TEX = os.path.join(OUT, "Textures")
os.makedirs(TEX, exist_ok=True)

KEEP_HIERARCHY_PREFIX = ("tr_", "train_", "koi_", "whale_", "sky_", "landmark_", "person_", "holo_")


def glb_json(path):
    with open(path, "rb") as f:
        b = f.read()
    ln, = struct.unpack_from("<I", b, 12)
    return json.loads(b[20:20 + ln])


def material_params(j):
    out = {}
    imgs = j.get("images", [])
    texs = j.get("textures", [])

    def tex_name(info):
        if not info:
            return None
        t = texs[info["index"]]
        src = t.get("source")
        if src is None:
            return None
        return imgs[src].get("name") or ("Image_%d" % src)

    for m in j.get("materials", []):
        pbr = m.get("pbrMetallicRoughness", {})
        ext = m.get("extensions", {})
        out[m.get("name", "")] = {
            "baseColor": pbr.get("baseColorFactor", [1, 1, 1, 1]),
            "metallic": pbr.get("metallicFactor", 1.0),
            "roughness": pbr.get("roughnessFactor", 1.0),
            "emissive": m.get("emissiveFactor", [0, 0, 0]),
            "emissiveStrength": ext.get("KHR_materials_emissive_strength", {}).get("emissiveStrength", 1.0),
            "baseTex": tex_name(pbr.get("baseColorTexture")),
            "emissiveTex": tex_name(m.get("emissiveTexture")),
            "alphaMode": m.get("alphaMode", "OPAQUE"),
            "doubleSided": m.get("doubleSided", False),
        }
    return out


def convert(src, dst_fbx, model_id, keep_hierarchy):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=src)

    # embedded images -> PNG files Unity can import
    for img in bpy.data.images:
        if img.packed_file is None and not img.filepath:
            continue
        safe = "".join(c if c.isalnum() or c in "_-" else "_" for c in img.name)
        path = os.path.join(TEX, "%s__%s.png" % (model_id, safe))
        img.filepath_raw = path
        img.file_format = "PNG"
        try:
            img.save()
        except Exception as e:
            print("WARN image save failed", img.name, e)

    # shared meshes with per-object materials would lose their material slots in FBX
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.make_single_user(object=True, obdata=True, material=False)
    for o in bpy.context.scene.objects:
        if o.type == "MESH":
            for i, slot in enumerate(o.material_slots):
                if slot.link == "OBJECT" and slot.material is not None:
                    m = slot.material
                    slot.link = "DATA"
                    o.data.materials[i] = m
    meshes = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    if not keep_hierarchy and len(meshes) > 1:
        bpy.ops.object.select_all(action="DESELECT")
        for o in meshes:
            o.select_set(True)
        bpy.context.view_layer.objects.active = meshes[0]
        bpy.ops.object.join()
        joined = bpy.context.view_layer.objects.active
        # unparent (keep transform) and drop the now empty helper nodes
        bpy.ops.object.parent_clear(type="CLEAR_KEEP_TRANSFORM")
        for o in list(bpy.context.scene.objects):
            if o.type == "EMPTY":
                bpy.data.objects.remove(o, do_unlink=True)
        bpy.ops.object.select_all(action="DESELECT")
        joined.select_set(True)
        bpy.context.view_layer.objects.active = joined
        bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
        joined.name = model_id

    bpy.ops.export_scene.fbx(
        filepath=dst_fbx,
        use_selection=False,
        object_types={"MESH", "EMPTY"},
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z",
        axis_up="Y",
        # baking the axis conversion only works for parentless objects; hierarchies are converted by Unity
        bake_space_transform=not keep_hierarchy,
        mesh_smooth_type="OFF",
        use_mesh_modifiers=True,
        add_leaf_bones=False,
        path_mode="STRIP",
        embed_textures=False,
        use_custom_props=False,
    )


all_params = {}
for sub, outsub in (("city", "City"), ("cars", "Cars")):
    sdir = os.path.join(SRC, sub)
    odir = os.path.join(OUT, outsub)
    os.makedirs(odir, exist_ok=True)
    for f in sorted(os.listdir(sdir)):
        if not f.endswith(".glb"):
            continue
        mid = f[:-4]
        src = os.path.join(sdir, f)
        keep = sub == "cars" or mid.startswith(KEEP_HIERARCHY_PREFIX)
        try:
            all_params[mid] = material_params(glb_json(src))
            convert(src, os.path.join(odir, mid + ".fbx"), mid, keep)
            print("CONVERTED", outsub, mid, "hierarchy" if keep else "joined")
        except Exception as e:
            print("FAILED", mid, e)

with open(os.path.join(OUT, "materials.json"), "w", encoding="utf-8") as f:
    json.dump(all_params, f, indent=1, ensure_ascii=False)
print("DONE")
