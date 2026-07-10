using Godot;

namespace Ocean.Scene;

/// <summary>
/// Manages environmental effects for the ocean:
/// - Underwater post-processing (color shift, fog, distortion)
/// - Surface transition effects
/// - Sky/environment lighting coordination
///
/// Attach to the Ocean node or as a separate node in the scene.
/// </summary>
public partial class OceanEnvironment : Node
{
    /// <summary>Reference to the ocean system.</summary>
    public Ocean Ocean { get; set; }

    /// <summary>Reference to the camera tracker.</summary>
    public OceanCameraTracker CameraTracker { get; set; }

    // --- Underwater Effect Settings ---

    [Export]
    public bool EnableUnderwaterEffects { get; set; } = true;

    [Export]
    public Color UnderwaterFogColor { get; set; } = new Color(0.0f, 0.15f, 0.3f, 1.0f);

    [Export(PropertyHint.Range, "0,1,0.01")]
    public float UnderwaterFogDensity { get; set; } = 0.05f;

    [Export(PropertyHint.Range, "0,0.5,0.001")]
    public float UnderwaterDistortion { get; set; } = 0.02f;

    [Export]
    public Color SurfaceTransitionColor { get; set; } = new Color(0.4f, 0.7f, 0.9f, 0.5f);

    [Export(PropertyHint.Range, "0,2,0.01")]
    public float SurfaceTransitionWidth { get; set; } = 0.5f;

    // --- Sky/Environment ---

    [Export]
    public WorldEnvironment WorldEnvironment { get; set; }

    [Export]
    public DirectionalLight3D SunLight { get; set; }

    // --- State ---

    private bool _wasUnderwater;
    private float _transitionTimer;

    // Cached default environment settings
    private Color _defaultFogColor;
    private float _defaultFogDensity;
    private Environment.FogModeEnum _defaultFogMode;
    private bool _defaultsCaptured;

    public override void _Ready()
    {
        CaptureDefaults();
    }

    public override void _Process(double delta)
    {
        if (!EnableUnderwaterEffects) return;

        bool isUnderwater = CameraTracker?.IsUnderwater ?? false;

        if (isUnderwater)
        {
            ApplyUnderwaterEffects((float)delta);
        }
        else if (_wasUnderwater)
        {
            // Just surfaced - restore defaults
            RestoreEnvironmentDefaults();
        }

        // Handle surface transition (camera near water surface)
        float depth = CameraTracker?.DepthBelowSurface ?? 0f;
        UpdateSurfaceTransition(depth);

        _wasUnderwater = isUnderwater;
    }

    private void CaptureDefaults()
    {
        if (WorldEnvironment?.Environment == null) return;

        _defaultFogColor = WorldEnvironment.Environment.FogLightColor;
        _defaultFogDensity = WorldEnvironment.Environment.FogDensity;
        _defaultFogMode = WorldEnvironment.Environment.FogMode;
        _defaultsCaptured = true;
    }

    private void ApplyUnderwaterEffects(float delta)
    {
        if (WorldEnvironment?.Environment == null) return;

        var env = WorldEnvironment.Environment;

        // Enable volumetric fog for underwater
        env.FogMode = Environment.FogModeEnum.Exponential;
        env.FogDensity = UnderwaterFogDensity;
        env.FogLightColor = UnderwaterFogColor;

        // Adjust ambient/sky contribution for underwater
        env.AmbientLightColor = new Color(0.0f, 0.1f, 0.3f, 1.0f);

        // Reduce sun light intensity
        if (SunLight != null)
        {
            SunLight.LightEnergy = Mathf.Lerp(SunLight.LightEnergy, 0.3f, delta * 5f);
        }
    }

    private void RestoreEnvironmentDefaults()
    {
        if (!_defaultsCaptured || WorldEnvironment?.Environment == null) return;

        var env = WorldEnvironment.Environment;
        env.FogLightColor = _defaultFogColor;
        env.FogDensity = _defaultFogDensity;
        env.FogMode = _defaultFogMode;
    }

    private void UpdateSurfaceTransition(float depth)
    {
        // When camera is near the water surface, apply transition effects
        // This is where you'd control the underwater post-process shader blend
        float t = Mathf.Clamp(Mathf.Abs(depth) / SurfaceTransitionWidth, 0f, 1f);

        // At t=1 (at surface), apply surface effects
        // At t=0 (deep underwater or high above), no surface effect
    }

    /// <summary>
    /// Get the environment blend factor (0 = fully above water, 1 = fully underwater).
    /// </summary>
    public float GetUnderwaterBlend()
    {
        if (CameraTracker == null) return 0f;
        float depth = CameraTracker.DepthBelowSurface;
        if (depth <= 0f) return 0f;
        return Mathf.Clamp(depth / SurfaceTransitionWidth, 0f, 1f);
    }
}
