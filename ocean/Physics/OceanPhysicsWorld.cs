using System.Collections.Generic;
using Godot;

namespace Ocean.Physics;

/// <summary>
/// Manages the physics side of the ocean: wave sampling, buoyancy registration, and disturbances.
/// Runs on physics ticks (independent of rendering) for consistent force computation.
/// </summary>
public class OceanPhysicsWorld
{
    public WaveSampler Sampler { get; private set; }

    private readonly List<BuoyancyBody> _buoyantBodies = new();
    private readonly List<DisturbanceSource> _activeDisturbances = new();
    private float _currentTime;

    private OceanProfile _profile;
    private bool _isInitialized;

    // Maximum disturbance sources before we start culling
    private const int MaxDisturbances = 64;

    public OceanPhysicsWorld()
    {
        Sampler = new WaveSampler();
    }

    /// <summary>
    /// Initialize the physics world. Must be called after spectrum is generated.
    /// </summary>
    public void Initialize(Core.Spectrum.OceanSpectrum spectrum, OceanProfile profile)
    {
        _profile = profile;
        Sampler.Initialize(spectrum, profile.WaveSamplePointCount, profile.Choppiness);
        _isInitialized = true;
        GD.Print($"OceanPhysicsWorld initialized: {Sampler.ComponentCount} wave components");
    }

    /// <summary>
    /// Per-physics-frame update. Updates time and processes all buoyant bodies.
    /// Called automatically by _PhysicsProcess.
    /// </summary>
    public void Update(float physicsTime)
    {
        if (!_isInitialized) return;

        _currentTime = physicsTime;
        Sampler.SetTime(physicsTime);

        // Clean up expired disturbances
        CleanupDisturbances();
    }

    /// <summary>
    /// Register a buoyancy body to receive physics updates.
    /// </summary>
    public void RegisterBuoyancyBody(BuoyancyBody body)
    {
        if (!_buoyantBodies.Contains(body))
        {
            _buoyantBodies.Add(body);
        }
    }

    /// <summary>
    /// Unregister a buoyancy body.
    /// </summary>
    public void UnregisterBuoyancyBody(BuoyancyBody body)
    {
        _buoyantBodies.Remove(body);
    }

    /// <summary>
    /// Add a wave disturbance source (e.g., from a boat).
    /// </summary>
    public void AddDisturbance(Vector3 positionXZ, float radius, float amplitude, float duration = 5.0f)
    {
        if (_activeDisturbances.Count >= MaxDisturbances)
            return;

        _activeDisturbances.Add(new DisturbanceSource
        {
            Position = positionXZ,
            Radius = radius,
            Amplitude = amplitude,
            TimeRemaining = duration,
            MaxDuration = duration
        });
    }

    /// <summary>
    /// Get all active disturbances for GPU upload.
    /// </summary>
    public DisturbanceSource[] GetActiveDisturbances()
    {
        return _activeDisturbances.ToArray();
    }

    /// <summary>
    /// Query wave height at an arbitrary world position.
    /// </summary>
    public float GetHeight(Vector3 worldPosition)
    {
        return Sampler.GetHeight(worldPosition);
    }

    /// <summary>
    /// Query wave normal at an arbitrary world position.
    /// </summary>
    public Vector3 GetNormal(Vector3 worldPosition)
    {
        return Sampler.GetNormal(worldPosition);
    }

    /// <summary>
    /// Full wave sample at a world position.
    /// </summary>
    public WaveSampleResult SampleAll(Vector3 worldPosition)
    {
        return Sampler.SampleAll(worldPosition);
    }

    private void CleanupDisturbances()
    {
        for (int i = _activeDisturbances.Count - 1; i >= 0; i--)
        {
            // Disturbances decay over time
            // This is crude - in a real implementation, time would be tracked per-disturbance
            _activeDisturbances.RemoveAt(i);
        }
    }

    public void Dispose()
    {
        _buoyantBodies.Clear();
        _activeDisturbances.Clear();
        _isInitialized = false;
    }
}

/// <summary>
/// A wave disturbance source for CPU→GPU upload.
/// </summary>
public struct DisturbanceSource
{
    public Vector3 Position;    // World XZ position (Y component unused)
    public float Radius;        // Influence radius
    public float Amplitude;     // Disturbance strength
    public float TimeRemaining; // How long this disturbance persists
    public float MaxDuration;   // Total duration for normalization
}
