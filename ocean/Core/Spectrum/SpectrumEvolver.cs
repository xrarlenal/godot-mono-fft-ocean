namespace Ocean.Core.Spectrum;

/// <summary>
/// Manages the time evolution of the ocean spectrum.
/// Tracks simulation time and provides the time parameter for GPU shader updates.
/// </summary>
public class SpectrumEvolver
{
    /// <summary>Current simulation time in seconds.</summary>
    public float SimulationTime { get; private set; }

    /// <summary>Time scale multiplier (1.0 = real-time, 0.5 = half speed, 2.0 = double speed).</summary>
    public float TimeScale { get; set; } = 1.0f;

    /// <summary>Whether the simulation is advancing.</summary>
    public bool IsPaused { get; set; } = false;

    /// <summary>Whether to loop the time (useful for seamless looping animations).</summary>
    public bool LoopTime { get; set; } = false;

    /// <summary>Max time before looping resets (only used when LoopTime is true).</summary>
    public float LoopDuration { get; set; } = 3600.0f; // 1 hour default

    /// <summary>
    /// Advance simulation time.
    /// Call from _Process with delta time.
    /// </summary>
    public void Update(double delta)
    {
        if (IsPaused) return;

        SimulationTime += (float)delta * TimeScale;

        if (LoopTime && SimulationTime >= LoopDuration)
        {
            SimulationTime %= LoopDuration;
        }
    }

    /// <summary>
    /// Set the time to a specific value.
    /// </summary>
    public void SetTime(float time)
    {
        SimulationTime = time;
    }

    /// <summary>
    /// Reset the simulation time to 0.
    /// </summary>
    public void Reset()
    {
        SimulationTime = 0f;
    }

    /// <summary>
    /// Get the "spectrum time" - the time value passed to the spectrum evolution shader.
    /// This can be different from SimulationTime if we want to slow down wave motion
    /// independent of other time-based effects.
    /// </summary>
    public float GetSpectrumTime()
    {
        return SimulationTime;
    }
}
