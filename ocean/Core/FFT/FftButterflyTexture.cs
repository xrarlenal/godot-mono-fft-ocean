using System;
using Godot;

namespace Ocean.Core.FFT;

/// <summary>
/// Precomputes the butterfly texture required for GPU-based FFT/IFFT.
///
/// The butterfly texture stores precomputed twiddle factors for each stage of the FFT.
/// For an N-point FFT, we need log2(N) stages, each with N/2 butterfly operations.
///
/// Texture layout:
///   Width = N (number of FFT points)
///   Height = log2(N) (number of stages)
///   Format: R32G32_Float (real and imaginary parts of the twiddle factor)
///
/// For stage s (0 = first stage, processing 2-point FFTs):
///   Butterfly index j in [0, N/2):
///     Twiddle factor W = exp(-2πi * (j mod 2^s) / 2^(s+1))
///
/// For IFFT, we use the conjugate twiddle factor.
/// </summary>
public class FftButterflyTexture
{
    public int Resolution { get; private set; }
    public int Stages { get; private set; }

    /// <summary>Butterfly data: [stage * resolution + index] = (real, imag) twiddle factor.</summary>
    private Vector2[] _data;

    public FftButterflyTexture(int resolution)
    {
        if (!IsPowerOfTwo(resolution))
            throw new ArgumentException($"FFT resolution must be a power of 2, got {resolution}");

        Resolution = resolution;
        Stages = (int)MathF.Log2(resolution);
        _data = new Vector2[Stages * resolution];
    }

    /// <summary>
    /// Precompute all butterfly twiddle factors.
    /// Call once during initialization.
    /// </summary>
    public void Generate(bool inverse = true)
    {
        int N = Resolution;
        float sign = inverse ? 1.0f : -1.0f; // +1 for IFFT, -1 for FFT

        for (int stage = 0; stage < Stages; stage++)
        {
            int stageSize = 1 << (stage + 1); // 2, 4, 8, ..., N
            int halfStage = stageSize / 2;

            for (int i = 0; i < N; i++)
            {
                int butterflyIndex = i % halfStage;
                int blockIndex = i / halfStage;
                int j = blockIndex * halfStage + butterflyIndex;

                // Twiddle factor for this butterfly:
                // W = exp(sign * 2πi * butterflyIndex / stageSize)
                float angle = sign * 2.0f * MathF.PI * butterflyIndex / stageSize;
                float real = MathF.Cos(angle);
                float imag = MathF.Sin(angle);

                _data[stage * N + i] = new Vector2(real, imag);
            }
        }
    }

    /// <summary>
    /// Get the raw butterfly data for GPU upload.
    /// Layout: Vector2[Stages * Resolution] where each Vector2 is (cos, sin) of twiddle factor.
    /// </summary>
    public Vector2[] GetData()
    {
        return _data;
    }

    /// <summary>
    /// Create a Godot Image from the butterfly data for upload as a texture.
    /// Format: RG32F (R32G32Float), width=Resolution, height=Stages.
    /// </summary>
    public Image CreateImage()
    {
        int N = Resolution;
        int S = Stages;

        // Use RGBA half float (64 bits per pixel) to store (real, imag, 0, 0)
        var imageData = new byte[N * S * 8]; // 8 bytes per pixel (R16G16B16A16)

        for (int stage = 0; stage < S; stage++)
        {
            for (int x = 0; x < N; x++)
            {
                Vector2 val = _data[stage * N + x];
                int pixelIdx = (stage * N + x) * 8;

                // Convert float32 → float16 for GPU texture
                ushort r16 = FloatToHalf(val.X);
                ushort g16 = FloatToHalf(val.Y);
                ushort b16 = 0; // unused
                ushort a16 = FloatToHalf(1.0f);

                imageData[pixelIdx + 0] = (byte)(r16 & 0xFF);
                imageData[pixelIdx + 1] = (byte)(r16 >> 8);
                imageData[pixelIdx + 2] = (byte)(g16 & 0xFF);
                imageData[pixelIdx + 3] = (byte)(g16 >> 8);
                imageData[pixelIdx + 4] = (byte)(b16 & 0xFF);
                imageData[pixelIdx + 5] = (byte)(b16 >> 8);
                imageData[pixelIdx + 6] = (byte)(a16 & 0xFF);
                imageData[pixelIdx + 7] = (byte)(a16 >> 8);
            }
        }

        return Image.CreateFromData(N, S, false, Image.Format.RgbaHalf, imageData);
    }

    /// <summary>
    /// Convert a 32-bit float to 16-bit half float (IEEE 754).
    /// </summary>
    private static ushort FloatToHalf(float value)
    {
        uint f = BitConverter.ToUInt32(BitConverter.GetBytes(value), 0);
        uint sign = (f >> 16) & 0x8000;
        int exp = (int)((f >> 23) & 0xFF) - 127 + 15;
        uint mantissa = (f >> 13) & 0x3FF;

        if (exp <= 0)
            return (ushort)(sign);
        if (exp >= 31)
            return (ushort)(sign | 0x7C00);

        return (ushort)(sign | ((uint)exp << 10) | mantissa);
    }

    private static bool IsPowerOfTwo(int x)
    {
        return x > 0 && (x & (x - 1)) == 0;
    }
}
