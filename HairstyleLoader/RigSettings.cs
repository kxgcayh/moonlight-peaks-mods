using System;
using UnityEngine;

namespace HairstyleLoader;

// Optional "rig" block in pack.json. The defaults are what Wolf Cut uses.
[Serializable]
internal sealed class RigSettings
{
    // Whether long hair sways with the idle animation. Off keeps the whole style rigid on the head and neck.
    public bool sway = true;
    // How strongly hanging hair follows the sway, 0 to 1.
    public float swayAmount = 1f;
    // How much face-framing locks at the front follow, compared with hair at the back, 0 to 1.
    public float frontLocks = .45f;
    // Where sway begins, in game units above the hair chain's upper joint (about the back of the crown).
    // Lower values keep more of the upper hair still. Hair is fully swaying 0.25 below this point.
    public float swayStart = .10f;

    public RigSettings Checked(Action<string> warn)
    {
        float Clamp(string name, float value, float min, float max)
        {
            if (float.IsNaN(value) || value < min || value > max)
            {
                float fixedValue = float.IsNaN(value) ? min : Mathf.Clamp(value, min, max);
                warn($"rig.{name} must be between {min} and {max}; using {fixedValue}.");
                return fixedValue;
            }
            return value;
        }
        return new RigSettings
        {
            sway = sway,
            swayAmount = Clamp(nameof(swayAmount), swayAmount, 0f, 1f),
            frontLocks = Clamp(nameof(frontLocks), frontLocks, 0f, 1f),
            swayStart = Clamp(nameof(swayStart), swayStart, -.5f, .5f),
        };
    }
}
