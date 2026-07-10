using Godot;
using Ocean.Core.FFT;
using Ocean.Core.Spectrum;
using Ocean.Physics;
using Ocean.Rendering;
using Ocean.Rendering.ClipmapLOD;
using Ocean.Scene;

namespace Ocean;

/// <summary>
/// Main ocean system node.
/// This is the primary entry point for the FFT ocean simulation.
///
/// Place this node in your 3D scene to add a real-time FFT ocean with:
/// - GPU-accelerated FFT wave simulation
/// - Clipmap LOD for infinite ocean rendering
/// - CPU analytical wave sampling for physics
/// - Buoyancy/drag for floating objects
///
/// Usage:
///   1. Add Ocean node to scene
///   2. Assign an OceanProfile resource
///   3. Optionally add BuoyancyBody children to RigidBody3D objects
///   4. Camera is auto-detected for LOD tracking
/// </summary>
[GlobalClass]
public partial class Ocean : Node3D
{
    // ===== Exports =====

    [Export]
    public OceanProfile Profile { get; set; }

    [Export]
    public bool AutoInitialize { get; set; } = true;

    // ===== Subsystems =====

    public OceanRenderer Renderer { get; private set; }
    public OceanPhysicsWorld PhysicsWorld { get; private set; }
    public OceanCameraTracker CameraTracker { get; private set; }
    public OceanEnvironment Environment { get; private set; }

    // ===== State =====

    public bool IsInitialized { get; private set; }
    public RenderingDevice RenderingDevice { get; private set; }

    private float _physicsTime;

    // ===== Lifecycle =====

    public override void _Ready()
    {
        // Create child nodes
        CameraTracker = new OceanCameraTracker();
        AddChild(CameraTracker);

        Environment = new OceanEnvironment
        {
            Ocean = this,
            CameraTracker = CameraTracker
        };
        AddChild(Environment);

        if (AutoInitialize)
        {
            Initialize();
        }
    }

    public override void _Process(double delta)
    {
        if (!IsInitialized) return;

        // Update camera position for LOD
        CameraTracker._Process(delta);

        // Update rendering (FFT compute + LOD + materials)
        Renderer.Update(delta, CameraTracker.CameraPositionXZ);
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!IsInitialized) return;

        _physicsTime += (float)delta;
        PhysicsWorld.Update(_physicsTime);
    }

    public override void _ExitTree()
    {
        Dispose();
    }

    // ===== Initialization =====

    /// <summary>
    /// Initialize the ocean system. Call manually if AutoInitialize is false.
    /// </summary>
    public void Initialize()
    {
        if (IsInitialized) return;

        if (Profile == null)
        {
            GD.PrintErr("Ocean: No OceanProfile assigned! Creating default profile.");
            Profile = new OceanProfile();
        }

        // Get RenderingDevice
        RenderingDevice = RenderingServer.GetRenderingDevice();
        if (!RenderingDevice.IsValid)
        {
            GD.PrintErr("Ocean: Failed to get RenderingDevice! Make sure the project uses Forward+ or Mobile renderer.");
            return;
        }

        // Initialize renderer (FFT + LOD + materials)
        Renderer = new OceanRenderer();
        Renderer.Initialize(RenderingDevice, Profile, this);

        // Initialize physics world
        PhysicsWorld = new OceanPhysicsWorld();
        PhysicsWorld.Initialize(Renderer.Spectrum, Profile);

        IsInitialized = true;
        GD.Print($"Ocean initialized successfully: " +
                 $"{Profile.FftResolution}×{Profile.FftResolution} FFT, " +
                 $"{PhysicsWorld.Sampler.ComponentCount} wave components for physics");
    }

    // ===== Public API =====

    /// <summary>
    /// Get the wave height at a world position.
    /// Uses CPU analytical sampling - safe to call from any thread.
    /// </summary>
    public float GetWaveHeight(Vector3 worldPosition)
    {
        if (!IsInitialized) return 0f;
        return PhysicsWorld.GetHeight(worldPosition);
    }

    /// <summary>
    /// Get the wave surface normal at a world position.
    /// </summary>
    public Vector3 GetWaveNormal(Vector3 worldPosition)
    {
        if (!IsInitialized) return Vector3.Up;
        return PhysicsWorld.GetNormal(worldPosition);
    }

    /// <summary>
    /// Get all wave data (height, normal, displacement, velocity) at a point.
    /// </summary>
    public WaveSampleResult GetWaveData(Vector3 worldPosition)
    {
        if (!IsInitialized)
            return new WaveSampleResult { Normal = Vector3.Up };
        return PhysicsWorld.SampleAll(worldPosition);
    }

    /// <summary>
    /// Register a BuoyancyBody to receive wave forces.
    /// Called automatically by BuoyancyBody._Ready().
    /// </summary>
    public void RegisterBuoyancyBody(BuoyancyBody body)
    {
        PhysicsWorld?.RegisterBuoyancyBody(body);
    }

    /// <summary>
    /// Unregister a BuoyancyBody.
    /// </summary>
    public void UnregisterBuoyancyBody(BuoyancyBody body)
    {
        PhysicsWorld?.UnregisterBuoyancyBody(body);
    }

    /// <summary>
    /// Add a local wave disturbance (e.g., from object-water interaction).
    /// </summary>
    public void AddDisturbance(Vector3 position, float radius, float amplitude)
    {
        PhysicsWorld?.AddDisturbance(position, radius, amplitude);
    }

    /// <summary>
    /// Get the ocean surface Y coordinate at a world XZ position.
    /// Convenience wrapper around GetWaveHeight.
    /// </summary>
    public float GetSurfaceY(float worldX, float worldZ)
    {
        return GetWaveHeight(new Vector3(worldX, 0f, worldZ));
    }

    // ===== Cleanup =====

    public void Dispose()
    {
        Renderer?.Dispose();
        PhysicsWorld?.Dispose();
        IsInitialized = false;
        GD.Print("Ocean disposed.");
    }
}
