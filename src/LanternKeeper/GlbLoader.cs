using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;

namespace LanternKeeper;

/// <summary>
/// Minimal runtime glTF 2.0 Binary (.glb) loader: meshes, materials (base colour, normal map, emission),
/// textures, a bone hierarchy and SkinnedMeshRenderers. No external dependencies.
/// Converts glTF's right-handed space to Unity's by mirroring X (and flipping V for textures).
/// Load once and Instantiate copies: everything it makes (meshes, textures, materials) is shared.
/// </summary>
internal static class GlbLoader
{
    // ---------- public entry point ----------

    /// Loads a GLB file and builds its hierarchy under <paramref name="parent"/>. Returns the model's root.
    internal static Transform Load(string path, Transform parent)
    {
        byte[] data = File.ReadAllBytes(path);
        return Load(data, parent, Path.GetFileNameWithoutExtension(path));
    }

    internal static Transform Load(byte[] data, Transform parent, string name = "GLB Model")
    {
        // Header
        if (data.Length < 12) throw new Exception("GLB too small");
        if (BitConverter.ToUInt32(data, 0) != 0x46546C67) throw new Exception("Not a GLB file (bad magic)");
        uint version = BitConverter.ToUInt32(data, 4);
        if (version != 2) throw new Exception($"Unsupported GLB version {version}");

        // Chunks
        string json = null;
        int binOffset = -1;
        int offset = 12;
        while (offset + 8 <= data.Length)
        {
            int chunkLen = (int)BitConverter.ToUInt32(data, offset);
            uint chunkType = BitConverter.ToUInt32(data, offset + 4);
            if (chunkType == 0x4E4F534A) json = Encoding.UTF8.GetString(data, offset + 8, chunkLen); // JSON
            else if (chunkType == 0x004E4942 && binOffset < 0) binOffset = offset + 8;            // BIN
            offset += 8 + chunkLen;
        }
        if (json == null) throw new Exception("No JSON chunk");
        if (binOffset < 0) throw new Exception("No BIN chunk");

        var gltf = new GltfJson(json);
        var ctx = new LoadContext { Data = data, BinOffset = binOffset, Gltf = gltf };

        ctx.Materials = new Material[gltf.Materials.Count];
        for (int i = 0; i < gltf.Materials.Count; i++)
            ctx.Materials[i] = BuildMaterial(ctx, i);

        // Nodes: create, parent, then local transforms.
        var root = new GameObject(name);
        root.transform.SetParent(parent, false);
        ctx.NodeTransforms = new Transform[gltf.Nodes.Count];
        for (int i = 0; i < gltf.Nodes.Count; i++)
            ctx.NodeTransforms[i] = new GameObject(string.IsNullOrEmpty(gltf.Nodes[i].Name) ? $"Node_{i}" : gltf.Nodes[i].Name).transform;
        for (int i = 0; i < gltf.Nodes.Count; i++)
            if (gltf.Nodes[i].Children != null)
                foreach (int c in gltf.Nodes[i].Children)
                    ctx.NodeTransforms[c].SetParent(ctx.NodeTransforms[i], false);
        for (int i = 0; i < gltf.Nodes.Count; i++)
        {
            var node = gltf.Nodes[i];
            var t = ctx.NodeTransforms[i];
            if (node.Translation != null) t.localPosition = new Vector3(-node.Translation[0], node.Translation[1], node.Translation[2]);
            if (node.Rotation != null) t.localRotation = new Quaternion(node.Rotation[0], -node.Rotation[1], -node.Rotation[2], node.Rotation[3]);
            if (node.Scale != null) t.localScale = new Vector3(node.Scale[0], node.Scale[1], node.Scale[2]);
        }
        if (gltf.Scenes.Count > 0)
            foreach (int n in gltf.Scenes[Mathf.Clamp(gltf.Scene, 0, gltf.Scenes.Count - 1)].Nodes)
                ctx.NodeTransforms[n].SetParent(root.transform, false);
        for (int i = 0; i < gltf.Nodes.Count; i++)
            if (ctx.NodeTransforms[i].parent == null)
                ctx.NodeTransforms[i].SetParent(root.transform, false);

        // Skins: bones and bind poses.
        ctx.SkinBones = new Transform[gltf.Skins.Count][];
        ctx.SkinBindPoses = new Matrix4x4[gltf.Skins.Count][];
        for (int s = 0; s < gltf.Skins.Count; s++) BuildSkin(ctx, s);

        for (int i = 0; i < gltf.Nodes.Count; i++)
            if (gltf.Nodes[i].Mesh >= 0) BuildMeshOnNode(ctx, i);

        // Models exported from a viewer (e.g. Sketchfab) keep the viewer's camera tilt and offset on the nodes
        // above the skeleton, which the bind poses don't include. Clear them, so the skinned model stands the
        // way it was made: upright (+Y), facing +Z, at its own origin.
        if (gltf.Skins.Count > 0) ResetAboveSkeleton(ctx, gltf.Skins[0], root.transform);

        return root.transform;
    }

