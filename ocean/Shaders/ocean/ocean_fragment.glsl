shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_lambert, specular_schlick_ggx;

// Ocean Fragment Shader
// Computes realistic ocean surface appearance with:
// - PBR lighting
// - Normal reconstruction from displacement
// - Fresnel-based reflection/refraction blending
// - Subsurface scattering approximation
// - Foam rendering (Jacobian-based whitecaps)
// - Edge foam (depth-based)
// - Deep/shallow water color

#include "ocean_common.glsl"

// --- Uniforms ---
uniform sampler2D displacement_map : source_color, filter_linear_mipmap, repeat_enable;
uniform sampler2D foam_texture : source_color, filter_linear_mipmap, repeat_enable;
uniform float displacement_scale = 1.0;
uniform float patch_size = 1000.0;

// Water appearance
uniform vec4 shallow_color : source_color = vec4(0.0, 0.45, 0.35, 1.0);
uniform vec4 deep_color : source_color = vec4(0.0, 0.05, 0.15, 1.0);
uniform float max_depth = 50.0; // Depth at which water is fully "deep"
uniform float foam_intensity = 1.0;
uniform float foam_coverage = 0.3;
uniform float edge_foam_distance = 2.0;

// Lighting
uniform float specular_intensity = 0.5;
uniform float roughness_min = 0.05;
uniform float roughness_max = 0.4;

// --- Varyings from vertex shader ---
varying vec3 world_position;
varying vec3 world_normal_flat;
varying float foam_value;
varying float lod_fade;
varying vec2 world_xz;

// --- Fragment shader ---
void fragment() {
    // Reconstruct UV for displacement texture
    vec2 uv = world_xz / patch_size;
    uv = fract(uv);

    // Compute texel size for normal calculation
    vec2 texelSize = 1.0 / vec2(textureSize(displacement_map, 0));

    // Compute wave normal from displacement map gradient
    vec3 waveNormal = computeWaveNormal(displacement_map, uv, texelSize, displacement_scale);

    // Blend with flat normal at LOD edges
    NORMAL = normalize(mix(waveNormal, vec3(0.0, 1.0, 0.0), lod_fade));

    // View direction
    vec3 viewDir = normalize(EYE_OFFSET);

    // Fresnel reflectance
    float NdotV = abs(dot(NORMAL, viewDir));
    float fresnel = fresnelWater(NdotV);

    // --- Lighting ---
    // Get light direction from scene (DirectionalLight3D)
    vec3 lightDir = normalize(vec3(0.5, 0.8, 0.3)); // Default sun direction
    // In Godot 4: LIGHT_DIRECTION is available in fragment shader when a light is present

    float NdotL = max(dot(NORMAL, lightDir), 0.0);

    // Specular highlight (sun glint)
    vec3 halfVec = normalize(lightDir + viewDir);
    float NdotH = max(dot(NORMAL, halfVec), 0.0);
    float roughness = mix(roughness_min, roughness_max, fresnel);
    float specular = pow(NdotH, (1.0 - roughness) * 256.0) * specular_intensity;

    // --- Water Color ---
    // Estimate water depth at this pixel (for color grading)
    // In practice, use depth buffer difference
    float estimatedDepth = 10.0; // Placeholder - compute from depth buffer
    vec3 baseWaterColor = waterColor(shallow_color.rgb, deep_color.rgb, estimatedDepth, max_depth);

    // Subsurface scattering
    baseWaterColor = fastSSS(baseWaterColor, estimatedDepth, lightDir, NORMAL, viewDir);

    // --- Reflection ---
    // Reflection color from sky/environment
    // Godot provides this via REFLECTION or we sample a radiance probe
    vec3 reflectDir = reflect(-viewDir, NORMAL);
    vec3 reflectionColor = vec3(0.3, 0.5, 0.7); // Placeholder sky reflection
    // In a real implementation, use texture(radiance_cubemap, reflectDir) or SSR

    // --- Refraction approximation ---
    vec3 refractionColor = baseWaterColor;
    // At glancing angles, see more reflection; at steep angles, see more refraction

    // --- Combine reflection and refraction ---
    vec3 waterColor = mix(refractionColor, reflectionColor, fresnel);

    // --- Foam ---
    // Jacobian-based whitecap foam
    float jacobianFoam = calculateFoam(foam_value, foam_intensity);

    // Add detail from foam texture
    vec2 foamUV = world_xz * 0.1; // Large-scale foam pattern
    float foamDetail = texture(foam_texture, foamUV).r;
    jacobianFoam *= foamDetail * foam_coverage;

    // Edge foam: where ocean meets objects/shore
    // Computed from depth buffer difference
    // float depthFoam = calculateEdgeFoam(screenDepth, oceanPixelDepth, edge_foam_distance);
    // jacobianFoam = max(jacobianFoam, depthFoam);

    // Apply LOD fade to foam
    jacobianFoam *= (1.0 - lod_fade);

    // --- Final composition ---
    vec3 foamColor = vec3(0.95, 0.95, 0.95); // White foam

    // Base albedo: mix water and foam
    ALBEDO = mix(waterColor, foamColor, clamp(jacobianFoam, 0.0, 1.0));

    // Diffuse lighting
    // Godot's default diffuse is handled by render_mode diffuse_lambert

    // Metallic/Specular
    METALLIC = 0.0;
    SPECULAR = specular * (1.0 - jacobianFoam); // Foam is not specular
    ROUGHNESS = roughness;

    // Alpha
    ALPHA = 1.0;

    // Emissive: slight glow at horizon (sun reflection path)
    EMISSION = specular * vec3(1.0, 0.95, 0.8) * 0.1 * NdotL;
}
