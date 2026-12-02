using System;
using System.Collections.Generic;
using UnityEngine;

namespace HairstyleLoader;

internal sealed class MeshPackResources : MonoBehaviour
{
    public readonly List<Mesh> Meshes = new();
    [NonSerialized] public Material? Material;
    [NonSerialized] public Texture2D? ColorTexture;
    [NonSerialized] public Color AverageColor;

    private void OnDestroy()
    {
        foreach (Mesh mesh in Meshes)
            Destroy(mesh);
        Destroy(Material);
        Destroy(ColorTexture);
    }
}
