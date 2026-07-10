using System;
using System.Numerics;
using Godot;
using Ocean.Core.Math;

namespace Ocean.Core.Spectrum;

/// <summary>
/// Manages the Phillips ocean wave spectrum.
/// Generates the initial frequency-domain representation H0(k) of the ocean surface
/// using the Phillips spectrum and Gaussian random numbers.
///
/// The spectrum is stored as a pair of complex numbers per grid cell:
///   H0(k)  and  H0*(-k) (complex conjugate for the mirrored half)
///
/// These are packed into Vector4 arrays for GPU upload as RGBA16F textures
/// (4 channels per texel = 2 complex numbers per texel).
/// </summary>
public class OceanSpectrum
{
    public SpectrumParameters Parameters { get; private set; }
    public int Resolution { get; private set; }

    /// <summary>Stores H0(k) values: RG = conj(H0(-k)), BA = H0(k).</summary>
    private Vector4[] _spectrumData;

    /// <summary>Wave vectors k for each grid cell.</summary>
    private Vector2[] _waveVectors;

    /// <summary>Angular frequencies ω(k) for each grid cell.</summary>
    private float[] _angularFrequencies;

    private System.Random _rng;
    private bool _isInitialized;

    public OceanSpectrum(SpectrumParameters parameters)
    {
        Parameters = parameters;
        Resolution = parameters.Resolution;
    }

    /// <summary>
    /// Generate the initial spectrum H0(k) on CPU.
    /// This data can be uploaded to GPU for time evolution.
    /// </summary>
    public void Initialize()
    {
        int N = Resolution;
        _spectrumData = new Vector4[N * N];
        _waveVectors = new Vector2[N * N];
        _angularFrequencies = new float[N * N];
        _rng = new System.Random(Parameters.Seed);

        float patchSize = Parameters.PatchSize;
        float halfN = N / 2.0f;
        Vector2 windDir = Parameters.WindDirection;

        for (int y = 0; y < N; y++)
        {
            for (int x = 0; x < N; x++)
            {
                int idx = y * N + x;

                // Compute wave vector k in frequency space
                // k = 2π * (nx, nz) / L  where nx, nz range from -N/2 to N/2-1
                float nx = (x < halfN) ? x : x - N;
                float nz = (y < halfN) ? y : y - N;

                float kx = 2.0f * MathF.PI * nx / patchSize;
                float kz = 2.0f * MathF.PI * nz / patchSize;
                var k = new Vector2(kx, kz);
                _waveVectors[idx] = k;
                _angularFrequencies[idx] = WaveMath.AngularFrequency(k);

                // Generate H0(k) using Phillips spectrum
                float sqrtPhillips = MathF.Sqrt(
                    WaveMath.PhillipsSpectrum(
                        k, windDir,
                        Parameters.WindSpeed,
                        Parameters.WaveAmplitude,
                        Parameters.SmallWaveSuppression
                    ) * 0.5f  // Divide by 2 because we split energy between H0(k) and H0*(-k)
                );

                // Generate Gaussian random complex numbers
                Complex gaussR = ComplexMath.RandomGaussian(_rng);
                Complex gaussI = ComplexMath.RandomGaussian(_rng);

                // H0(k) = (ε_r + i*ε_i) * sqrt(Phillips(k) / 2)
                Complex h0k = (gaussR + new Complex(0, 1) * gaussI) * sqrtPhillips;

                // For the conjugate half: H0*(-k) corresponds to the opposite grid cell
                // We compute and pack both H0(k) and H0*(-k) for efficient GPU access
                int mirrorX = (N - x) % N;
                int mirrorY = (N - y) % N;
                int mirrorIdx = mirrorY * N + mirrorX;

                Vector2 kMirror = _waveVectors[mirrorIdx];
                float sqrtPhillipsMirror = MathF.Sqrt(
                    WaveMath.PhillipsSpectrum(
                        kMirror, windDir,
                        Parameters.WindSpeed,
                        Parameters.WaveAmplitude,
                        Parameters.SmallWaveSuppression
                    ) * 0.5f
                );

                Complex gaussRMirror = ComplexMath.RandomGaussian(_rng);
                Complex gaussIMirror = ComplexMath.RandomGaussian(_rng);
                Complex h0NegK = (gaussRMirror + new Complex(0, 1) * gaussIMirror) * sqrtPhillipsMirror;

                // Pack into RGBA: R,G = conj(H0(-k)), B,A = H0(k)
                Complex conjH0NegK = Complex.Conjugate(h0NegK);
                _spectrumData[idx] = new Vector4(
                    (float)conjH0NegK.Real,
                    (float)conjH0NegK.Imaginary,
                    (float)h0k.Real,
                    (float)h0k.Imaginary
                );
            }
        }

        _isInitialized = true;
    }