    // ---------- context ----------

    private class LoadContext
    {
        public byte[] Data;
        public int BinOffset;
        public GltfJson Gltf;
        public Material[] Materials;
        public Transform[] NodeTransforms;
        public Transform[][] SkinBones;
        public Matrix4x4[][] SkinBindPoses;
        public readonly Dictionary<int, Texture2D> Textures = new();
    }

    // ---------- binary data ----------

    private static byte[] ReadBufferView(LoadContext ctx, int bvIndex)
    {
        var bv = ctx.Gltf.BufferViews[bvIndex];
        byte[] result = new byte[bv.ByteLength];
        Buffer.BlockCopy(ctx.Data, ctx.BinOffset + bv.ByteOffset, result, 0, bv.ByteLength);
        return result;
    }

    /// Reads an accessor's components as floats (normalized integer types are scaled to 0..1).
    private static float[] ReadFloats(LoadContext ctx, int accIndex, out int components)
    {
        var acc = ctx.Gltf.Accessors[accIndex];
        var bv = ctx.Gltf.BufferViews[acc.BufferView];
        components = TypeComponents(acc.Type);
        int size = ComponentSize(acc.ComponentType);
        int stride = bv.ByteStride > 0 ? bv.ByteStride : size * components;
        int start = ctx.BinOffset + bv.ByteOffset + acc.ByteOffset;
        var result = new float[acc.Count * components];
        byte[] d = ctx.Data;
        for (int i = 0; i < acc.Count; i++)
        {
            int o = start + i * stride;
            for (int k = 0; k < components; k++)
            {
                int p = o + k * size;
                result[i * components + k] = acc.ComponentType switch
                {
                    5126 => BitConverter.ToSingle(d, p),
                    5121 => acc.Normalized ? d[p] / 255f : d[p],
                    5123 => acc.Normalized ? BitConverter.ToUInt16(d, p) / 65535f : BitConverter.ToUInt16(d, p),
                    5120 => acc.Normalized ? Mathf.Max((sbyte)d[p] / 127f, -1f) : (sbyte)d[p],
                    5122 => acc.Normalized ? Mathf.Max(BitConverter.ToInt16(d, p) / 32767f, -1f) : BitConverter.ToInt16(d, p),
                    5125 => BitConverter.ToUInt32(d, p),
                    _ => throw new Exception($"Unknown component type {acc.ComponentType}")
                };
            }
        }
        return result;
    }

    private static int[] ReadInts(LoadContext ctx, int accIndex)
    {
        var acc = ctx.Gltf.Accessors[accIndex];
        var bv = ctx.Gltf.BufferViews[acc.BufferView];
        int components = TypeComponents(acc.Type);
        int size = ComponentSize(acc.ComponentType);
        int stride = bv.ByteStride > 0 ? bv.ByteStride : size * components;
        int start = ctx.BinOffset + bv.ByteOffset + acc.ByteOffset;
        var result = new int[acc.Count * components];
        byte[] d = ctx.Data;
        for (int i = 0; i < acc.Count; i++)
        for (int k = 0; k < components; k++)
        {
            int p = start + i * stride + k * size;
            result[i * components + k] = acc.ComponentType switch
            {
                5121 => d[p],
                5123 => BitConverter.ToUInt16(d, p),
                5125 => (int)BitConverter.ToUInt32(d, p),
                _ => throw new Exception($"Unsupported index/joint type {acc.ComponentType}")
            };
        }
        return result;
    }

