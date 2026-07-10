using Godot;
using Godot.Collections;

namespace Ocean.Core.FFT;

/// <summary>
/// Manages all GPU resources needed for FFT-based ocean simulation.
///
/// Resources:
///   - ButterflyTexture: Precomputed twiddle factors for FFT stages
///   - SpectrumBuffer: Two RGBA16F textures in ping-pong configuration storing H(k,t)
///   - DisplacementRT: RGBA16F texture storing (height, Dx, Dz, Jacobian)
///   - TempBuffer: RGBA16F texture for intermediate FFT results
///   - Samplers: Point/Linear clamp samplers for compute and rendering
/// </summary>
public class FftResources
{
    public int Resolution { get; private set; }

    // GPU resources
    public Rid ButterflyTexture { get; private set; }
    public Rid ButterflyTextureView { get; private set; }

    // Ping-pong spectrum buffers
    public Rid SpectrumBufferA { get; private set; }
    public Rid SpectrumBufferB { get; private set; }
    public Rid SpectrumBufferViewA { get; private set; }
    public Rid SpectrumBufferViewB { get; private set; }

    // Displacement output
    public Rid DisplacementRT { get; private set; }
    public Rid DisplacementRTView { get; private set; }

    // Temporary buffer for FFT passes
    public Rid TempBuffer { get; private set; }
    public Rid TempBufferView { get; private set; }

    // Samplers
    public Rid PointClampSampler { get; private set; }
    public Rid LinearRepeatSampler { get; private set; }

    private RenderingDevice _rd;
    private bool _isInitialized;

    // Track which spectrum buffer is the "current" (most recent) output
    private bool _pingPongState; // false = A is current, true = B is current

    public FftResources(int resolution)
    {
        Resolution = resolution;
    }

    /// <summary>
    /// Initialize all GPU resources. Must be called after RenderingDevice is available.
    /// </summary>
    public void Initialize(RenderingDevice rd)
    {
        _rd = rd;
        _pingPongState = false;

        CreateSamplers();
        CreateBuffers();
        _isInitialized = true;
    }

    private void CreateSamplers()
    {
        // Point clamp sampler for compute shader access (exact texel fetching)
        var pointSamplerState = new RDSamplerState
        {
            MagFilter = RenderingDevice.SamplerFilter.Nearest,
            MinFilter = RenderingDevice.SamplerFilter.Nearest,
            MipFilter = RenderingDevice.SamplerFilter.Nearest,
            RepeatU = RenderingDevice.SamplerRepeatMode.Repeat,
            RepeatV = RenderingDevice.SamplerRepeatMode.Repeat,
            RepeatW = RenderingDevice.SamplerRepeatMode.Repeat,
            MaxLod = 0
        };
        PointClampSampler = _rd.SamplerCreate(pointSamplerState);

        // Linear repeat sampler for displacement map sampling in vertex shader
        var linearSamplerState = new RDSamplerState
        {
            MagFilter = RenderingDevice.SamplerFilter.Linear,
            MinFilter = RenderingDevice.SamplerFilter.Linear,
            MipFilter = RenderingDevice.SamplerFilter.Linear,
            RepeatU = RenderingDevice.SamplerRepeatMode.Repeat,
            RepeatV = RenderingDevice.SamplerRepeatMode.Repeat,
            RepeatW = RenderingDevice.SamplerRepeatMode.Repeat,
            MaxLod = 0
        };
        LinearRepeatSampler = _rd.SamplerCreate(linearSamplerState);
    }

    private void CreateBuffers()
    {
        int N = Resolution;
        var format = RenderingDevice.DataFormat.R16G16B16A16Sfloat;

        // --- Create RGBA texture for each buffer ---
        var textureFormat = new RDTextureFormat
        {
            Format = format,
            Width = (uint)N,
            Height = (uint)N,
            Depth = 1,
            ArrayLayers = 1,
            Mipmaps = 1,
            TextureType = RenderingDevice.TextureType.Type2D,
            UsageBits = (uint)(
                RenderingDevice.TextureUsageBits.StorageBit |
                RenderingDevice.TextureUsageBits.CanUpdateBit |
                RenderingDevice.TextureUsageBits.CanCopyFromBit |
                RenderingDevice.TextureUsageBits.SamplingBit
            )
        };

        // Spectrum ping-pong buffers
        SpectrumBufferA = _rd.TextureCreate(textureFormat, new RDTextureView());
        SpectrumBufferB = _rd.TextureCreate(textureFormat, new RDTextureView());

        // Create texture views for compute shader access
        var texView = new RDTextureView
        {
            FormatOverride = format
        };
        SpectrumBufferViewA = _rd.TextureCreateView(SpectrumBufferA, texView);
        SpectrumBufferViewB = _rd.TextureCreateView(SpectrumBufferB, texView);

        // Displacement output
        DisplacementRT = _rd.TextureCreate(textureFormat, new RDTextureView());
        DisplacementRTView = _rd.TextureCreateView(DisplacementRT, texView);

        // Temp buffer for horizontal FFT pass
        TempBuffer = _rd.TextureCreate(textureFormat, new RDTextureView());
        TempBufferView = _rd.TextureCreateView(TempBuffer, texView);
    }