    /// <summary>
    /// Get the spectrum data ready for GPU upload.
    /// Returns Array of Vector4 (RGBA float32 per texel, 2 complex numbers packed).
    /// </summary>
    public Vector4[] GetSpectrumData()
    {
        if (!_isInitialized)
            throw new InvalidOperationException("OceanSpectrum not initialized. Call Initialize() first.");
        return _spectrumData;
    }

    /// <summary>
    /// Get wave vectors for debugging or CPU-side analysis.
    /// </summary>
    public Vector2[] GetWaveVectors()
    {
        return _waveVectors;
    }

    /// <summary>
    /// Get angular frequencies ω(k) for all grid cells.
    /// </summary>
    public float[] GetAngularFrequencies()
    {
        return _angularFrequencies;
    }

    /// <summary>
    /// Extract the top N largest-amplitude wave components for CPU-side physics sampling.
    /// Returns sorted by amplitude descending.
    /// </summary>
    public WaveComponent[] ExtractTopComponents(int count)
    {
        if (!_isInitialized)
            throw new InvalidOperationException("OceanSpectrum not initialized.");

        int N = Resolution;
        var components = new WaveComponent[N * N / 2]; // Only unique k (positive half)

        int compIdx = 0;
        for (int y = 0; y < N; y++)
        {
            for (int x = 0; x < N; x++)
            {
                // Only take one half of the spectrum (positive kx half, including kx=0)
                if (x >= N / 2) continue;

                int idx = y * N + x;
                Vector4 data = _spectrumData[idx];

                // Reconstruct H0(k) from packed format
                var h0k = new Complex(data.Z, data.W); // B, A = H0(k)
                float amplitude = (float)h0k.Magnitude;

                components[compIdx] = new WaveComponent
                {
                    K = _waveVectors[idx],
                    Amplitude = amplitude,
                    Omega = _angularFrequencies[idx],
                    Phase = (float)h0k.Phase
                };
                compIdx++;
            }
        }

        // Sort by amplitude descending
        Array.Sort(components, 0, compIdx, new WaveComponentComparer());

        // Return top N
        int resultCount = System.Math.Min(count, compIdx);
        var result = new WaveComponent[resultCount];
        Array.Copy(components, result, resultCount);
        return result;
    }
}

/// <summary>
/// Lightweight wave component description for CPU-side wave sampling.
/// Used by WaveSampler for efficient physics queries without GPU readback.
/// </summary>
public struct WaveComponent
{
    public Vector2 K;        // Wave vector (kx, kz)
    public float Amplitude;  // Wave amplitude |H(k)|
    public float Omega;      // Angular frequency ω(k)
    public float Phase;      // Initial phase φ(k)

    /// <summary>
    /// Evaluate this wave component at a given world position and time.
    /// height = A * cos(k·x - ω*t + φ)
    /// </summary>
    public float EvaluateHeight(Vector3 worldPos, float time)
    {
        float dot = K.X * worldPos.X + K.Y * worldPos.Z;
        return Amplitude * MathF.Cos(dot - Omega * time + Phase);
    }

    /// <summary>
    /// Evaluate the horizontal displacement (choppiness) from this wave component.
    /// D = -A * (k/|k|) * sin(k·x - ω*t + φ)
    /// </summary>
    public Vector2 EvaluateDisplacement(Vector3 worldPos, float time, float choppiness)
    {
        float dot = K.X * worldPos.X + K.Y * worldPos.Z;
        float sinTerm = MathF.Sin(dot - Omega * time + Phase);
        float kMag = K.Length();
        if (kMag < 0.0001f) return Vector2.Zero;
        float factor = -Amplitude * choppiness * sinTerm / kMag;
        return new Vector2(K.X * factor, K.Y * factor);
    }
}

/// <summary>
/// Comparer for sorting wave components by amplitude descending.
/// </summary>
internal class WaveComponentComparer : System.Collections.Generic.IComparer<WaveComponent>
{
    public int Compare(WaveComponent a, WaveComponent b)
    {
        return b.Amplitude.CompareTo(a.Amplitude);
    }
}
