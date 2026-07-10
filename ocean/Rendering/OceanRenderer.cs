using Godot;
using Ocean.Core.FFT;
using Ocean.Core.Spectrum;
using Ocean.Rendering.ClipmapLOD;

namespace Ocean.Rendering;

/// <summary>
/// Coordinates ocean rendering: manages the compute shader pipeline,
/// clipmap LOD system, and material updates.
///
/// This is the bridge between simulation (FFT) and visual output (meshes + materials).
/// </summary>
public class OceanRenderer
{
    public FftCompute FftCompute { get; private set; }
    public FftResources FftResources { get; private set; }
    public OceanSpectrum Spectrum { get; private set; }
    public SpectrumEvolver Evolver { get; private set; }
    public ClipmapLOD ClipmapLOD { get; private set; }
    public OceanMaterial OceanMaterial { get; private set; }

    private OceanProfile _profile;
    private RenderingDevice _rd;
    private bool _isInitialized;

    // Shader files (loaded from res://)
    private RDShaderFile _spectrumInitShader;
    private RDShaderFile _spectrumEvolveShader;
    private RDShaderFile _fftHorizontalShader;
    private RDShaderFile _fftVerticalShader;
    private RDShaderFile _displacementPackShader;

    public OceanRenderer()
    {
    }

    /// <summary>
    /// Initialize the rendering system.
    /// </summary>
    public void Initialize(RenderingDevice rd, OceanProfile profile, Node parentNode)
    {
        _rd = rd;
        _profile = profile;

        // Create FFT resources
        FftResources = new FftResources(profile.FftResolution);
        FftResources.Initialize(rd);

        // Create spectrum
        var spectrumParams = profile.ToSpectrumParameters();
        Spectrum = new OceanSpectrum(spectrumParams);
        Spectrum.Initialize();

        // Upload spectrum to GPU
        var spectrumData = Spectrum.GetSpectrumData();
        FftResources.UploadSpectrumData(spectrumData);

        // Create butterfly texture and upload
        var butterfly = new FftButterflyTexture(profile.FftResolution);
        butterfly.Generate(inverse: true); // IFFT
        var butterflyImage = butterfly.CreateImage();
        // Upload butterfly texture to GPU
        // FftResources would have a method for this

        // Initialize time evolver
        Evolver = new SpectrumEvolver
        {
            TimeScale = profile.TimeScale
        };

        // Create ocean material
        OceanMaterial = new OceanMaterial();
        OceanMaterial.Create();

        // Create clipmap LOD
        var lodConfig = new ClipmapConfig
        {
            RingCount = profile.LODRingCount,
            RingResolution = profile.LODRingResolution,
            BaseSize = profile.LODBaseSize,
            SizeMultiplier = profile.LODSizeMultiplier
        };
        ClipmapLOD = new ClipmapLOD(lodConfig);

        if (OceanMaterial.Material != null)
        {
            ClipmapLOD.Initialize(parentNode, OceanMaterial.Material);
        }

        _isInitialized = true;
        GD.Print($"OceanRenderer initialized: {profile.FftResolution}×{profile.FftResolution} FFT, " +
                 $"{profile.LODRingCount} LOD rings");
    }

    /// <summary>
    /// Per-frame update: evolve spectrum, run FFT, update materials and LOD.
    /// </summary>
    public void Update(double delta, Vector3 cameraPosition)
    {
        if (!_isInitialized) return;

        // Advance simulation time
        Evolver.Update(delta);
        float time = Evolver.GetSpectrumTime();

        // TODO: Dispatch compute shader pipeline
        // 1. Spectrum evolution
        // 2. IFFT horizontal
        // 3. IFFT vertical
        // 4. Displacement packing

        // Update clipmap rings
        ClipmapLOD.Update(cameraPosition);

        // Update material uniforms per ring
        for (int i = 0; i < ClipmapLOD.RingCount; i++)
        {
            ClipmapLOD.ApplyMaterialParams(OceanMaterial, i);
        }
    }

    /// <summary>
    /// Get wave height at a world position (CPU analytical path).
    /// </summary>
    public float GetWaveHeight(Vector3 worldPosition)
    {
        // TODO: Use WaveSampler
        return 0f;
    }

    /// <summary>
    /// Clean up all GPU resources.
    /// </summary>
    public void Dispose()
    {
        ClipmapLOD?.Dispose();
        OceanMaterial?.Dispose();
        FftResources?.Dispose();
        _isInitialized = false;
    }
}
