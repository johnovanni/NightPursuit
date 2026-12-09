namespace NightPursuit.Phone;

/// <summary>Steer -1..1 (+1 = right), Gas and Brake 0..1; the two angles are relative to the calibrated neutral.</summary>
public readonly record struct TiltReading(double Steer, double Gas, double Brake, double WheelDeg, double PitchDeg);

/// <summary>Why the latest <see cref="TiltMapper.Calibrate"/> did not take the pose.</summary>
public enum CalibrationRefusal { None, Unusable, TooFlat }

/// <summary>
/// Turns phone motion into steering and pedals. Inputs are <c>DeviceMotionEvent.accelerationIncludingGravity</c>
/// (W3C device frame: x right, y up of the portrait screen, z out of the screen; at rest the reading points up)
/// and <c>screen.orientation.angle</c>. The phone is held sideways like a wheel: turning it clockwise steers right,
/// tilting the top edge away is gas, toward you is brake.
/// </summary>
public sealed class TiltMapper
{
    public const double SteerDeadDeg = 3, PitchDeadDeg = 5, SmoothingSeconds = 0.03;

    /// <summary>
    /// The least part of gravity along the screen's up (|sy|) a calibration accepts: about 72.5 degrees from upright.
    /// Flatter than that, which way is up comes from sensor noise (the inverted-sign check) and the wheel angle breaks down.
    /// </summary>
    public const double MinUpright = 0.3;

    double _wheel0, _pitch0;
    double _steer, _gas, _brake;
    double _tSteer, _tGas, _tBrake, _wheelRel, _pitchRel;
    bool _inverted;

    public bool Calibrated { get; private set; }

    /// <summary>Degrees from neutral that give full steering lock, full gas and full brake (see <see cref="TiltSteps"/>).</summary>
    public double SteerFull { get; private set; } = TiltSteps.SteerFullDeg(TiltSteps.Default);

    public double GasFull { get; private set; } = TiltSteps.GasFullDeg(TiltSteps.Default);

    public double BrakeFull { get; private set; } = TiltSteps.BrakeFullDeg(TiltSteps.Default);

    /// <summary>Sets the sensitivity steps (1..5, clamped) for steering and for gas and brake. Keeps the calibration.</summary>
    public void SetSteps(int steering, int pedals)
    {
        SteerFull = TiltSteps.SteerFullDeg(steering);
        GasFull = TiltSteps.GasFullDeg(pedals);
        BrakeFull = TiltSteps.BrakeFullDeg(pedals);
    }

    public CalibrationRefusal LastRefusal { get; private set; }

    /// <summary>
    /// Takes the current pose as neutral. Also detects browsers that report gravity with the opposite sign. Returns false,
    /// and changes nothing (an earlier neutral stays), when the reading cannot be used (zero length or not a number:
    /// <see cref="LastRefusal"/> is <see cref="CalibrationRefusal.Unusable"/>) or the phone is held too flat
    /// (<see cref="MinUpright"/>: <see cref="CalibrationRefusal.TooFlat"/>).
    /// </summary>
    public bool Calibrate(double ax, double ay, double az, double screenAngleDeg)
    {
        LastRefusal = CalibrationRefusal.Unusable;
        if (!TryAngles(ax, ay, az, screenAngleDeg, out double wheel, out double pitch, out double sy)) return false;
        if (!(Math.Abs(sy) >= MinUpright))
        {
            LastRefusal = CalibrationRefusal.TooFlat;
            return false;
        }
        // Held like a wheel the OS keeps the screen content upright, so "up" has sy > 0 in the landscape screen frame.
        bool inverted = sy < 0;
        if (inverted && !TryAngles(-ax, -ay, -az, screenAngleDeg, out wheel, out pitch, out _)) return false;
        LastRefusal = CalibrationRefusal.None;
        _inverted = inverted;
        _wheel0 = wheel;
        _pitch0 = pitch;
        _steer = _gas = _brake = 0;
        _tSteer = _tGas = _tBrake = _wheelRel = _pitchRel = 0;
        Calibrated = true;
        return true;
    }

    public TiltReading Map(double ax, double ay, double az, double screenAngleDeg, double dt)
    {
        if (!Calibrated) return default;
        if (_inverted) { ax = -ax; ay = -ay; az = -az; }
        if (TryAngles(ax, ay, az, screenAngleDeg, out double wheel, out double pitch, out _))
        {
            double d = Wrap180(wheel - _wheel0), p = pitch - _pitch0;
            _wheelRel = d;
            _pitchRel = p;
            _tSteer = Math.Sign(d) * Math.Clamp((Math.Abs(d) - SteerDeadDeg) / (SteerFull - SteerDeadDeg), 0, 1);
            _tGas = Math.Clamp((p - PitchDeadDeg) / (GasFull - PitchDeadDeg), 0, 1);
            _tBrake = Math.Clamp((-p - PitchDeadDeg) / (BrakeFull - PitchDeadDeg), 0, 1);
        }
        // A zero-length reading keeps the previous target.
        double k = dt <= 0 ? 0 : 1 - Math.Exp(-dt / SmoothingSeconds);
        _steer += (_tSteer - _steer) * k;
        _gas += (_tGas - _gas) * k;
        _brake += (_tBrake - _brake) * k;
        return new TiltReading(_steer, _gas, _brake, _wheelRel, _pitchRel);
    }

    static bool TryAngles(double ax, double ay, double az, double screenAngleDeg, out double wheel, out double pitch, out double sy)
    {
        wheel = pitch = sy = 0;
        double len = Math.Sqrt(ax * ax + ay * ay + az * az);
        if (!(len > 1e-9)) return false;
        double ux = ax / len, uy = ay / len, uz = az / len;
        double th = screenAngleDeg * Math.PI / 180, c = Math.Cos(th), s = Math.Sin(th);
        double sx = ux * c - uy * s;
        sy = ux * s + uy * c;
        wheel = Math.Atan2(-sx, sy) * 180 / Math.PI;
        pitch = Math.Atan2(uz, Math.Sqrt(sx * sx + sy * sy)) * 180 / Math.PI;
        return true;
    }

    static double Wrap180(double deg)
    {
        deg %= 360;
        if (deg > 180) deg -= 360;
        else if (deg <= -180) deg += 360;
        return deg;
    }
}
