using System.Numerics;

namespace Ocean.Core.Math;

/// <summary>
/// Utility functions for complex number operations used in FFT ocean simulation.
/// </summary>
public static class ComplexMath
{
    /// <summary>
    /// Compute complex exponential: e^(i*theta) = cos(theta) + i*sin(theta)
    /// </summary>
    public static Complex ExpI(float theta)
    {
        return new Complex(System.Math.Cos(theta), System.Math.Sin(theta));
    }

    /// <summary>
    /// Compute complex exponential with double precision.
    /// </summary>
    public static Complex ExpI(double theta)
    {
        return new Complex(System.Math.Cos(theta), System.Math.Sin(theta));
    }

    /// <summary>
    /// Multiply a complex number by a real scalar.
    /// </summary>
    public static Complex Scale(Complex c, float scalar)
    {
        return new Complex(c.Real * scalar, c.Imaginary * scalar);
    }

    /// <summary>
    /// Pack a complex number into a Vector4-compatible format (R, G = real/imag part 1).
    /// Used for packing H0(k) into RGBA texture channels.
    /// complex1 → (R, G), complex2 → (B, A)
    /// </summary>
    public static void PackTwoComplex(Complex c1, Complex c2, out float r, out float g, out float b, out float a)
    {
        r = (float)c1.Real;
        g = (float)c1.Imaginary;
        b = (float)c2.Real;
        a = (float)c2.Imaginary;
    }

    /// <summary>
    /// Unpack two complex numbers from RGBA pixel.
    /// </summary>
    public static void UnpackTwoComplex(float r, float g, float b, float a,
        out Complex c1, out Complex c2)
    {
        c1 = new Complex(r, g);
        c2 = new Complex(b, a);
    }

    /// <summary>
    /// Conjugate of a complex number.
    /// </summary>
    public static Complex Conjugate(Complex c)
    {
        return new Complex(c.Real, -c.Imaginary);
    }

    /// <summary>
    /// Generate a random complex number with normally distributed real and imaginary parts.
    /// Uses Box-Muller transform on two uniform random numbers.
    /// </summary>
    public static Complex RandomGaussian(System.Random rng)
    {
        double u1 = 1.0 - rng.NextDouble();
        double u2 = 1.0 - rng.NextDouble();
        double radius = System.Math.Sqrt(-2.0 * System.Math.Log(u1));
        double theta = 2.0 * System.Math.PI * u2;
        double stdNormal1 = radius * System.Math.Cos(theta);
        double stdNormal2 = radius * System.Math.Sin(theta);
        // Scale by 1/sqrt(2) so each component has variance 1/2
        const double invSqrt2 = 0.7071067811865476;
        return new Complex(stdNormal1 * invSqrt2, stdNormal2 * invSqrt2);
    }
}
