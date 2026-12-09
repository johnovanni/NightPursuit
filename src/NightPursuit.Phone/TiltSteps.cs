namespace NightPursuit.Phone;

/// <summary>
/// The five tilt sensitivity steps (1 = least sensitive, 5 = most) for steering and for the pedals: the angle from
/// neutral that gives full steering lock, full gas and full brake. Steps outside 1..5 are clamped.
/// </summary>
public static class TiltSteps
{
    public const int Min = 1, Max = 5, Default = 3;

    static readonly double[] Steer = { 45, 38, 30, 24, 18 };
    static readonly double[] Gas = { 27, 23, 18, 14, 11 };
    static readonly double[] Brake = { 38, 32, 25, 20, 15 };

    public static double SteerFullDeg(int step) => Steer[Math.Clamp(step, Min, Max) - 1];

    public static double GasFullDeg(int step) => Gas[Math.Clamp(step, Min, Max) - 1];

    public static double BrakeFullDeg(int step) => Brake[Math.Clamp(step, Min, Max) - 1];
}
