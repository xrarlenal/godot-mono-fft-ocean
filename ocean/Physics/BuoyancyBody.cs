using Godot;
using Godot.Collections;

namespace Ocean.Physics;

/// <summary>
/// Adds buoyancy and hydrodynamic forces to a RigidBody3D.
/// Attach as a child of any RigidBody3D that should float on the ocean.
///
/// Uses multiple sample points under the object to compute:
///   - Buoyancy (Archimedes' principle): F = ρ * g * V_submerged * up
///   - Drag: F = -drag * v_rel * depth
///   - Torque from uneven buoyancy distribution
///
/// Usage:
///   1. Add BuoyancyBody as a child of a RigidBody3D
///   2. Configure sample points in the inspector (local-space positions)
///   3. Ensure an Ocean node exists in the scene (auto-detected)
/// </summary>
public partial class BuoyancyBody : Node
{
    [Export(PropertyHint.Range, "0,5,0.01")]
    public float BuoyancyScale { get; set; } = 1.0f;

    [Export(PropertyHint.Range, "0,5,0.01")]
    public float DragCoefficient { get; set; } = 0.5f;

    [Export(PropertyHint.Range, "0,5,0.01")]
    public float AngularDragCoefficient { get; set; } = 0.3f;

    /// <summary>
    /// Sample points in local space of the RigidBody3D.
    /// These define where buoyancy forces are applied.
    /// For a boat, place points along the hull bottom.
    /// </summary>
    [Export]
    public Vector3[] SamplePoints { get; set; } = new[]
    {
        Vector3.Zero,
        new Vector3(1f, 0f, 1f),
        new Vector3(-1f, 0f, 1f),
        new Vector3(1f, 0f, -1f),
        new Vector3(-1f, 0f, -1f)
    };

    /// <summary>
    /// Area assigned to each sample point (for buoyancy volume calculation).
    /// Total object volume = SampleArea * SamplePoints.Length.
    /// </summary>
    [Export(PropertyHint.Range, "0.01,100,0.01")]
    public float SampleArea { get; set; } = 1.0f;

    [Export(PropertyHint.Range, "500,1100,1")]
    public float WaterDensity { get; set; } = 1025.0f;

    [Export]
    public float Gravity { get; set; } = 9.81f;

    [Export]
    public bool EnableDisturbance { get; set; } = false;

    [Export(PropertyHint.Range, "0,10,0.1")]
    public float DisturbanceRadius { get; set; } = 5.0f;

    [Export(PropertyHint.Range, "0,5,0.01")]
    public float DisturbanceAmplitude { get; set; } = 1.0f;

    private RigidBody3D _rigidBody;
    private Ocean _ocean;
    private bool _isSetup;

    public override void _Ready()
    {
        Setup();
    }

    private void Setup()
    {
        // Get parent RigidBody3D
        _rigidBody = GetParent<RigidBody3D>();
        if (_rigidBody == null)
        {
            GD.PrintErr("BuoyancyBody must be a child of a RigidBody3D!");
            return;
        }

        // Find Ocean node in the scene
        _ocean = FindOcean();
        if (_ocean == null)
        {
            GD.PrintErr("BuoyancyBody: No Ocean node found in scene!");
        }

        _isSetup = true;
    }

    private Ocean FindOcean()
    {
        // Search the scene tree for an Ocean node
        var root = GetTree().Root;
        return FindOceanRecursive(root);
    }

    private Ocean FindOceanRecursive(Node node)
    {
        if (node is Ocean ocean)
            return ocean;

        foreach (Node child in node.GetChildren())
        {
            var result = FindOceanRecursive(child);
            if (result != null) return result;
        }
        return null;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!_isSetup || _ocean == null || _rigidBody == null) return;
        if (!_rigidBody.Freeze)
        {
            ApplyBuoyancyForces((float)delta);
        }
    }

    private void ApplyBuoyancyForces(float delta)
    {
        var state = PhysicsServer3D.BodyGetDirectState(_rigidBody.GetRid());

        if (state == null || SamplePoints == null || SamplePoints.Length == 0)
            return;

        Vector3 totalForce = Vector3.Zero;
        Vector3 totalTorque = Vector3.Zero;
        var waveSampler = _ocean.PhysicsWorld?.Sampler;

        if (waveSampler == null) return;

        Transform3D bodyTransform = _rigidBody.GlobalTransform;
        Vector3 com = bodyTransform.Origin; // Center of mass

        for (int i = 0; i < SamplePoints.Length; i++)
        {
            // Transform sample point to world space
            Vector3 worldPoint = bodyTransform * SamplePoints[i];

            // Sample wave data at this point
            var sample = waveSampler.SampleAll(worldPoint);

            // Submersion depth: positive when underwater
            float waterHeight = sample.Height;
            float depth = waterHeight - worldPoint.Y;

            if (depth > 0)
            {
                // --- Buoyancy Force ---
                // Archimedes: F_buoy = ρ * g * V_submerged * up
                float submergedVolume = depth * SampleArea;
                Vector3 buoyancyForce = Vector3.Up * WaterDensity * Gravity *
                                        submergedVolume * BuoyancyScale;

                // --- Drag Force ---
                // F_drag = -drag * v_rel * depth
                Vector3 pointVelocity = _rigidBody.LinearVelocity +
                    _rigidBody.AngularVelocity.Cross(worldPoint - com);
                Vector3 waveVelocity = new Vector3(
                    sample.Displacement.X,
                    sample.VerticalVelocity,
                    sample.Displacement.Y
                );
                Vector3 relativeVelocity = pointVelocity - waveVelocity;
                Vector3 dragForce = -DragCoefficient * relativeVelocity * depth;

                // Apply forces at this point
                Vector3 pointForce = buoyancyForce + dragForce;
                state.ApplyForce(pointForce, worldPoint);
            }

            // --- Disturbance Source ---
            if (EnableDisturbance && depth > 0)
            {
                _ocean.AddDisturbance(
                    new Vector3(worldPoint.X, 0f, worldPoint.Z),
                    DisturbanceRadius,
                    DisturbanceAmplitude * depth
                );
            }
        }
    }

    /// <summary>
    /// Convenience method to auto-generate sample points in a grid pattern.
    /// </summary>
    public void GenerateGridSamplePoints(int gridSize, Vector3 size)
    {
        var points = new System.Collections.Generic.List<Vector3>();
        float stepX = size.X / (gridSize - 1);
        float stepZ = size.Z / (gridSize - 1);

        for (int z = 0; z < gridSize; z++)
        {
            for (int x = 0; x < gridSize; x++)
            {
                float px = -size.X / 2f + x * stepX;
                float pz = -size.Z / 2f + z * stepZ;
                points.Add(new Vector3(px, size.Y / 2f, pz));
            }
        }

        SamplePoints = points.ToArray();
        SampleArea = (size.X * size.Z) / points.Count;
    }
}
