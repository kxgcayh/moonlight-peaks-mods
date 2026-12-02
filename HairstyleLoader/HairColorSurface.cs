using UnityEngine;

namespace HairstyleLoader;

internal sealed class HairColorSurface : MonoBehaviour
{
    public string StyleKey = "";
    private HairColorModifier? owner;
    private readonly MaterialPropertyBlock block = new();
    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorProperty = Shader.PropertyToID("_Color");

    public void Apply(HairColorModifier modifier, Color tint)
    {
        owner = modifier;
        SetTint(tint);
    }

    public void Remove(HairColorModifier modifier)
    {
        if (owner != modifier)
            return;
        owner = null;
        SetTint(Color.white);
    }

    private void SetTint(Color tint)
    {
        foreach (Renderer renderer in GetComponentsInChildren<Renderer>(true))
        {
            Material material = renderer.sharedMaterial;
            if (material == null)
                continue;
            renderer.GetPropertyBlock(block);
            if (material.HasProperty(BaseColor))
                block.SetColor(BaseColor, material.GetColor(BaseColor) * tint);
            else if (material.HasProperty(ColorProperty))
                block.SetColor(ColorProperty, material.GetColor(ColorProperty) * tint);
            renderer.SetPropertyBlock(block);
        }
    }
}
