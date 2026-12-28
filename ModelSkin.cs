using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace LastCallLounge
{
    // Swaps a placeholder box for a real model loaded from the "models" folder next to the DLL.
    // No Unity project or asset bundle needed: the model is a small .mesh file plus normal image files.
    //
    // For a model called "QuotaSlots" it looks for:
    //   models/QuotaSlots.mesh          (shape, made from the Blender/Meshy model)
    //   models/QuotaSlots_albedo.jpg    (colour)            .png also works
    //   models/QuotaSlots_normal.png    (bumps)             optional
    //   models/QuotaSlots_mask.png      (metal/shine)       optional
    // If the .mesh file is missing, the placeholder box simply stays.
    internal class ModelSkin : MonoBehaviour
    {
        public string modelName;

        internal static string Folder;   // the plugin folder, set by Plugin.Awake

        // Mod managers flatten the package on install, so the model files can end up
        // right next to the DLL instead of in a "models" subfolder. Check both.
        private static string ModelsDir
        {
            get
            {
                string sub = Path.Combine(Folder, "models");
                return Directory.Exists(sub) ? sub : Folder;
            }
        }

        private static readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();
        private static readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();

        internal static bool Exists(string name) =>
            Folder != null && File.Exists(Path.Combine(ModelsDir, name + ".mesh"));

        private void Start()
        {
            Mesh mesh = GetMesh(modelName);
            Material mat = GetMaterial(modelName);
            if (mesh == null || mat == null) return;

            // Hide the placeholder box (its collider stays, so you still bump into it)
            Transform body = transform.Find("Body");
            if (body != null)
            {
                var boxRenderer = body.GetComponent<Renderer>();
                if (boxRenderer != null) boxRenderer.enabled = false;
            }

            var model = new GameObject("Model");
            model.transform.SetParent(transform, false);
            model.layer = body != null ? body.gameObject.layer : gameObject.layer;
            model.AddComponent<MeshFilter>().sharedMesh = mesh;
            model.AddComponent<MeshRenderer>().sharedMaterial = mat;
        }

        // ---------- shape ----------
        private static Mesh GetMesh(string name)
        {
            if (meshes.TryGetValue(name, out Mesh cached)) return cached;
            string path = Path.Combine(ModelsDir, name + ".mesh");
            Mesh mesh = null;
            int triCount = 0;
            try
            {
                using (var r = new BinaryReader(File.OpenRead(path)))
                {
                    if (new string(r.ReadChars(4)) != "LCLM") throw new InvalidDataException("not a lounge mesh file");
                    int vertCount = r.ReadInt32();
                    int indexCount = r.ReadInt32();
                    var pos = new Vector3[vertCount];
                    var nrm = new Vector3[vertCount];
                    var uv = new Vector2[vertCount];
                    for (int i = 0; i < vertCount; i++)
                    {
                        pos[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                        nrm[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                        uv[i] = new Vector2(r.ReadSingle(), r.ReadSingle());
                    }
                    var tris = new int[indexCount];
                    for (int i = 0; i < indexCount; i++) tris[i] = r.ReadInt32();
                    // Flip each triangle's winding: converting from Blender's axes to Unity's mirrors the
                    // model, which turns the faces inside-out (you'd see through the front).
                    for (int i = 0; i + 2 < indexCount; i += 3)
                    {
                        int t = tris[i + 1]; tris[i + 1] = tris[i + 2]; tris[i + 2] = t;
                    }

                    mesh = new Mesh { name = name };
                    if (vertCount > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                    mesh.vertices = pos;
                    mesh.normals = nrm;
                    mesh.uv = uv;
                    mesh.triangles = tris;
                    mesh.RecalculateBounds();
                    mesh.RecalculateTangents(); // needed for the bump map
                    triCount = indexCount / 3;
                    mesh.UploadMeshData(true);
                }
                Plugin.Log.LogInfo($"Loaded model {name} ({triCount} triangles)");
            }
            catch (System.Exception e)
            {
                Plugin.Log.LogWarning($"Couldn't load model {path}: {e.Message}. Keeping the placeholder box.");
            }
            meshes[name] = mesh;
            return mesh;
        }

        // ---------- look ----------
        private static Material GetMaterial(string name)
        {
            if (materials.TryGetValue(name, out Material cached)) return cached;

            Texture2D albedo = LoadTexture(name + "_albedo", linear: false);
            Texture2D normal = LoadTexture(name + "_normal", linear: true);
            Texture2D mask = LoadTexture(name + "_mask", linear: true);

            Material mat = null;
            Shader lit = Shader.Find("HDRP/Lit");
            if (lit != null)
            {
                mat = new Material(lit) { name = name };
                mat.SetColor("_BaseColor", Color.white);
                if (albedo != null) mat.SetTexture("_BaseColorMap", albedo);
                if (normal != null)
                {
                    mat.SetTexture("_NormalMap", normal);
                    mat.SetFloat("_NormalScale", 1f);
                    mat.EnableKeyword("_NORMALMAP");
                    mat.EnableKeyword("_NORMALMAP_TANGENT_SPACE");
                }
                if (mask != null)
                {
                    mat.SetTexture("_MaskMap", mask);
                    mat.EnableKeyword("_MASKMAP");
                }
            }
            else
            {
                // Fallback: copy any material from the level and just put our colour on it
                foreach (var r in FindObjectsOfType<MeshRenderer>())
                {
                    if (r.sharedMaterial != null) { mat = new Material(r.sharedMaterial) { name = name }; break; }
                }
                if (mat != null && albedo != null)
                {
                    mat.mainTexture = albedo;
                    if (mat.HasProperty("_BaseColorMap")) mat.SetTexture("_BaseColorMap", albedo);
                }
            }

            if (mat == null) Plugin.Log.LogWarning($"No material could be made for {name}; keeping the placeholder box.");
            materials[name] = mat;
            return mat;
        }

        private static Texture2D LoadTexture(string baseName, bool linear)
        {
            foreach (string ext in new[] { ".png", ".jpg" })
            {
                string path = Path.Combine(ModelsDir, baseName + ext);
                if (!File.Exists(path)) continue;
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, true, linear) { name = baseName };
                if (!tex.LoadImage(File.ReadAllBytes(path), false))
                {
                    Plugin.Log.LogWarning($"Couldn't read image {path}");
                    return null;
                }
                tex.wrapMode = TextureWrapMode.Clamp;
                tex.anisoLevel = 4;
                tex.Apply(true, true); // build mipmaps, free the CPU copy
                return tex;
            }
            return null;
        }
    }
}
