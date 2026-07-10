using Godot;

namespace Ocean.Rendering.ClipmapLOD;

/// <summary>
/// Configuration for the clipmap LOD system.
/// Each ring doubles in world size but maintains the same vertex resolution.
/// </summary>
public class ClipmapConfig
{
    /// <summary>Number of LOD rings.</summary>
    public int RingCount { get; set; } = 4;

    /// <summary>Vertex resolution per ring (same for all rings).</summary>
    public int RingResolution { get; set; } = 64;

    /// <summary>World-space size of the innermost ring (Ring 0).</summary>
    public float BaseSize { get; set; } = 100.0f;

    /// <summary>Size multiplier between rings (typically 2.0).</summary>
    public float SizeMultiplier { get; set; } = 2.0f;

    /// <summary>Grid snap interval as fraction of ring size (e.g., 0.125 = snap to 1/8 grid).</summary>
    public float SnapFraction { get; set; } = 0.125f;

    /// <summary>Distance from ring edge where morphing begins (fraction of ring size).</summary>
    public float MorphStart { get; set; } = 0.7f;

    /// <summary>Distance from ring edge where morphing completes (fraction of ring size).</summary>
    public float MorphEnd { get; set; } = 1.0f;

    /// <summary>
    /// Get the world size for a given ring level.
    /// Ring 0 = BaseSize, Ring 1 = BaseSize * SizeMultiplier, etc.
    /// </summary>
    public float GetRingSize(int ringLevel)
    {
        return BaseSize * Mathf.Pow(SizeMultiplier, ringLevel);
    }

    /// <summary>
    /// Get the snap interval for a given ring level.
    /// </summary>
    public float GetSnapInterval(int ringLevel)
    {
        return GetRingSize(ringLevel) * SnapFraction;
    }
}
