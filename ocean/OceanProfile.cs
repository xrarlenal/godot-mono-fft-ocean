using Godot;

namespace Ocean;

/// <summary>
/// Serializable resource containing all ocean configuration.
/// Can be saved as a .tres file and shared across scenes.
/// </summary>
[GlobalClass]
public partial class OceanProfile : Resource
{
    // ===== Wave Parameters =====

    [Export(PropertyHint.Range, "0,50,0.1")]
    public float WindSpeed { get; set; } = 10.0f;

    [Export(PropertyHint.Range, "0,360,1")]
    public float WindDirectionDegrees { get; set; } = 0.0f;

    [Export(PropertyHint.Range, "100,1000000,100")]
    public float Fetch { get; set; } = 100000.0f;

    [Export(PropertyHint.Range, "0,5,0.01")]
    public float WaveAmplitude { get; set; } = 1.0f;

    [Export(PropertyHint.Range, "0,5,0.01")]
    public float Choppiness { get; set; } = 1.5f;

    [Export(PropertyHint.Range, "0.0001,0.1,0.0001")]
    public float SmallWaveSuppression { get; set; } = 0.001f;

    [Export]
    public float Gravity { get; set; } = 9.81f;

    /// <summary>Wind direction as a unit vector (computed from degrees).</summary>
    public Vector2 WindDirection
    {
        get
        {
            float rad = Mathf.DegToRad(WindDirectionDegrees);
            return new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
        }
    }

    // ===== FFT Parameters =====

    [Export]
    public int FftResolution { get; set; } = 512;

    [Export(PropertyHint.Range, "100,10000,100")]
    public float PatchSize { get; set; } = 1000.0f;

    [Export]
    public int Seed { get; set; } = 42;

    // ===== LOD Parameters =====

    [Export(PropertyHint.Range, "1,6,1")]
    public int LODRingCount { get; set; } = 4;

    [Export(PropertyHint.Range, "16,256,8")]
    public int LODRingResolution { get; set; } = 64;

    [Export(PropertyHint.Range, "50,500,10")]
    public float LODBaseSize { get; set; } = 100.0f;

    [Export(PropertyHint.Range, "0.5,4.0,0.1")]
    public float LODSizeMultiplier { get; set; } = 2.0f;

    // ===== Rendering Parameters =====

    [Export]
    public Color DeepWaterColor { get; set; } = new Color(0.0f, 0.05f, 0.15f, 1.0f);

    [Export]
    public Color ShallowWaterColor { get; set; } = new Color(0.0f, 0.45f, 0.35f, 1.0f);

    [Export(PropertyHint.Range, "0,200,1")]
    public float MaxWaterDepth { get; set; } = 50.0f;

    [Export(PropertyHint.Range, "0,2,0.01")]
    public float FoamIntensity { get; set; } = 1.0f;

    [Export(PropertyHint.Range, "0,1,0.01")]
    public float FoamCoverage { get; set; } = 0.3f;

    [Export(PropertyHint.Range, "0.01,10,0.01")]
    public float FoamPersistence { get; set; } = 2.0f;

    [Export(PropertyHint.Range, "0,2,0.01")]
    public float EdgeFoamDistance { get; set; } = 2.0f;

    [Export(PropertyHint.Range, "0,1,0.01")]
    public float SpecularIntensity { get; set; } = 0.5f;

    [Export(PropertyHint.Range, "0,1,0.01")]
    public float RoughnessMin { get; set; } = 0.05f;

    [Export(PropertyHint.Range, "0,1,0.01")]
    public float RoughnessMax { get; set; } = 0.4f;

    // ===== Physics Parameters =====

    [Export(PropertyHint.Range, "500,1100,1")]
    public float WaterDensity { get; set; } = 1025.0f;

    [Export(PropertyHint.Range, "10,500,10")]
    public int WaveSamplePointCount { get; set; } = 200;

    [Export]
    public bool UseGPUReadbackForPhysics { get; set; } = false;

    // ===== Time =====

    [Export(PropertyHint.Range, "0,10,0.1")]
    public float TimeScale { get; set; } = 1.0f;

    // ===== Computed Properties =====

    /// <summary>
    /// Create SpectrumParameters from this profile.
    /// </summary>
    public Core.Spectrum.SpectrumParameters ToSpectrumParameters()
    {
        return new Core.Spectrum.SpectrumParameters
        {
            WindSpeed = WindSpeed,
            WindDirection = WindDirection,
            Fetch = Fetch,
            WaveAmplitude = WaveAmplitude,
            Choppiness = Choppiness,
            SmallWaveSuppression = SmallWaveSuppression,
            Resolution = FftResolution,
            PatchSize = PatchSize,
            Gravity = Gravity,
            KMin = 0.0001f,
            Seed = Seed
        };
    }
}
