using Godot;

namespace Ocean.Rendering;

/// <summary>
/// Manages the ShaderMaterial for ocean surface rendering.
/// Creates and updates the material with computed textures and parameters.
/// </summary>
public class OceanMaterial
{
    public ShaderMaterial Material { get; private set; }

    private bool _isCreated;

    /// <summary>
    /// Create the ocean shader material from .gdshader file.
    /// </summary>
    public void Create()
    {
        // Load the ocean shader
        var shader = GD.Load<Shader>("res://ocean/Shaders/ocean/ocean_vertex.glsl");
        if (shader == null)
        {
            // Try loading as .gdshader
            shader = GD.Load<Shader>("res://ocean/Shaders/ocean/ocean_surface.gdshader");
        }

        if (shader == null)
        {
            GD.PrintErr("OceanMaterial: Failed to load ocean shader!");
            return;
        }

        Material = new ShaderMaterial
        {
            Shader = shader
        };

        _isCreated = true;
    }

    /// <summary>
    /// Update material uniforms with current ocean state.
    /// </summary>
    public void UpdateUniforms(OceanProfile profile, Rid displacementTextureRid, Rid foamTextureRid,
        float lodMorphAlpha, float lodWorldSize, float lodUvScale, Vector3 cameraPosition)
    {
        if (!_isCreated || Material == null) return;

        // Set displacement texture
        // Note: RID-based texture binding requires RenderingServer
        // For ShaderMaterial, we'd use texture parameter names
        // Material.SetShaderParameter("displacement_map", displacementTexture);

        // LOD parameters
        Material.SetShaderParameter("lod_morph_alpha", lodMorphAlpha);
        Material.SetShaderParameter("lod_world_size", lodWorldSize);
        Material.SetShaderParameter("lod_uv_scale", lodUvScale);
        Material.SetShaderParameter("camera_position", cameraPosition);

        // Displacement settings
        Material.SetShaderParameter("displacement_scale", 1.0f);
        Material.SetShaderParameter("choppiness", profile.Choppiness);
        Material.SetShaderParameter("patch_size", profile.PatchSize);

        // Water appearance
        Material.SetShaderParameter("shallow_color", profile.ShallowWaterColor);
        Material.SetShaderParameter("deep_color", profile.DeepWaterColor);
        Material.SetShaderParameter("max_depth", profile.MaxWaterDepth);
        Material.SetShaderParameter("foam_intensity", profile.FoamIntensity);
        Material.SetShaderParameter("foam_coverage", profile.FoamCoverage);
        Material.SetShaderParameter("edge_foam_distance", profile.EdgeFoamDistance);

        // Lighting
        Material.SetShaderParameter("specular_intensity", profile.SpecularIntensity);
        Material.SetShaderParameter("roughness_min", profile.RoughnessMin);
        Material.SetShaderParameter("roughness_max", profile.RoughnessMax);
    }

    /// <summary>
    /// Dispose the material.
    /// </summary>
    public void Dispose()
    {
        if (Material != null && GodotObject.IsInstanceValid(Material))
        {
            Material.Dispose();
        }
        _isCreated = false;
    }
}
