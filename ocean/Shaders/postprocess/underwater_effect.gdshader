shader_type canvas_item;

//
// Underwater Post-Process Effect
// Applied as a fullscreen ColorRect when the camera is underwater.
//
// Effects:
// - Color grading (blue-green tint)
// - Fog/depth haze
// - Light caustics (simulated)
// - Screen distortion (refraction)
// - Vignette

// ===== Parameters =====
uniform vec4 fog_color : source_color = vec4(0.0, 0.15, 0.3, 1.0);
uniform float fog_density : hint_range(0.0, 0.5) = 0.05;
uniform float distortion : hint_range(0.0, 0.1) = 0.02;
uniform float vignette_strength : hint_range(0.0, 1.0) = 0.4;
uniform float blend_factor : hint_range(0.0, 1.0) = 1.0;

// Deep color tint (blue-green shift)
uniform vec4 depth_color : source_color = vec4(0.0, 0.2, 0.35, 1.0);
uniform float color_shift : hint_range(0.0, 1.0) = 0.3;

// Screen texture (auto-provided by Godot for canvas items with screen-reading)
uniform sampler2D screen_texture : source_color, hint_screen_texture, filter_linear_mipmap;

// Depth texture for fog calculation
uniform sampler2D depth_texture : source_color, hint_depth_texture, filter_linear_mipmap;

// ===== Helper =====
float get_linear_depth(vec2 uv) {
    float depth = texture(depth_texture, uv).r;
    // Convert nonlinear depth to linear
    // Projection matrix parameters depend on camera setup
    return depth;
}

void fragment() {
    vec2 uv = SCREEN_UV;

    // --- Screen Distortion ---
    // Subtle wobble from underwater refraction
    float time = TIME;
    vec2 distortion_offset = vec2(
        sin(uv.y * 20.0 + time * 0.5) * distortion * 0.5,
        cos(uv.x * 20.0 + time * 0.7) * distortion * 0.5
    );
    vec2 distorted_uv = uv + distortion_offset;

    // Sample screen
    vec4 screen_color = texture(screen_texture, distorted_uv);

    // --- Depth-based Fog ---
    float depth = get_linear_depth(uv);
    float fog_factor = 1.0 - exp(-depth * fog_density * 50.0);
    screen_color.rgb = mix(screen_color.rgb, fog_color.rgb, fog_factor * blend_factor);

    // --- Color Grading ---
    // Shift towards blue-green for underwater look
    vec3 graded_color = mix(screen_color.rgb,
        screen_color.rgb * depth_color.rgb,
        color_shift * blend_factor);

    // --- Vignette ---
    vec2 vignette_uv = uv * 2.0 - 1.0;
    float vignette = 1.0 - dot(vignette_uv, vignette_uv) * vignette_strength;
    vignette = clamp(vignette, 0.0, 1.0);
    graded_color *= vignette;

    // --- Caustics (simplified) ---
    // Animated light patterns on the "sea floor" / screen edges
    vec2 caustic_uv = uv * vec2(8.0, 6.0);
    float caustics = 0.0;
    for (int i = 0; i < 3; i++) {
        float fi = float(i);
        vec2 offset = vec2(sin(time * (1.3 + fi * 0.3) + fi), cos(time * (0.9 + fi * 0.4) + fi));
        caustics += sin(caustic_uv.x * (10.0 + fi * 3.0) + offset.x) *
                    cos(caustic_uv.y * (10.0 + fi * 3.0) + offset.y);
    }
    caustics = abs(caustics) / 3.0;
    caustics = smoothstep(0.8, 1.0, caustics) * 0.05;
    graded_color += caustics * vec3(0.6, 0.8, 1.0) * blend_factor;

    // --- Output ---
    COLOR.rgb = graded_color;
    COLOR.a = 1.0;
}