    private static int ComponentSize(int componentType) => componentType switch
    {
        5120 or 5121 => 1,
        5122 or 5123 => 2,
        5125 or 5126 => 4,
        _ => throw new Exception($"Unknown component type {componentType}")
    };

    private static int TypeComponents(string type) => type switch
    {
        "SCALAR" => 1, "VEC2" => 2, "VEC3" => 3, "VEC4" => 4, "MAT4" => 16,
        _ => throw new Exception($"Unknown accessor type {type}")
    };

    // ---------- textures ----------

    /// Loads a texture the first time a material needs it (unused images are never decoded),
    /// then compresses it on the GPU side and drops the CPU copy.
    private static Texture2D GetTexture(LoadContext ctx, int textureIndex, bool linear)
    {
        if (textureIndex < 0 || textureIndex >= ctx.Gltf.GltfTextures.Count) return null;
        int image = ctx.Gltf.GltfTextures[textureIndex].Source;
        if (image < 0 || image >= ctx.Gltf.Images.Count || ctx.Gltf.Images[image].BufferView < 0) return null;
        int key = image * 2 + (linear ? 1 : 0);
        if (ctx.Textures.TryGetValue(key, out Texture2D cached)) return cached;

        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, true, linear);
        if (!tex.LoadImage(ReadBufferView(ctx, ctx.Gltf.Images[image].BufferView), false))
        {
            UnityEngine.Object.Destroy(tex);
            ctx.Textures[key] = null;
            return null;
        }
        tex.name = ctx.Gltf.Images[image].Name ?? $"Tex_{image}";
        tex.wrapMode = TextureWrapMode.Repeat;
        tex.filterMode = FilterMode.Trilinear;
        tex.anisoLevel = 4;
        if (tex.width % 4 == 0 && tex.height % 4 == 0) tex.Compress(false);
        tex.Apply(false, true);
        tex.hideFlags = HideFlags.DontUnloadUnusedAsset;
        ctx.Textures[key] = tex;
        return tex;
    }

    // ---------- materials ----------

    private static Material BuildMaterial(LoadContext ctx, int matIndex)
    {
        var mat = ctx.Gltf.Materials[matIndex];
        Color baseColor = mat.BaseColorFactor != null && mat.BaseColorFactor.Length >= 4
            ? new Color(mat.BaseColorFactor[0], mat.BaseColorFactor[1], mat.BaseColorFactor[2], mat.BaseColorFactor[3])
            : Color.white;
        // glTF colour factors are linear; Unity material colours are given in sRGB.
        Material m = Art.Lit(baseColor.gamma, mat.MetallicFactor, 1f - mat.RoughnessFactor);
        m.name = mat.Name ?? $"Mat_{matIndex}";
        m.hideFlags = HideFlags.DontUnloadUnusedAsset;

        Texture2D baseTex = GetTexture(ctx, mat.BaseColorTextureIndex, false);
        if (baseTex && m.HasProperty("_MainTex")) m.SetTexture("_MainTex", baseTex);

        Texture2D normalTex = GetTexture(ctx, mat.NormalTextureIndex, true);
        if (normalTex && m.HasProperty("_BumpMap"))
        {
            m.EnableKeyword("_NORMALMAP");
            m.SetTexture("_BumpMap", normalTex);
            m.SetFloat("_BumpScale", 1f);
        }

        // Emission: emissiveFactor (times the emissive texture, if any).
        if (mat.EmissiveFactor != null && mat.EmissiveFactor.Length >= 3
            && mat.EmissiveFactor[0] + mat.EmissiveFactor[1] + mat.EmissiveFactor[2] > 0.001f)
        {
            Art.SetEmission(m, new Color(mat.EmissiveFactor[0], mat.EmissiveFactor[1], mat.EmissiveFactor[2]));
            Texture2D emissiveTex = GetTexture(ctx, mat.EmissiveTextureIndex, false);
            if (emissiveTex && m.HasProperty("_EmissionMap")) m.SetTexture("_EmissionMap", emissiveTex);
        }

        if (mat.AlphaMode == "BLEND")
        {
            m.SetFloat("_Mode", 2); // Fade
            m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.DisableKeyword("_ALPHATEST_ON");
            m.EnableKeyword("_ALPHABLEND_ON");
            m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            m.renderQueue = 3000;
        }
        else if (mat.AlphaMode == "MASK")
        {
            m.SetFloat("_Mode", 1); // Cutout
            m.SetFloat("_Cutoff", mat.AlphaCutoff);
            m.EnableKeyword("_ALPHATEST_ON");
            m.DisableKeyword("_ALPHABLEND_ON");
            m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            m.renderQueue = 2450;
        }

        if (mat.DoubleSided && m.HasProperty("_Cull")) m.SetInt("_Cull", 0);
        return m;
    }

    // ---------- skinning ----------

    private static void BuildSkin(LoadContext ctx, int skinIndex)
    {
        var skin = ctx.Gltf.Skins[skinIndex];
        var bones = new Transform[skin.Joints.Length];
        for (int i = 0; i < bones.Length; i++) bones[i] = ctx.NodeTransforms[skin.Joints[i]];
        ctx.SkinBones[skinIndex] = bones;

        var poses = new Matrix4x4[bones.Length];
        if (skin.InverseBindMatrices >= 0)
        {
            float[] f = ReadFloats(ctx, skin.InverseBindMatrices, out _);
            for (int i = 0; i < poses.Length; i++)
            {
                int o = i * 16;
                var m = new Matrix4x4();
                // glTF matrices are column-major.
                m.m00 = f[o]; m.m10 = f[o + 1]; m.m20 = f[o + 2]; m.m30 = f[o + 3];
                m.m01 = f[o + 4]; m.m11 = f[o + 5]; m.m21 = f[o + 6]; m.m31 = f[o + 7];
                m.m02 = f[o + 8]; m.m12 = f[o + 9]; m.m22 = f[o + 10]; m.m32 = f[o + 11];
                m.m03 = f[o + 12]; m.m13 = f[o + 13]; m.m23 = f[o + 14]; m.m33 = f[o + 15];
                // Mirror X on both sides (S * M * S): negate the entries where exactly one index is 0.
                m.m01 = -m.m01; m.m02 = -m.m02; m.m03 = -m.m03;
                m.m10 = -m.m10; m.m20 = -m.m20; m.m30 = -m.m30;
                poses[i] = m;
            }
        }
        else
            for (int i = 0; i < poses.Length; i++) poses[i] = Matrix4x4.identity;
        ctx.SkinBindPoses[skinIndex] = poses;
    }

    /// Resets every node between the model root and the skeleton's top joint to identity.
    private static void ResetAboveSkeleton(LoadContext ctx, GltfSkin skin, Transform root)
    {
        if (skin.Joints == null || skin.Joints.Length == 0) return;
        Transform top = ctx.NodeTransforms[skin.Skeleton >= 0 ? skin.Skeleton : skin.Joints[0]];
        var joints = new HashSet<Transform>(ctx.SkinBones[0]);
        while (top.parent && joints.Contains(top.parent)) top = top.parent;
        for (Transform t = top.parent; t && t != root; t = t.parent)
        {
            t.localPosition = Vector3.zero;
            t.localRotation = Quaternion.identity;
            t.localScale = Vector3.one;
        }
    }

    // ---------- meshes ----------

    private static void BuildMeshOnNode(LoadContext ctx, int nodeIndex)
    {
        var node = ctx.Gltf.Nodes[nodeIndex];
        var gltfMesh = ctx.Gltf.Meshes[node.Mesh];
        Transform target = ctx.NodeTransforms[nodeIndex];
        int p = 0;

        foreach (var prim in gltfMesh.Primitives)
        {
            if (prim.Mode != 4 || !prim.Attributes.TryGetValue("POSITION", out int posAcc)) continue; // triangles only

            // Each primitive gets its own object (a node can hold several, each with its own material).
            Transform holder = target;
            if (gltfMesh.Primitives.Count > 1 && p > 0)
            {
                holder = new GameObject($"{target.name} ({p})").transform;
                holder.SetParent(target, false);
            }
            p++;

            var mesh = new Mesh { name = gltfMesh.Name ?? $"Mesh_{node.Mesh}" };
            float[] pos = ReadFloats(ctx, posAcc, out _);
            int vertexCount = pos.Length / 3;
            if (vertexCount > 65535) mesh.indexFormat = IndexFormat.UInt32;

            var v = new Vector3[vertexCount];
            for (int i = 0; i < vertexCount; i++) v[i] = new Vector3(-pos[i * 3], pos[i * 3 + 1], pos[i * 3 + 2]);
            mesh.vertices = v;

            if (prim.Attributes.TryGetValue("NORMAL", out int normAcc))
            {
                float[] n = ReadFloats(ctx, normAcc, out _);
                var normals = new Vector3[vertexCount];
                for (int i = 0; i < vertexCount; i++) normals[i] = new Vector3(-n[i * 3], n[i * 3 + 1], n[i * 3 + 2]);
                mesh.normals = normals;
            }
            if (prim.Attributes.TryGetValue("TEXCOORD_0", out int uvAcc))
            {
                float[] uv = ReadFloats(ctx, uvAcc, out _);
                var uvs = new Vector2[vertexCount];
                // glTF's UV origin is the image's top-left; Unity's is bottom-left.
                for (int i = 0; i < vertexCount; i++) uvs[i] = new Vector2(uv[i * 2], 1f - uv[i * 2 + 1]);
                mesh.uv = uvs;
            }
            if (prim.Attributes.TryGetValue("TANGENT", out int tanAcc))
            {
                float[] tg = ReadFloats(ctx, tanAcc, out _);
                var tangents = new Vector4[vertexCount];
                // Mirroring X and flipping V each flip handedness, so w stays as it is.
                for (int i = 0; i < vertexCount; i++) tangents[i] = new Vector4(-tg[i * 4], tg[i * 4 + 1], tg[i * 4 + 2], tg[i * 4 + 3]);
                mesh.tangents = tangents;
            }

            int[] indices;
            if (prim.Indices >= 0) indices = ReadInts(ctx, prim.Indices);
            else
            {
                indices = new int[vertexCount];
                for (int i = 0; i < vertexCount; i++) indices[i] = i;
            }
            // Mirroring flips the winding.
            for (int i = 0; i + 2 < indices.Length; i += 3) (indices[i], indices[i + 2]) = (indices[i + 2], indices[i]);
            mesh.triangles = indices;

            if (!prim.Attributes.ContainsKey("NORMAL")) mesh.RecalculateNormals();
            Material mat = prim.Material >= 0 && prim.Material < ctx.Materials.Length ? ctx.Materials[prim.Material] : Art.Lit(Color.gray);
            if (!prim.Attributes.ContainsKey("TANGENT") && mat && mat.IsKeywordEnabled("_NORMALMAP") && mesh.uv.Length > 0) mesh.RecalculateTangents();

            bool skinned = node.Skin >= 0 && node.Skin < ctx.SkinBones.Length
                           && prim.Attributes.TryGetValue("JOINTS_0", out int jointsAcc)
                           && prim.Attributes.TryGetValue("WEIGHTS_0", out int weightsAcc);
            if (skinned)
            {
                int[] j = ReadInts(ctx, prim.Attributes["JOINTS_0"]);
                float[] w = ReadFloats(ctx, prim.Attributes["WEIGHTS_0"], out _);
                var weights = new BoneWeight[vertexCount];
                for (int i = 0; i < vertexCount; i++)
                {
                    int b = i * 4;
                    float sum = w[b] + w[b + 1] + w[b + 2] + w[b + 3];
                    float k = sum > 0f ? 1f / sum : 0f;
                    weights[i] = new BoneWeight
                    {
                        boneIndex0 = j[b], weight0 = w[b] * k,
                        boneIndex1 = j[b + 1], weight1 = w[b + 1] * k,
                        boneIndex2 = j[b + 2], weight2 = w[b + 2] * k,
                        boneIndex3 = j[b + 3], weight3 = w[b + 3] * k
                    };
                }
                mesh.boneWeights = weights;
                mesh.bindposes = ctx.SkinBindPoses[node.Skin];
            }
            mesh.RecalculateBounds();
            mesh.hideFlags = HideFlags.DontUnloadUnusedAsset;

            if (skinned)
            {
                Transform[] bones = ctx.SkinBones[node.Skin];
                var smr = holder.gameObject.AddComponent<SkinnedMeshRenderer>();
                smr.sharedMesh = mesh;
                smr.sharedMaterial = mat;
                smr.bones = bones;
                smr.rootBone = bones.Length > 0 ? bones[0] : holder;
                smr.updateWhenOffscreen = true; // bones get posed far from the bind pose, so keep bounds current
            }
            else
            {
                holder.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
                holder.gameObject.AddComponent<MeshRenderer>().sharedMaterial = mat;
            }
        }
    }

    // ---------- glTF JSON ----------

    internal class GltfJson
    {
        public int Scene;
        public List<GltfScene> Scenes = new();
        public List<GltfNode> Nodes = new();
        public List<GltfMesh> Meshes = new();
        public List<GltfMaterial> Materials = new();
        public List<GltfTexture> GltfTextures = new();
        public List<GltfImage> Images = new();
        public List<GltfAccessor> Accessors = new();
        public List<GltfBufferView> BufferViews = new();
        public List<GltfSkin> Skins = new();

        public GltfJson(string json)
        {
            var root = MiniJson.Parse(json);
            if (root == null) throw new Exception("Failed to parse glTF JSON");

            if (root.TryGetValue("scene", out object sceneObj)) Scene = ToInt(sceneObj);
            foreach (var d in List(root, "scenes")) Scenes.Add(ParseScene(d));
            foreach (var d in List(root, "nodes")) Nodes.Add(ParseNode(d));
            foreach (var d in List(root, "meshes")) Meshes.Add(ParseMesh(d));
            foreach (var d in List(root, "materials")) Materials.Add(ParseMaterial(d));
            foreach (var d in List(root, "textures")) GltfTextures.Add(new GltfTexture { Source = Int(d, "source", -1) });
            foreach (var d in List(root, "images"))
                Images.Add(new GltfImage { Name = d.TryGetValue("name", out object n) ? n as string : null, BufferView = Int(d, "bufferView", -1) });
            foreach (var d in List(root, "accessors"))
                Accessors.Add(new GltfAccessor
                {
                    BufferView = Int(d, "bufferView", 0), ByteOffset = Int(d, "byteOffset", 0), ComponentType = Int(d, "componentType", 0),
                    Count = Int(d, "count", 0), Type = d.TryGetValue("type", out object t) ? (string)t : "SCALAR",
                    Normalized = d.TryGetValue("normalized", out object norm) && norm is bool b && b
                });
            foreach (var d in List(root, "bufferViews"))
                BufferViews.Add(new GltfBufferView { ByteOffset = Int(d, "byteOffset", 0), ByteLength = Int(d, "byteLength", 0), ByteStride = Int(d, "byteStride", 0) });
            foreach (var d in List(root, "skins")) Skins.Add(ParseSkin(d));
        }

        private static IEnumerable<Dictionary<string, object>> List(Dictionary<string, object> d, string key)
        {
            if (!d.TryGetValue(key, out object o) || o is not List<object> list) yield break;
            foreach (object item in list)
                if (item is Dictionary<string, object> dict) yield return dict;
        }

        private static GltfScene ParseScene(Dictionary<string, object> d)
        {
            var s = new GltfScene();
            if (d.TryGetValue("nodes", out object n))
                foreach (var i in (List<object>)n) s.Nodes.Add(ToInt(i));
            return s;
        }

        private static GltfNode ParseNode(Dictionary<string, object> d)
        {
            var n = new GltfNode
            {
                Name = d.TryGetValue("name", out object name) ? name as string : null,
                Mesh = Int(d, "mesh", -1),
                Skin = Int(d, "skin", -1)
            };
            if (d.TryGetValue("children", out object ch))
            {
                n.Children = new List<int>();
                foreach (var c in (List<object>)ch) n.Children.Add(ToInt(c));
            }
            if (d.TryGetValue("translation", out object t)) n.Translation = ToFloatArray((List<object>)t);
            if (d.TryGetValue("rotation", out object r)) n.Rotation = ToFloatArray((List<object>)r);
            if (d.TryGetValue("scale", out object s)) n.Scale = ToFloatArray((List<object>)s);
            return n;
        }

        private static GltfMesh ParseMesh(Dictionary<string, object> d)
        {
            var m = new GltfMesh { Name = d.TryGetValue("name", out object name) ? name as string : null };
            foreach (var pd in List(d, "primitives"))
            {
                var p = new GltfPrimitive { Indices = Int(pd, "indices", -1), Material = Int(pd, "material", -1), Mode = Int(pd, "mode", 4) };
                if (pd.TryGetValue("attributes", out object attrs))
                    foreach (var kv in (Dictionary<string, object>)attrs)
                        p.Attributes[kv.Key] = ToInt(kv.Value);
                m.Primitives.Add(p);
            }
            return m;
        }

        private static GltfMaterial ParseMaterial(Dictionary<string, object> d)
        {
            var m = new GltfMaterial { Name = d.TryGetValue("name", out object name) ? name as string : null };
            if (d.TryGetValue("doubleSided", out object ds) && ds is bool dsb) m.DoubleSided = dsb;
            if (d.TryGetValue("alphaMode", out object am)) m.AlphaMode = (string)am;
            if (d.TryGetValue("alphaCutoff", out object ac)) m.AlphaCutoff = ToFloat(ac);
            if (d.TryGetValue("emissiveFactor", out object ef)) m.EmissiveFactor = ToFloatArray((List<object>)ef);
            m.EmissiveTextureIndex = TexIndex(d, "emissiveTexture");
            m.NormalTextureIndex = TexIndex(d, "normalTexture");
            if (d.TryGetValue("pbrMetallicRoughness", out object pbr) && pbr is Dictionary<string, object> pd)
            {
                if (pd.TryGetValue("baseColorFactor", out object bcf)) m.BaseColorFactor = ToFloatArray((List<object>)bcf);
                if (pd.TryGetValue("metallicFactor", out object mf)) m.MetallicFactor = ToFloat(mf);
                if (pd.TryGetValue("roughnessFactor", out object rf)) m.RoughnessFactor = ToFloat(rf);
                m.BaseColorTextureIndex = TexIndex(pd, "baseColorTexture");
            }
            return m;
        }

        private static int TexIndex(Dictionary<string, object> d, string key)
            => d.TryGetValue(key, out object o) && o is Dictionary<string, object> td ? Int(td, "index", -1) : -1;

        private static GltfSkin ParseSkin(Dictionary<string, object> d)
        {
            var s = new GltfSkin { InverseBindMatrices = Int(d, "inverseBindMatrices", -1), Skeleton = Int(d, "skeleton", -1) };
            var list = d.TryGetValue("joints", out object j) ? (List<object>)j : new List<object>();
            s.Joints = new int[list.Count];
            for (int i = 0; i < list.Count; i++) s.Joints[i] = ToInt(list[i]);
            return s;
        }

        private static int Int(Dictionary<string, object> d, string key, int fallback) => d.TryGetValue(key, out object o) && o != null ? ToInt(o) : fallback;
        private static int ToInt(object o) => o is double d ? (int)d : Convert.ToInt32(o);
        private static float ToFloat(object o) => o is double d ? (float)d : Convert.ToSingle(o);
        private static float[] ToFloatArray(List<object> list)
        {
            var arr = new float[list.Count];
            for (int i = 0; i < list.Count; i++) arr[i] = ToFloat(list[i]);
            return arr;
        }
    }

    internal class GltfScene { public List<int> Nodes = new(); }
    internal class GltfNode
    {
        public string Name; public int Mesh = -1; public int Skin = -1;
        public List<int> Children; public float[] Translation, Rotation, Scale;
    }
    internal class GltfMesh { public string Name; public List<GltfPrimitive> Primitives = new(); }
    internal class GltfPrimitive { public int Indices = -1; public int Material = -1; public int Mode = 4; public Dictionary<string, int> Attributes = new(); }
    internal class GltfMaterial
    {
        public string Name; public bool DoubleSided; public string AlphaMode = "OPAQUE"; public float AlphaCutoff = 0.5f;
        public float[] BaseColorFactor; public float MetallicFactor = 1f; public float RoughnessFactor = 1f;
        public float[] EmissiveFactor;
        public int BaseColorTextureIndex = -1; public int NormalTextureIndex = -1; public int EmissiveTextureIndex = -1;
    }
    internal class GltfTexture { public int Source = -1; }
    internal class GltfImage { public string Name; public int BufferView = -1; }
    internal class GltfAccessor { public int BufferView; public int ByteOffset; public int ComponentType; public int Count; public string Type; public bool Normalized; }
    internal class GltfBufferView { public int ByteOffset; public int ByteLength; public int ByteStride; }
    internal class GltfSkin { public int InverseBindMatrices = -1; public int Skeleton = -1; public int[] Joints; }
}

