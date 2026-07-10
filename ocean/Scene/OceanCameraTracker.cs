using Godot;

namespace Ocean.Scene;

/// <summary>
/// Tracks the active camera and provides its world position for the ocean LOD system.
/// Attach to the Ocean node and it will auto-detect the current Camera3D.
/// </summary>
public partial class OceanCameraTracker : Node
{
    /// <summary>The currently tracked camera.</summary>
    public Camera3D ActiveCamera { get; private set; }

    /// <summary>World position of the active camera (XZ only, Y=0 for ocean surface).</summary>
    public Vector3 CameraPositionXZ
    {
        get
        {
            if (ActiveCamera == null) return Vector3.Zero;
            var pos = ActiveCamera.GlobalPosition;
            return new Vector3(pos.X, 0f, pos.Z);
        }
    }

    /// <summary>Full world position of the active camera.</summary>
    public Vector3 CameraPosition
    {
        get
        {
            if (ActiveCamera == null) return Vector3.Zero;
            return ActiveCamera.GlobalPosition;
        }
    }

    /// <summary>Whether the camera is underwater (below y=0).</summary>
    public bool IsUnderwater
    {
        get
        {
            if (ActiveCamera == null) return false;
            return ActiveCamera.GlobalPosition.Y < 0f;
        }
    }

    /// <summary>Camera depth below surface (positive = underwater).</summary>
    public float DepthBelowSurface
    {
        get
        {
            if (ActiveCamera == null) return 0f;
            return -ActiveCamera.GlobalPosition.Y;
        }
    }

    private bool _autoDetect = true;

    /// <summary>If true, auto-detects camera from scene. Set false to manually assign.</summary>
    [Export]
    public bool AutoDetectCamera
    {
        get => _autoDetect;
        set => _autoDetect = value;
    }

    /// <summary>Manually assigned camera (only used if AutoDetectCamera is false).</summary>
    [Export]
    public Camera3D ManualCamera { get; set; }

    public override void _Ready()
    {
        if (!AutoDetectCamera && ManualCamera != null)
        {
            ActiveCamera = ManualCamera;
        }
    }

    public override void _Process(double delta)
    {
        if (AutoDetectCamera)
        {
            // Auto-detect: find the active camera from the viewport
            var viewport = GetViewport();
            if (viewport != null)
            {
                ActiveCamera = viewport.GetCamera3D();
            }
        }
    }

    /// <summary>
    /// Get the ocean surface height at the camera's XZ position.
    /// Useful for buoyancy and underwater effects.
    /// </summary>
    public float GetCameraWaveHeight(Ocean ocean)
    {
        if (ActiveCamera == null || ocean == null) return 0f;
        return ocean.GetWaveHeight(CameraPosition);
    }
}
