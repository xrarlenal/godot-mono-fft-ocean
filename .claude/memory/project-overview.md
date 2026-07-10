---
name: project-overview
description: What this project is — a Godot Mono FFT physical ocean simulation
metadata:
  type: project
---

# Godot Mono FFT Ocean Project

This is a **Godot 4.6 Mono (C#)** project building a cinematic real-time FFT-based physical ocean simulation.

**Core requirements:**
- Infinite ocean (horizon-scale) with clipmap LOD
- Cinematic visual quality (SSR, refraction, SSS, foam, spray)
- Full bidirectional physics (buoyancy + drag + object-generated wave disturbances)
- C# primary language, godot-cpp reserved for future optimization
- Jolt Physics engine, D3D12 rendering backend on Windows

**Target performance:** 60fps @ 1440p (RTX 3070+), 30fps @ 1080p (Steam Deck)

**Why:** This is a research/development project to implement Tessendorf 2001 "Simulating Ocean Water" in Godot.

**How to apply:** Refer to [[architecture-fft-ocean]] for technical decisions and [[user-preferences]] for the user's quality targets.