/// <summary>
/// Minimal JSON parser for glTF. Returns Dictionary&lt;string,object&gt; for objects,
/// List&lt;object&gt; for arrays, string, double, bool or null.
/// </summary>
internal static class MiniJson
{
    internal static Dictionary<string, object> Parse(string json)
    {
        int i = 0;
        SkipWhitespace(json, ref i);
        return ParseObject(json, ref i);
    }

    private static void SkipWhitespace(string s, ref int i)
    {
        while (i < s.Length && (s[i] == ' ' || s[i] == '\t' || s[i] == '\n' || s[i] == '\r')) i++;
    }

    private static object ParseValue(string s, ref int i)
    {
        SkipWhitespace(s, ref i);
        if (i >= s.Length) return null;
        char c = s[i];
        if (c == '{') return ParseObject(s, ref i);
        if (c == '[') return ParseArray(s, ref i);
        if (c == '"') return ParseString(s, ref i);
        if (c == 't') { i += 4; return true; }
        if (c == 'f') { i += 5; return false; }
        if (c == 'n') { i += 4; return null; }
        return ParseNumber(s, ref i);
    }

    private static Dictionary<string, object> ParseObject(string s, ref int i)
    {
        var dict = new Dictionary<string, object>();
        i++; // {
        SkipWhitespace(s, ref i);
        if (i < s.Length && s[i] == '}') { i++; return dict; }
        while (i < s.Length)
        {
            SkipWhitespace(s, ref i);
            string key = ParseString(s, ref i);
            SkipWhitespace(s, ref i);
            i++; // :
            dict[key] = ParseValue(s, ref i);
            SkipWhitespace(s, ref i);
            if (i < s.Length && s[i] == ',') i++;
            else break;
        }
        SkipWhitespace(s, ref i);
        if (i < s.Length && s[i] == '}') i++;
        return dict;
    }

