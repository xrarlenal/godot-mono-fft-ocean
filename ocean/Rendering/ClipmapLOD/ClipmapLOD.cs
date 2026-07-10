using Godot;

namespace Ocean.Rendering.ClipmapLOD;

/// <summary>
/// Manages the clipmap LOD system for the ocean.
/// Maintains multiple concentric clipmap rings at decreasing resolutions,
/// each following the camera with grid-snapped positioning.
///
/// Ring layout:
///   Ring 0: Inner ring, highest resolution, smallest area (~100m)
///   Ring 1: Medium ring, half resolution, 2x area (~400m)
///   Ring 2: Outer ring, quarter resolution, 4x area (~1600m)
///   Ring 3: Far ring, eighth resolution, 8x area (~6400m)
/// </summary>
public class ClipmapLOD
{
    public ClipmapRing[] Rings { get; private set; }
    public int RingCount => Rings?.Length ?? 0;

    private ClipmapConfig _config;
    private bool _isInitialized;

    public ClipmapLOD(ClipmapConfig config)
    {
        _config = config;
    }

    /// <summary>
    /// Initialize and create all clipmap rings.
    /// </summary>
    public void Initialize(Node parent, Material material)
    {
        Rings = new ClipmapRing[_config.RingCount];

        for (int i = 0; i < _config.RingCount; i++)
        {
            var ring = new ClipmapRing(i, _config, material);
            Rings[i] = ring;
            ring.AddToScene(parent);
        }

        _isInitialized = true;
    }

    /// <summary>
    /// Update all rings to follow the camera.
    /// Called every frame from _Process.
    /// </summary>
    public void Update(Vector3 cameraPosition)
    {
        if (!_isInitialized) return;

        for (int i = 0; i < Rings.Length; i++)
        {
            Rings[i].UpdatePosition(cameraPosition);
        }
    }

    /// <summary>
    /// Apply LOD morph parameters to the ocean material for a specific ring.
    /// Ring 0 (inner) uses full detail with edge morph to Ring 1.
    /// Outer rings use reduced detail.
    /// </summary>
    public void ApplyMaterialParams(OceanMaterial oceanMaterial, int ringLevel)
    {
        if (ringLevel < 0 || ringLevel >= Rings.Length) return;

        var ring = Rings[ringLevel];
        ring.GetShaderParams(out float lodWorldSize, out float lodUvScale);

        // For ring 0, morph alpha is always 0 (no lower ring to morph to)
        // For other rings, calculate edge morph alpha
        float morphAlpha = 0f;

        oceanMaterial.UpdateUniforms(
            null, // profile - set separately
            default, // displacement texture RID
            default, // foam texture RID
            morphAlpha,
            lodWorldSize,
            lodUvScale,
            Vector3.Zero // camera pos
        );
    }

    /// <summary>
    /// Clean up all rings.
    /// </summary>
    public void Dispose()
    {
        if (Rings != null)
        {
            foreach (var ring in Rings)
            {
                ring?.RemoveFromScene();
            }
            Rings = null;
        }
        _isInitialized = false;
    }
}