    /// <summary>
    /// Upload spectrum data (H0) to the GPU spectrum buffer.
    /// </summary>
    public void UploadSpectrumData(Vector4[] data)
    {
        int N = Resolution;
        int rowSize = N * 16; // 4 floats × 4 bytes = 16 bytes per pixel (RGBA32F or RGBA16F)
        // Actually R16G16B16A16 = 8 bytes per pixel
        int bytesPerPixel = 8;
        int totalBytes = N * N * bytesPerPixel;

        // Convert Vector4[] to byte[] with half-precision
        var byteData = new byte[totalBytes];
        for (int i = 0; i < data.Length; i++)
        {
            int offset = i * bytesPerPixel;
            ushort r16 = FloatToHalf(data[i].X);
            ushort g16 = FloatToHalf(data[i].Y);
            ushort b16 = FloatToHalf(data[i].Z);
            ushort a16 = FloatToHalf(data[i].W);

            byteData[offset + 0] = (byte)(r16 & 0xFF);
            byteData[offset + 1] = (byte)(r16 >> 8);
            byteData[offset + 2] = (byte)(g16 & 0xFF);
            byteData[offset + 3] = (byte)(g16 >> 8);
            byteData[offset + 4] = (byte)(b16 & 0xFF);
            byteData[offset + 5] = (byte)(b16 >> 8);
            byteData[offset + 6] = (byte)(a16 & 0xFF);
            byteData[offset + 7] = (byte)(a16 >> 8);
        }

        _rd.TextureUpdate(SpectrumBufferA, 0, byteData);
        _pingPongState = false; // A is current
    }

    /// <summary>
    /// Get the currently active spectrum buffer view (the one with latest data).
    /// </summary>
    public Rid GetCurrentSpectrumView()
    {
        return _pingPongState ? SpectrumBufferViewB : SpectrumBufferViewA;
    }

    /// <summary>
    /// Get the target spectrum buffer view (where next computation writes).
    /// </summary>
    public Rid GetTargetSpectrumView()
    {
        return _pingPongState ? SpectrumBufferViewA : SpectrumBufferViewB;
    }

    /// <summary>
    /// Swap ping-pong buffers after a compute pass writes to the target.
    /// </summary>
    public void SwapSpectrumBuffers()
    {
        _pingPongState = !_pingPongState;
    }

    /// <summary>
    /// Dispose all GPU resources.
    /// </summary>
    public void Dispose()
    {
        if (_rd == null) return;

        FreeRid(ButterflyTexture);
        FreeRid(ButterflyTextureView);
        FreeRid(SpectrumBufferA);
        FreeRid(SpectrumBufferB);
        FreeRid(SpectrumBufferViewA);
        FreeRid(SpectrumBufferViewB);
        FreeRid(DisplacementRT);
        FreeRid(DisplacementRTView);
        FreeRid(TempBuffer);
        FreeRid(TempBufferView);
        FreeRid(PointClampSampler);
        FreeRid(LinearRepeatSampler);

        _isInitialized = false;
    }

    private void FreeRid(Rid rid)
    {
        if (rid.IsValid)
            _rd.FreeRid(rid);
    }

    private static ushort FloatToHalf(float value)
    {
        uint f = System.BitConverter.ToUInt32(System.BitConverter.GetBytes(value), 0);
        uint sign = (f >> 16) & 0x8000;
        int exp = (int)((f >> 23) & 0xFF) - 127 + 15;
        uint mantissa = (f >> 13) & 0x3FF;

        if (exp <= 0) return (ushort)(sign);
        if (exp >= 31) return (ushort)(sign | 0x7C00);
        return (ushort)(sign | ((uint)exp << 10) | mantissa);
    }
}
