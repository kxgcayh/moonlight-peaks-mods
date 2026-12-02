using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace HairstyleLoader;

internal static class MeshPack
{
    // Vertex colors are drawn exactly: every triangle gets its own 2x2 block in a half-float color
    // texture. Its three corners sample the triangle's vertex colors, and the fourth texel makes
    // bilinear filtering equal to linear interpolation inside the triangle. URP Lit can't read
    // vertex colors, and this needs no custom shader.
    public static GameObject Load(string path, string name)
    {
        using var reader = new BinaryReader(File.OpenRead(path));
        if (reader.ReadInt32() != 0x314D504D)
            throw new InvalidDataException("Unrecognized hair.mesh format.");
        int count = reader.ReadInt32();
        if (count < 1 || count > 256 || reader.BaseStream.Length > 64 * 1024 * 1024)
            throw new InvalidDataException("Invalid hair.mesh size.");

        var parts = new List<Part>(count);
        long triangles = 0;
        for (int i = 0; i < count; i++)
        {
            Part part = ReadPart(reader);
            parts.Add(part);
            triangles += part.Triangles.Length / 3;
        }
        if (reader.BaseStream.Position != reader.BaseStream.Length)
            throw new InvalidDataException("Unexpected data at the end of hair.mesh.");
        int blocks = (int)Math.Ceiling(Math.Sqrt(triangles));
        if (blocks * 2 > 8192)
            throw new InvalidDataException("hair.mesh has too many triangles for its color texture.");

        Shader shader = Shader.Find("Universal Render Pipeline/Lit") ??
            Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Texture");
        if (shader == null)
            throw new InvalidDataException("The game has no compatible URP shader.");

        int size = Math.Max(2, blocks * 2);
        var pixels = new Color[size * size];
        var root = new GameObject(name);
        root.SetActive(false);
        UnityEngine.Object.DontDestroyOnLoad(root);
        var resources = root.AddComponent<MeshPackResources>();
        try
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBAHalf, false, true)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            resources.ColorTexture = texture;
            var material = new Material(shader) { mainTexture = texture };
            if (material.HasProperty("_Smoothness"))
                material.SetFloat("_Smoothness", .22f);
            resources.Material = material;

            int block = 0;
            Color sum = Color.clear;
            for (int i = 0; i < parts.Count; i++)
                block = BuildMesh(parts[i], i, root.transform, resources, pixels, size, blocks, block, ref sum);
            texture.SetPixels(pixels);
            texture.Apply(false, true);
            resources.AverageColor = sum / Math.Max(1, block * 3);
            return root;
        }
        catch
        {
            UnityEngine.Object.Destroy(root);
            throw;
        }
    }

    private sealed class Part
    {
        public Vector3[] Positions = Array.Empty<Vector3>();
        public Vector3[] Normals = Array.Empty<Vector3>();
        public Color[] Colors = Array.Empty<Color>();
        public int[] Triangles = Array.Empty<int>();
    }

    private static Part ReadPart(BinaryReader reader)
    {
        int vertices = reader.ReadInt32();
        int indices = reader.ReadInt32();
        if (vertices < 3 || vertices > 100_000 || indices < 3 || indices > 600_000 || indices % 3 != 0 ||
            36L * vertices + 4L * indices > reader.BaseStream.Length - reader.BaseStream.Position)
            throw new InvalidDataException("Invalid hairstyle geometry size.");

        var part = new Part
        {
            Positions = new Vector3[vertices],
            Normals = new Vector3[vertices],
            Colors = new Color[vertices],
            Triangles = new int[indices]
        };
        for (int i = 0; i < vertices; i++)
        {
            part.Positions[i] = ReadVector(reader);
            part.Normals[i] = ReadVector(reader);
            Vector3 color = ReadVector(reader);
            part.Colors[i] = new Color(color.x, color.y, color.z, 1f);
        }
        for (int i = 0; i < indices; i++)
        {
            part.Triangles[i] = reader.ReadInt32();
            if ((uint)part.Triangles[i] >= (uint)vertices)
                throw new InvalidDataException("Hairstyle triangle references a missing vertex.");
        }
        return part;
    }

    private static int BuildMesh(Part part, int index, Transform parent, MeshPackResources resources,
        Color[] pixels, int size, int blocksPerRow, int block, ref Color sum)
    {
        int corners = part.Triangles.Length;
        var positions = new Vector3[corners];
        var normals = new Vector3[corners];
        var uv = new Vector2[corners];
        var triangles = new int[corners];
        for (int t = 0; t < corners; t += 3, block++)
        {
            int x = block % blocksPerRow * 2, y = block / blocksPerRow * 2;
            Color c0 = part.Colors[part.Triangles[t]];
            Color c1 = part.Colors[part.Triangles[t + 1]];
            Color c2 = part.Colors[part.Triangles[t + 2]];
            pixels[y * size + x] = c0;
            pixels[y * size + x + 1] = c1;
            pixels[(y + 1) * size + x] = c2;
            pixels[(y + 1) * size + x + 1] = c1 + c2 - c0;
            sum += c0 + c1 + c2;
            for (int k = 0; k < 3; k++)
            {
                int source = part.Triangles[t + k];
                positions[t + k] = part.Positions[source];
                normals[t + k] = part.Normals[source];
                triangles[t + k] = t + k;
            }
            uv[t] = new Vector2((x + .5f) / size, (y + .5f) / size);
            uv[t + 1] = new Vector2((x + 1.5f) / size, (y + .5f) / size);
            uv[t + 2] = new Vector2((x + .5f) / size, (y + 1.5f) / size);
        }
        var mesh = new Mesh
        {
            name = $"Hair lock {index + 1}",
            indexFormat = corners > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16,
            vertices = positions,
            normals = normals,
            uv = uv,
            triangles = triangles
        };
        mesh.RecalculateBounds();
        resources.Meshes.Add(mesh);
        var child = new GameObject(mesh.name);
        child.transform.SetParent(parent, false);
        child.AddComponent<MeshFilter>().sharedMesh = mesh;
        child.AddComponent<MeshRenderer>().sharedMaterial = resources.Material;
        return block;
    }

    private static Vector3 ReadVector(BinaryReader reader)
    {
        var vector = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
        if (!float.IsFinite(vector.x) || !float.IsFinite(vector.y) || !float.IsFinite(vector.z))
            throw new InvalidDataException("Non-finite hairstyle vertex data.");
        return vector;
    }
}
