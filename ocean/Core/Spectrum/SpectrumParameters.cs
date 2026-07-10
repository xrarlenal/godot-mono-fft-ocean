using Godot;

namespace Ocean.Core.Spectrum;

/// <summary>
/// Parameters controlling the ocean wave spectrum.
/// </summary>
public struct SpectrumParameters
{
    /// <summary>Wind speed in m/s (typical: 2-20).</summary>
    public float WindSpeed;

    /// <summary>Wind direction as a unit vector in XZ plane.</summary>
    public Vector2 WindDirection;

    /// <summary>Fetch length in meters (use large value ~100km for open ocean).</summary>
    public float Fetch;

    /// <summary>Global wave amplitude scale.</summary>
    public float WaveAmplitude;

    /// <summary>Choppiness factor for horizontal displacement (0 = no choppiness, 1.5 = realistic).</summary>
    public float Choppiness;

    /// <summary>Suppression of very small waves (Phillips A parameter, typical 0.001-0.01).</summary>
    public float SmallWaveSuppression;

    /// <summary>FFT grid resolution (N×N). Must be power of 2.</summary>
    public int Resolution;

    /// <summary>Physical size of the ocean patch in meters.</summary>
    public float PatchSize;

    /// <summary>Gravity constant (m/s²).</summary>
    public float Gravity;

    /// <summary>Minimum wave vector magnitude to consider (avoids DC component issues).</summary>
    public float KMin;

    /// <summary>Seed for random number generation (same seed = same ocean).</summary>
    public int Seed;

    public static SpectrumParameters Default => new()
    {
        WindSpeed = 10.0f,
        WindDirection = new Vector2(1.0f, 0.0f),
        Fetch = 100000.0f,
        WaveAmplitude = 1.0f,
        Choppiness = 1.5f,
        SmallWaveSuppression = 0.001f,
        Resolution = 512,
        PatchSize = 1000.0f,
        Gravity = 9.81f,
        KMin = 0.0001f,
        Seed = 42
    };
}