    private static List<object> ParseArray(string s, ref int i)
    {
        var list = new List<object>();
        i++; // [
        SkipWhitespace(s, ref i);
        if (i < s.Length && s[i] == ']') { i++; return list; }
        while (i < s.Length)
        {
            list.Add(ParseValue(s, ref i));
            SkipWhitespace(s, ref i);
            if (i < s.Length && s[i] == ',') i++;
            else break;
        }
        SkipWhitespace(s, ref i);
        if (i < s.Length && s[i] == ']') i++;
        return list;
    }

    private static string ParseString(string s, ref int i)
    {
        i++; // opening "
        var sb = new StringBuilder();
        while (i < s.Length)
        {
            char c = s[i++];
            if (c == '"') return sb.ToString();
            if (c == '\\' && i < s.Length)
            {
                char e = s[i++];
                switch (e)
                {
                    case 'n': sb.Append('\n'); break;
                    case 'r': sb.Append('\r'); break;
                    case 't': sb.Append('\t'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'u':
                        if (i + 4 <= s.Length)
                        {
                            sb.Append((char)Convert.ToInt32(s.Substring(i, 4), 16));
                            i += 4;
                        }
                        break;
                    default: sb.Append(e); break; // " \ /
                }
            }
            else sb.Append(c);
        }
        return sb.ToString();
    }

    private static double ParseNumber(string s, ref int i)
    {
        int start = i;
        if (i < s.Length && (s[i] == '-' || s[i] == '+')) i++;
        while (i < s.Length && (char.IsDigit(s[i]) || s[i] == '.' || s[i] == 'e' || s[i] == 'E' || ((s[i] == '-' || s[i] == '+') && (s[i - 1] == 'e' || s[i - 1] == 'E')))) i++;
        return double.Parse(s.Substring(start, i - start), System.Globalization.CultureInfo.InvariantCulture);
    }
}
