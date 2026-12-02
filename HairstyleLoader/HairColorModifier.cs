using UnityEngine;

namespace HairstyleLoader;

internal sealed class HairColorModifier : MonoBehaviour, ICustomizationModifier
{
    public string StyleKey = "";
    public Color Tint = Color.white;
    private CustomizationTarget? target;
    private HairColorSurface? surface;

    public void Setup(CustomizationTarget target) => this.target = target;

    public void Apply()
    {
        if (target == null)
            return;

        foreach (var candidate in target.Customizer.GetComponentsInChildren<HairColorSurface>(true))
        {
            if (candidate.StyleKey != StyleKey)
                continue;
            surface = candidate;
            surface.Apply(this, Tint);
            break;
        }
    }

    public void Remove()
    {
        if (surface != null)
            surface.Remove(this);
        surface = null;
    }
}
