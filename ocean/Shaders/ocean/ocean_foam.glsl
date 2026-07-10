#version 450
#extension GL_EXT_samplerless_texture_functions : require

// Foam Computation Compute Shader
// Computes foam intensity from the displacement map's Jacobian channel
// and applies temporal blending for smooth foam fade-in/out.

layout(local_size_x = 8, local_size_y = 8, local_size_z = 1) in;

// Input: displacement map (R=height, G=Dx, B=Dz, A=Jacobian)
layout(set = 0, binding = 0, rgba32f) uniform readonly image2D displacementMap;
// Input: previous frame foam (for temporal blending)
layout(set = 0, binding = 1, rgba32f) uniform readonly image2D previousFoam;
// Output: current frame foam
layout(set = 0, binding = 2, rgba32f) uniform writeonly image2D foamOutput;

layout(set = 0, binding = 3, std140) uniform FoamParams {
    uint N;
    float foamIntensity;
    float foamThreshold;
    float temporalBlend;    // Blend factor with previous frame (0 = no blend, 1 = all prev)
    float foamPersistence;  // How long foam lingers after wave passes
    float deltaTime;
    float padding1;
    float padding2;
} params;

void main() {
    uvec2 coord = gl_GlobalInvocationID.xy;
    if (coord.x >= params.N || coord.y >= params.N) return;

    // Read Jacobian from displacement map
    float jacobian = imageLoad(displacementMap, ivec2(coord)).a;

    // Compute instantaneous foam:
    // When Jacobian < threshold, the wave is folding over (breaking)
    float currentFoam = 0.0;
    if (jacobian < params.foamThreshold) {
        currentFoam = clamp(1.0 - jacobian / params.foamThreshold, 0.0, 1.0);
        // Apply power curve for more natural foam distribution
        currentFoam = pow(currentFoam, 3.0) * params.foamIntensity;
    }

    // Read previous frame's foam for temporal blending
    float prevFoam = imageLoad(previousFoam, ivec2(coord)).r;

    // Temporal blend:
    // - When currentFoam > prevFoam: quick rise (foam appears)
    // - When currentFoam < prevFoam: slow fall (foam dissipates)
    float foam;
    if (currentFoam > prevFoam) {
        // Fast attack: blend toward current value
        foam = mix(prevFoam, currentFoam, 1.0 - params.temporalBlend * 0.5);
    } else {
        // Slow release: foam persists
        float dissipation = exp(-params.deltaTime / params.foamPersistence);
        foam = max(currentFoam, prevFoam * dissipation);
    }

    // Add spatial variation using noise-based approach
    // (Could use a noise texture lookup here for more natural patterns)

    imageStore(foamOutput, ivec2(coord), vec4(foam, 0.0, 0.0, 1.0));
}
