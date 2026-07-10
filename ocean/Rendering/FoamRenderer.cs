using Godot;

namespace Ocean.Rendering;

/// <summary>
/// Manages foam/whitecap rendering for the ocean.
///
/// Foam is computed from the displacement map's Jacobian channel:
/// - Jacobian < 0 means the wave surface folds over (breaking wave)
/// - Temporal blending creates realistic foam appearance and dissipation
///
/// This class handles the foam compute shader dispatch and
/// provides the foam texture for the ocean fragment shader.
/// </summary>
public class FoamRenderer
{
    public Rid FoamTexture { get; private set; }
    public Rid FoamTextureView { get; private set; }
    public Rid PrevFoamTexture { get; private set; }
    public Rid PrevFoamTextureView { get; private set; }

    private RenderingDevice _rd;
    private Rid _foamComputeShader;
    private Rid _foamComputePipeline;
    private Rid _foamUniformSet;
    private int _resolution;
    private bool _isInitialized;

    // Foam parameters
    private float _foamIntensity = 1.0f;
    private float _foamThreshold = 0.3f;
    private float _temporalBlend = 0.9f;
    private float _foamPersistence = 2.0f;
    private float _deltaTime = 0.016f;

    public FoamRenderer(int resolution)
    {
        _resolution = resolution;
    }

    /// <summary>
    /// Initialize foam rendering resources.
    /// </summary>
    public void Initialize(RenderingDevice rd, RDShaderFile foamShader)
    {
        _rd = rd;

        // Compile foam compute shader
        var bytecode = foamShader.GetSpirV();
        var spirv = new RDShaderSPIRV();
        spirv.SetStageCompute(bytecode);
        _foamComputeShader = rd.ShaderCreateFromSpirV(spirv);
        _foamComputePipeline = rd.ComputePipelineCreate(_foamComputeShader);

        // Create foam textures (ping-pong for temporal blending)
        var texFormat = new RDTextureFormat
        {
            Format = RenderingDevice.DataFormat.R32Sfloat,
            Width = (uint)_resolution,
            Height = (uint)_resolution,
            Depth = 1,
            ArrayLayers = 1,
            Mipmaps = 1,
            TextureType = RenderingDevice.TextureType.Type2D,
            UsageBits = (uint)(
                RenderingDevice.TextureUsageBits.StorageBit |
                RenderingDevice.TextureUsageBits.CanUpdateBit |
                RenderingDevice.TextureUsageBits.SamplingBit
            )
        };

        FoamTexture = rd.TextureCreate(texFormat, new RDTextureView());
        PrevFoamTexture = rd.TextureCreate(texFormat, new RDTextureView());

        var texView = new RDTextureView
        {
            FormatOverride = RenderingDevice.DataFormat.R32Sfloat
        };
        FoamTextureView = rd.TextureCreateView(FoamTexture, texView);
        PrevFoamTextureView = rd.TextureCreateView(PrevFoamTexture, texView);

        // Create uniform buffer
        var foamParams = new float[]
        {
            _resolution,
            _foamIntensity,
            _foamThreshold,
            _temporalBlend,
            _foamPersistence,
            _deltaTime,
            0f, 0f
        };
        var foamParamsBytes = new byte[foamParams.Length * 4];
        System.Buffer.BlockCopy(foamParams, 0, foamParamsBytes, 0, foamParamsBytes.Length);
        var foamParamsBuffer = rd.StorageBufferCreate((uint)foamParamsBytes.Length, foamParamsBytes);

        _isInitialized = true;
    }

    /// <summary>
    /// Compute foam for the current frame.
    /// Should be called after displacement map is updated.
    /// </summary>
    public void ComputeFoam(RenderingDevice rd, Rid displacementMapView, float deltaTime)
    {
        if (!_isInitialized) return;

        _deltaTime = deltaTime;

        long computeList = rd.ComputeListBegin();

        rd.ComputeListBindComputePipeline(computeList, _foamComputePipeline);
        rd.ComputeListBindUniformSet(computeList, _foamUniformSet, 0);

        int groupCount = _resolution / 8;
        rd.ComputeListDispatch(computeList, (uint)groupCount, (uint)groupCount, 1);

        rd.ComputeListEnd();

        // Swap ping-pong
        (FoamTexture, PrevFoamTexture) = (PrevFoamTexture, FoamTexture);
        (FoamTextureView, PrevFoamTextureView) = (PrevFoamTextureView, FoamTextureView);
    }

    /// <summary>
    /// Update foam parameters.
    /// </summary>
    public void UpdateParameters(float foamIntensity, float foamThreshold,
        float temporalBlend, float foamPersistence)
    {
        _foamIntensity = foamIntensity;
        _foamThreshold = foamThreshold;
        _temporalBlend = temporalBlend;
        _foamPersistence = foamPersistence;
    }

    public void Dispose()
    {
        if (_rd == null) return;

        if (FoamTexture.IsValid) _rd.FreeRid(FoamTexture);
        if (PrevFoamTexture.IsValid) _rd.FreeRid(PrevFoamTexture);
        if (_foamComputeShader.IsValid) _rd.FreeRid(_foamComputeShader);

        _isInitialized = false;
    }
}
