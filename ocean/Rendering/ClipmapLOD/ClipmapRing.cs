using Godot;

namespace Ocean.Rendering.ClipmapLOD;

/// <summary>
/// A single LOD ring in the clipmap system.
/// Each ring is a flat XZ grid mesh that follows the camera and samples
/// from the same displacement texture at its own scale.
///
/// The ring snaps to a grid to prevent vertex "swimming" during camera movement,
/// and vertices near the edge morph to the next ring's height to avoid cracks.
/// </summary>
public class ClipmapRing
{
    public int Level { get; private set; }
    public int Resolution { get; private set; }
    public float WorldSize { get; private set; }
    public float SnapInterval { get; private set; }

    public MeshInstance3D MeshInstance { get; private set; }
    public Vector3 CurrentSnappedPosition { get; private set; }

    private float _morphStart;
    private float _morphEnd;

    public ClipmapRing(int level, ClipmapConfig config, Material material)
    {
        Level = level;
        Resolution = config.RingResolution;
        WorldSize = config.GetRingSize(level);
        SnapInterval = config.GetSnapInterval(level);
        _morphStart = config.MorphStart;
        _morphEnd = config.MorphEnd;

        // Generate the grid mesh
        var mesh = OceanMesh.GenerateGrid(Resolution, WorldSize);

        MeshInstance = new MeshInstance3D
        {
            Mesh = mesh,
            MaterialOverride = material,
            Name = $"ClipmapRing_LOD{Level}"
        };
    }

    /// <summary>
    /// Add this ring's MeshInstance3D to the scene tree.
    /// </summary>
    public void AddToScene(Node parent)
    {
        parent.AddChild(MeshInstance);
    }

    /// <summary>
    /// Remove this ring from the scene tree.
    /// </summary>
    public void RemoveFromScene()
    {
        if (GodotObject.IsInstanceValid(MeshInstance))
        {
            MeshInstance.QueueFree();
        }
    }

    /// <summary>
    /// Update ring position to follow camera.
    /// Position snaps to grid to prevent vertex swimming.
    /// </summary>
    public void UpdatePosition(Vector3 cameraPosition)
    {
        // Snap camera position to grid interval
        float snappedX = Mathf.Floor(cameraPosition.X / SnapInterval) * SnapInterval;
        float snappedZ = Mathf.Floor(cameraPosition.Z / SnapInterval) * SnapInterval;

        // Keep Y at 0 (ocean surface is at y=0 in world space)
        CurrentSnappedPosition = new Vector3(snappedX, 0f, snappedZ);

        MeshInstance.Position = CurrentSnappedPosition;
    }

    /// <summary>
    /// Calculate the morph alpha for a given world position.
    /// Returns 0 = full resolution (center), 1 = fully morphed to next ring (edge).
    /// </summary>
    public float CalculateMorphAlpha(Vector3 worldPosition)
    {
        Vector3 localPos = worldPosition - CurrentSnappedPosition;
        float halfSize = WorldSize / 2.0f;

        // Distance from center in XZ, normalized to [-1, 1]
        float dx = Mathf.Abs(localPos.X) / halfSize;
        float dz = Mathf.Abs(localPos.Z) / halfSize;
        float maxDist = Mathf.Max(dx, dz);

        // Morph alpha: 0 at morphStart, 1 at morphEnd
        return Mathf.Clamp((maxDist - _morphStart) / (_morphEnd - _morphStart), 0f, 1f);
    }

    /// <summary>
    /// Set the material for this ring (can be different per LOD level for optimization).
    /// </summary>
    public void SetMaterial(Material material)
    {
        MeshInstance.MaterialOverride = material;
    }

    /// <summary>
    /// Set visibility of this ring.
    /// </summary>
    public void SetVisible(bool visible)
    {
        MeshInstance.Visible = visible;
    }

    /// <summary>
    /// Get the shader parameters for this ring's LOD configuration.
    /// </summary>
    public void GetShaderParams(out float lodWorldSize, out float lodUvScale)
    {
        lodWorldSize = WorldSize;
        // UV scale: how displacement texture maps to this ring
        // Larger rings = smaller UV scale (texture is stretched over larger area)
        lodUvScale = 1.0f / (WorldSize / 1000.0f); // Normalized to 1000m patch
    }
}
