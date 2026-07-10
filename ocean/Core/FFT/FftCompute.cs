using System;
using Godot;

namespace Ocean.Core.FFT;

/// <summary>
/// GPU-based 2D IFFT scheduler using Godot's RenderingDevice compute shaders.
///
/// Performs a 2D IFFT on the ocean spectrum to produce:
///   - Height field h(x,z)
///   - Horizontal displacements Dx(x,z), Dz(x,z)
///   - Jacobian for foam detection
///
/// Pipeline:
///   1. Spectrum Evolution (frequency domain time stepping)
///   2. IFFT Horizontal Pass (N × 1D IFFTs along x-axis)
///   3. IFFT Vertical Pass (N × 1D IFFTs along z-axis)
///   4. Displacement Map Packing
/// </summary>
public class FftCompute
{
    public int Resolution { get; private set; }
    public bool IsInitialized { get; private set; }

    private RenderingDevice _rd;
    private FftResources _resources;

    // Compute shader RIDs
    private Rid _spectrumInitShader;
    private Rid _spectrumEvolveShader;
    private Rid _fftHorizontalShader;
    private Rid _fftVerticalShader;
    private Rid _displacementPackShader;

    // Compute pipelines
    private Rid _spectrumInitPipeline;
    private Rid _spectrumEvolvePipeline;
    private Rid _fftHorizontalPipeline;
    private Rid _fftVerticalPipeline;
    private Rid _displacementPackPipeline;

    // Uniform sets
    private Rid _fftUniformSet;
    private Rid _spectrumUniformSet;

    // Uniform buffers
    private Rid _fftParamsBuffer;

    // Workgroup size
    private const int WorkgroupSize = 8; // 8×8 per workgroup

    public FftCompute(int resolution)
    {
        Resolution = resolution;
    }

    /// <summary>
    /// Initialize the FFT compute system with RenderingDevice and shaders.
    /// Call after RenderingDevice is available and shaders are loaded.
    /// </summary>
    public void Initialize(RenderingDevice rd, FftResources resources,
        RDShaderFile spectrumInitGlsl,
        RDShaderFile spectrumEvolveGlsl,
        RDShaderFile fftHorizontalGlsl,
        RDShaderFile fftVerticalGlsl,
        RDShaderFile displacementPackGlsl)
    {
        _rd = rd;
        _resources = resources;

        // Compile shaders
        _spectrumInitShader = CompileShader(spectrumInitGlsl);
        _spectrumEvolveShader = CompileShader(spectrumEvolveGlsl);
        _fftHorizontalShader = CompileShader(fftHorizontalGlsl);
        _fftVerticalShader = CompileShader(fftVerticalGlsl);
        _displacementPackShader = CompileShader(displacementPackGlsl);

        // Create compute pipelines
        _spectrumInitPipeline = _rd.ComputePipelineCreate(_spectrumInitShader);
        _spectrumEvolvePipeline = _rd.ComputePipelineCreate(_spectrumEvolveShader);
        _fftHorizontalPipeline = _rd.ComputePipelineCreate(_fftHorizontalShader);
        _fftVerticalPipeline = _rd.ComputePipelineCreate(_fftVerticalShader);
        _displacementPackPipeline = _rd.ComputePipelineCreate(_displacementPackShader);

        // Create uniform buffers
        CreateUniformBuffers();

        IsInitialized = true;
    }

    private Rid CompileShader(RDShaderFile shaderFile)
    {
        var bytecode = shaderFile.GetSpirV();
        var spirv = new RDShaderSPIRV();
        spirv.SetStageCompute(bytecode);
        return _rd.ShaderCreateFromSpirV(spirv);
    }

