#version 450
#extension GL_EXT_samplerless_texture_functions : require

// Displacement Map Assembly
// Takes the IFFT output (complex spatial-domain heights) and produces
// the final displacement map:
//   R = height h(x,z)
//   G = displacement Dx(x,z) (horizontal X)
//   B = displacement Dz(x,z) (horizontal Z)
//   A = Jacobian J(x,z) (for foam detection)
//
// Horizontal displacement creates the "choppy wave" effect characteristic
// of Tessendorf oceans - wave peaks pinch together and troughs spread apart.

layout(local_size_x = 8, local_size_y = 8, local_size_z = 1) in;

// IFFT output: complex spatial-domain height field (rg32f)
layout(set = 0, binding = 0, rgba32f) uniform readonly image2D fftOutput;
// Displacement output
layout(set = 0, binding = 1, rgba32f) uniform writeonly image2D displacementOutput;

layout(set = 0, binding = 2, std140) uniform DisplacementParams {
    uint N;
    float patchSize;
    float choppiness;
    float displacementScale;
} params;

const float PI = 3.14159265359;

void main() {
    uvec2 coord = gl_GlobalInvocationID.xy;
    if (coord.x >= params.N || coord.y >= params.N) return;

    uint N = params.N;

    // Get height at current position
    vec2 hCenter = imageLoad(fftOutput, ivec2(coord)).rg;
    float height = hCenter.x; // Real part is the height

    // Sample neighbors for gradient computation
    // Wrap at boundaries (toroidal topology for FFT ocean)
    ivec2 right = ivec2((coord.x + 1u) % N, coord.y);
    ivec2 left  = ivec2((coord.x - 1u + N) % N, coord.y);
    ivec2 up    = ivec2(coord.x, (coord.y + 1u) % N);
    ivec2 down  = ivec2(coord.x, (coord.y - 1u + N) % N);

    float hRight = imageLoad(fftOutput, right).r;
    float hLeft  = imageLoad(fftOutput, left).r;
    float hUp    = imageLoad(fftOutput, up).r;
    float hDown  = imageLoad(fftOutput, down).r;

    // Gradient of height field
    float texelSize = params.patchSize / float(N);
    float dh_dx = (hRight - hLeft) / (2.0 * texelSize);
    float dh_dz = (hUp - hDown) / (2.0 * texelSize);

    // Horizontal displacement: D = -λ * ∇h
    // where λ is the choppiness factor
    float dx = -params.choppiness * dh_dx;
    float dz = -params.choppiness * dh_dz;

    // Second derivatives for Jacobian
    float hRightUp   = imageLoad(fftOutput, ivec2((coord.x + 1u) % N, (coord.y + 1u) % N)).r;
    float hRightDown = imageLoad(fftOutput, ivec2((coord.x + 1u) % N, (coord.y - 1u + N) % N)).r;
    float hLeftUp    = imageLoad(fftOutput, ivec2((coord.x - 1u + N) % N, (coord.y + 1u) % N)).r;
    float hLeftDown  = imageLoad(fftOutput, ivec2((coord.x - 1u + N) % N, (coord.y - 1u + N) % N)).r;

    // Displacement gradient terms for Jacobian
    float dDx_dx = -params.choppiness * (hRight - 2.0 * height + hLeft) / (texelSize * texelSize);
    float dDz_dz = -params.choppiness * (hUp - 2.0 * height + hDown) / (texelSize * texelSize);
    float dDx_dz = -params.choppiness * ((hRightUp - hRightDown) - (hLeftUp - hLeftDown)) / (4.0 * texelSize * texelSize);
    float dDz_dx = -params.choppiness * ((hRightUp - hLeftUp) - (hRightDown - hLeftDown)) / (4.0 * texelSize * texelSize);

    // Jacobian determinant
    // J = (1 + ∂Dx/∂x) * (1 + ∂Dz/∂z) - (∂Dx/∂z) * (∂Dz/∂x)
    float jacobian = (1.0 + dDx_dx) * (1.0 + dDz_dz) - dDx_dz * dDz_dx;

    imageStore(displacementOutput, ivec2(coord),
        vec4(height * params.displacementScale, dx, dz, jacobian));
}