    private void CreateUniformBuffers()
    {
        // FFT parameters uniform buffer (uint N, float unused[3])
        var fftParams = new float[] { Resolution, 0f, 0f, 0f };
        var fftParamsBytes = new byte[16];
        Buffer.BlockCopy(fftParams, 0, fftParamsBytes, 0, 16);

        _fftParamsBuffer = _rd.StorageBufferCreate((uint)fftParamsBytes.Length, fftParamsBytes);
    }

    /// <summary>
    /// Execute the full GPU compute pipeline for one frame.
    ///
    /// Steps:
    ///   1. Evolve spectrum in time: H(k, t+dt)
    ///   2. IFFT horizontal pass
    ///   3. IFFT vertical pass
    ///   4. Pack displacement output
    /// </summary>
    public void ComputeFrame(RenderingDevice rd, float time, float deltaTime)
    {
        if (!IsInitialized)
            throw new InvalidOperationException("FftCompute not initialized.");

        long computeList = rd.ComputeListBegin();

        // Step 1: Spectrum time evolution
        rd.ComputeListBindComputePipeline(computeList, _spectrumEvolvePipeline);
        // Bind uniforms: time, spectrum input, spectrum output
        rd.ComputeListBindUniformSet(computeList, _spectrumUniformSet, 0);

        int groupCount = Resolution / WorkgroupSize;
        rd.ComputeListDispatch(computeList, (uint)groupCount, (uint)groupCount, 1);

        // Barrier before FFT
        rd.ComputeListAddBarrier(computeList);

        // Step 2: IFFT Horizontal pass
        rd.ComputeListBindComputePipeline(computeList, _fftHorizontalPipeline);
        rd.ComputeListBindUniformSet(computeList, _fftUniformSet, 0);
        rd.ComputeListDispatch(computeList, 1, (uint)Resolution, 1);

        // Barrier
        rd.ComputeListAddBarrier(computeList);

        // Step 3: IFFT Vertical pass
        rd.ComputeListBindComputePipeline(computeList, _fftVerticalPipeline);
        rd.ComputeListBindUniformSet(computeList, _fftUniformSet, 0);
        rd.ComputeListDispatch(computeList, 1, (uint)Resolution, 1);

        // Barrier
        rd.ComputeListAddBarrier(computeList);

        // Step 4: Pack displacement
        rd.ComputeListBindComputePipeline(computeList, _displacementPackPipeline);
        rd.ComputeListBindUniformSet(computeList, _spectrumUniformSet, 0);
        rd.ComputeListDispatch(computeList, (uint)groupCount, (uint)groupCount, 1);

        rd.ComputeListEnd();
    }

    /// <summary>
    /// One-time initialization pass: generate H0(k) on GPU from seed/parameters.
    /// </summary>
    public void InitializeSpectrum(RenderingDevice rd)
    {
        if (!IsInitialized) return;

        long computeList = rd.ComputeListBegin();

        rd.ComputeListBindComputePipeline(computeList, _spectrumInitPipeline);
        int groupCount = Resolution / WorkgroupSize;
        rd.ComputeListDispatch(computeList, (uint)groupCount, (uint)groupCount, 1);

        rd.ComputeListEnd();
    }

    /// <summary>
    /// Update time-dependent uniforms for the current frame.
    /// </summary>
    public void UpdateTimeUniforms(float time)
    {
        var timeData = new float[] { time, 0f, 0f, 0f };
        var timeBytes = new byte[16];
        Buffer.BlockCopy(timeData, 0, timeBytes, 0, 16);
        // Update time uniform buffer for spectrum evolution
    }

    public void Dispose()
    {
        if (_rd == null) return;

        FreeRid(_spectrumInitShader);
        FreeRid(_spectrumEvolveShader);
        FreeRid(_fftHorizontalShader);
        FreeRid(_fftVerticalShader);
        FreeRid(_displacementPackShader);
        FreeRid(_fftParamsBuffer);

        IsInitialized = false;
    }

    private void FreeRid(Rid rid)
    {
        if (rid.IsValid && _rd != null)
            _rd.FreeRid(rid);
    }
}
