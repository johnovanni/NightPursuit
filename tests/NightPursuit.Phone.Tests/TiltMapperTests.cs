using NightPursuit.Phone;

namespace NightPursuit.Phone.Tests;

public class TiltMapperTests
{
    const double G = 9.81;

    /// <summary>
    /// Device-frame reading (W3C convention: at rest it points up) for a phone held like a wheel.
    /// Pose in the landscape screen frame: up = (-sin w cos p, cos w cos p, sin p), where w = clockwise turn and
    /// p = top edge tilted away. Rotating back to the device frame by the screen angle t gives
    /// ux = sx cos t + sy sin t, uy = -sx sin t + sy cos t, uz = sz.
    /// </summary>
    static (double X, double Y, double Z) Pose(double screenAngle, double wheelDeg, double pitchDeg)
    {
        double w = wheelDeg * Math.PI / 180, p = pitchDeg * Math.PI / 180, t = screenAngle * Math.PI / 180;
        double sx = -Math.Sin(w) * Math.Cos(p), sy = Math.Cos(w) * Math.Cos(p), sz = Math.Sin(p);
        return (G * (sx * Math.Cos(t) + sy * Math.Sin(t)), G * (-sx * Math.Sin(t) + sy * Math.Cos(t)), G * sz);
    }

    static TiltMapper CalibratedAt(double angle, double wheel = 0, double pitch = 0)
    {
        var m = new TiltMapper();
        var (x, y, z) = Pose(angle, wheel, pitch);
        m.Calibrate(x, y, z, angle);
        return m;
    }

    static TiltReading Settle(TiltMapper m, (double X, double Y, double Z) v, double angle)
    {
        TiltReading r = default;
        for (int i = 0; i < 120; i++) r = m.Map(v.X, v.Y, v.Z, angle, 1.0 / 60);
        return r;
    }

    [Fact]
    public void Uncalibrated_ReturnsZero()
    {
        var m = new TiltMapper();
        Assert.False(m.Calibrated);
        Assert.Equal(default, m.Map(1, 2, 3, 90, 0.016));
    }

    [Fact]
    public void Calibrate_SetsCalibrated()
    {
        Assert.True(CalibratedAt(90).Calibrated);
    }

    [Fact]
    public void Calibrate_ReturnsWhetherItTookThePose()
    {
        var m = new TiltMapper();
        Assert.False(m.Calibrate(0, 0, 0, 90));                  // a zero reading: nothing to take
        Assert.False(m.Calibrate(double.NaN, 0, 0, 90));
        Assert.False(m.Calibrated);
        Assert.True(m.Calibrate(G, 0, 0, 90));
        Assert.True(m.Calibrated);
    }

    [Fact]
    public void Calibrate_PhoneTooFlat_IsRefused()
    {
        // Lying nearly flat (top edge 85 degrees away): the screen-up part of gravity is about 0.09 of it, too little to
        // tell up from down or to measure the wheel.
        var m = new TiltMapper();
        var (x, y, z) = Pose(90, 0, 85);
        Assert.False(m.Calibrate(x, y, z, 90));
        Assert.False(m.Calibrated);
        Assert.Equal(CalibrationRefusal.TooFlat, m.LastRefusal);
        Assert.False(m.Calibrate(0, 0, G, 90));                  // dead flat, screen up
        Assert.Equal(CalibrationRefusal.TooFlat, m.LastRefusal);
        Assert.False(m.Calibrate(0, 0, -G, 90));                 // dead flat, screen down
        Assert.Equal(CalibrationRefusal.TooFlat, m.LastRefusal);
    }

    [Fact]
    public void Calibrate_PhoneTooFlat_KeepsTheEarlierNeutral()
    {
        var m = CalibratedAt(90);
        var tilted = Pose(90, 20, 0);
        var before = Settle(m, tilted, 90);
        var flat = Pose(90, 0, 85);
        Assert.False(m.Calibrate(flat.X, flat.Y, flat.Z, 90));   // RECENTER with the phone lying back
        Assert.True(m.Calibrated);
        Assert.Equal(before.WheelDeg, Settle(m, tilted, 90).WheelDeg, 9);
    }

    [Theory]
    [InlineData(90)]
    [InlineData(270)]
    public void Calibrate_Upright_IsAccepted(double angle)
    {
        var m = new TiltMapper();
        var (x, y, z) = Pose(angle, 0, 0);
        Assert.True(m.Calibrate(x, y, z, angle));
        Assert.Equal(CalibrationRefusal.None, m.LastRefusal);
    }

    [Theory]
    [InlineData(90)]
    [InlineData(270)]
    public void Calibrate_NearlyFlatButJustUprightEnough_IsAccepted(double angle)
    {
        // Top edge tilted away until the screen-up part of gravity is 0.35 (about 69.5 degrees): still accepted,
        // for either sign convention.
        double pitch = Math.Acos(0.35) * 180 / Math.PI;
        var (x, y, z) = Pose(angle, 0, pitch);
        Assert.True(new TiltMapper().Calibrate(x, y, z, angle));
        Assert.True(new TiltMapper().Calibrate(-x, -y, -z, angle));
    }

    [Fact]
    public void Calibrate_UnusableReading_SaysSo()
    {
        var m = new TiltMapper();
        Assert.False(m.Calibrate(0, 0, 0, 90));
        Assert.Equal(CalibrationRefusal.Unusable, m.LastRefusal);
        Assert.False(m.Calibrate(double.NaN, 0, 0, 90));
        Assert.Equal(CalibrationRefusal.Unusable, m.LastRefusal);
    }

    [Fact]
    public void Calibrate_Failed_KeepsTheEarlierNeutral()
    {
        var m = CalibratedAt(90);
        var tilted = Pose(90, 20, 0);
        var before = Settle(m, tilted, 90);
        Assert.False(m.Calibrate(0, 0, 0, 90));                  // RECENTER with an unusable reading
        Assert.True(m.Calibrated);
        var after = Settle(m, tilted, 90);
        Assert.Equal(before.WheelDeg, after.WheelDeg, 9);
        Assert.Equal(before.Steer, after.Steer, 9);
    }

    [Fact]
    public void HeldStill_AtNeutral_IsZero()
    {
        // Upright phone at angle 90: up = device (1, 0, 0).
        var m = new TiltMapper();
        m.Calibrate(G, 0, 0, 90);
        var r = Settle(m, (G, 0, 0), 90);
        Assert.Equal(0, r.Steer, 6);
        Assert.Equal(0, r.Gas, 6);
        Assert.Equal(0, r.Brake, 6);
        Assert.Equal(0, r.WheelDeg, 6);
        Assert.Equal(0, r.PitchDeg, 6);
    }

    [Fact]
    public void TurnedClockwise10Deg_SteersRightPartly()
    {
        var m = CalibratedAt(90);
        var r = Settle(m, Pose(90, 10, 0), 90);
        Assert.Equal((10 - 3) / 27.0, r.Steer, 4);
        Assert.Equal(10, r.WheelDeg, 4);
    }

    [Fact]
    public void TurnedAnticlockwise10Deg_SteersLeftPartly()
    {
        var m = CalibratedAt(90);
        var r = Settle(m, Pose(90, -10, 0), 90);
        Assert.Equal(-(10 - 3) / 27.0, r.Steer, 4);
    }

    [Fact]
    public void Turned40Deg_IsFullLock()
    {
        var m = CalibratedAt(90);
        Assert.Equal(1, Settle(m, Pose(90, 40, 0), 90).Steer, 4);
        Assert.Equal(-1, Settle(m, Pose(90, -40, 0), 90).Steer, 4);
    }

    [Fact]
    public void Within3Deg_IsDeadZone()
    {
        var m = CalibratedAt(90);
        Assert.Equal(0, Settle(m, Pose(90, 2.9, 0), 90).Steer, 6);
        Assert.Equal(0, Settle(m, Pose(90, -2.9, 0), 90).Steer, 6);
    }

    [Fact]
    public void TiltedAway11_5Deg_GasHalf()
    {
        var m = CalibratedAt(90);
        var r = Settle(m, Pose(90, 0, 11.5), 90);
        Assert.Equal(0.5, r.Gas, 4);
        Assert.Equal(0, r.Brake, 6);
        Assert.Equal(11.5, r.PitchDeg, 4);
    }

    [Fact]
    public void TiltedBack30Deg_FullBrake()
    {
        var m = CalibratedAt(90);
        var r = Settle(m, Pose(90, 0, -30), 90);
        Assert.Equal(1, r.Brake, 4);
        Assert.Equal(0, r.Gas, 6);
    }

    [Fact]
    public void NeutralNeedNotBeLevel_PitchIsRelativeToCalibration()
    {
        // Held with the top edge 20 degrees away at calibration; 11.5 more away is half gas.
        var m = CalibratedAt(90, 0, 20);
        var r = Settle(m, Pose(90, 0, 31.5), 90);
        Assert.Equal(0.5, r.Gas, 4);
        Assert.Equal(11.5, r.PitchDeg, 4);
    }

    [Fact]
    public void WheelAcrossWrap_UsesShortestDifference()
    {
        // Calibrated at 175 degrees clockwise, turned to 185 (= -175): a 10 degree turn right.
        var m = CalibratedAt(90, 175, 0);
        var r = Settle(m, Pose(90, 185, 0), 90);
        Assert.Equal(10, r.WheelDeg, 3);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(90)]
    [InlineData(270)]
    public void SameMotion_AtEachScreenAngle_GivesSameSteerAndGas(double angle)
    {
        // Angle 0: portrait-style frame; 90: top of phone points left (up = device (1,0,0) upright);
        // 270: top points right (up = device (-1,0,0) upright). Same physical turn 20 clockwise + 11.5 away.
        var m = CalibratedAt(angle);
        var r = Settle(m, Pose(angle, 20, 11.5), angle);
        Assert.Equal((20 - 3) / 27.0, r.Steer, 4);
        Assert.Equal(0.5, r.Gas, 4);
        Assert.Equal(0, r.Brake, 6);
    }

    [Fact]
    public void UprightPose_At270_IsMinusX()
    {
        var (x, y, z) = Pose(270, 0, 0);
        Assert.Equal(-G, x, 6);
        Assert.Equal(0, y, 6);
        Assert.Equal(0, z, 6);
    }

    [Fact]
    public void Map_AfterFlippingLandscape_KeepsDirections()
    {
        // Calibrated at 90 (up = (+9.81, 0, 0)), then the phone is flipped to 270 and the same physical pose
        // (turned 20 clockwise, 11.5 away) gives device up = (-sin... rotated) — same steer sign and gas.
        var m = CalibratedAt(90);
        var r = Settle(m, Pose(270, 20, 11.5), 270);
        Assert.True(r.Steer > 0);
        Assert.Equal((20 - 3) / 27.0, r.Steer, 4);
        Assert.Equal(0.5, r.Gas, 4);
    }

    [Fact]
    public void Smoothing_ReachesTargetWithin50ms()
    {
        var m = CalibratedAt(90);
        var v = Pose(90, 40, 0); // full lock target
        TiltReading r = default;
        for (int i = 0; i < 3; i++) r = m.Map(v.X, v.Y, v.Z, 90, 1.0 / 60);
        Assert.True(r.Steer >= 0.8, $"steer {r.Steer}");
        Assert.True(r.Steer < 1.0);
    }

    [Fact]
    public void WholeVectorSignFlip_AfterCalibration_DoesNotChangeSteerOrGas()
    {
        // Both calibration and readings use the flipped convention (all negated): the mapper detects it.
        var good = CalibratedAt(90);
        var rg = Settle(good, Pose(90, 20, 15), 90);

        var flipped = new TiltMapper();
        var c = Pose(90, 0, 0);
        flipped.Calibrate(-c.X, -c.Y, -c.Z, 90);
        var v = Pose(90, 20, 15);
        var rf = Settle(flipped, (-v.X, -v.Y, -v.Z), 90);

        Assert.Equal(rg.Steer, rf.Steer, 6);
        Assert.Equal(rg.Gas, rf.Gas, 6);
        Assert.Equal(rg.Brake, rf.Brake, 6);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(90)]
    [InlineData(270)]
    public void InvertedConvention_DetectedAtCalibration_GasStillForward(double angle)
    {
        // Browser reports gravity with the opposite sign: the screen-frame sy comes out negative at calibration.
        var flipped = new TiltMapper();
        var c = Pose(angle, 0, 0);
        flipped.Calibrate(-c.X, -c.Y, -c.Z, angle);
        var v = Pose(angle, -20, -30); // turned left 20, top edge toward the driver 30 => brake, steer left
        var r = Settle(flipped, (-v.X, -v.Y, -v.Z), angle);
        Assert.Equal(-(20 - 3) / 27.0, r.Steer, 4);
        Assert.Equal(1, r.Brake, 4);

        var v2 = Pose(angle, 0, 18); // top edge away: full gas
        var r2 = Settle(flipped, (-v2.X, -v2.Y, -v2.Z), angle);
        Assert.Equal(1, r2.Gas, 4);
        Assert.Equal(0, r2.Brake, 6);
    }

    [Fact]
    public void Recalibrate_ResetsNeutralAndSmoothing()
    {
        var m = CalibratedAt(90);
        Settle(m, Pose(90, 30, 20), 90);
        var p = Pose(90, 30, 20);
        m.Calibrate(p.X, p.Y, p.Z, 90);
        var r = m.Map(p.X, p.Y, p.Z, 90, 1.0 / 60);
        Assert.Equal(0, r.Steer, 6);
        Assert.Equal(0, r.Gas, 6);
    }

    [Fact]
    public void Steps_Tables()
    {
        Assert.Equal(1, TiltSteps.Min);
        Assert.Equal(5, TiltSteps.Max);
        Assert.Equal(3, TiltSteps.Default);
        double[] steer = { 45, 38, 30, 24, 18 }, gas = { 27, 23, 18, 14, 11 }, brake = { 38, 32, 25, 20, 15 };
        for (int i = 0; i < 5; i++)
        {
            Assert.Equal(steer[i], TiltSteps.SteerFullDeg(i + 1));
            Assert.Equal(gas[i], TiltSteps.GasFullDeg(i + 1));
            Assert.Equal(brake[i], TiltSteps.BrakeFullDeg(i + 1));
        }
        Assert.Equal(45, TiltSteps.SteerFullDeg(0));
        Assert.Equal(18, TiltSteps.SteerFullDeg(9));
        Assert.Equal(27, TiltSteps.GasFullDeg(-4));
        Assert.Equal(15, TiltSteps.BrakeFullDeg(6));
    }

    [Fact]
    public void NewMapper_IsAtStep3()
    {
        var m = new TiltMapper();
        Assert.Equal(30, m.SteerFull);
        Assert.Equal(18, m.GasFull);
        Assert.Equal(25, m.BrakeFull);
    }

    [Fact]
    public void Map_GasFullAt18_ByDefault()
    {
        var m = CalibratedAt(90);
        Assert.Equal(1, Settle(m, Pose(90, 0, 18), 90).Gas, 4);
        Assert.Equal(0, Settle(m, Pose(90, 0, 5), 90).Gas, 6);
        Assert.Equal(0.5, Settle(m, Pose(90, 0, 11.5), 90).Gas, 2);
    }

    [Fact]
    public void Map_BrakeFullAt25_ByDefault()
    {
        var m = CalibratedAt(90);
        Assert.Equal(1, Settle(m, Pose(90, 0, -25), 90).Brake, 4);
        Assert.Equal(0.5, Settle(m, Pose(90, 0, -15), 90).Brake, 4);
        Assert.Equal(0, Settle(m, Pose(90, 0, -5), 90).Brake, 6);
    }

    [Fact]
    public void Map_SteerFullAt30_ByDefault()
    {
        var m = CalibratedAt(90);
        Assert.Equal(1, Settle(m, Pose(90, 30, 0), 90).Steer, 4);
        Assert.Equal(-1, Settle(m, Pose(90, -30, 0), 90).Steer, 4);
        Assert.Equal(0, Settle(m, Pose(90, 3, 0), 90).Steer, 6);
    }

    [Theory]
    [InlineData(1, 90)]
    [InlineData(1, 270)]
    [InlineData(5, 90)]
    [InlineData(5, 270)]
    public void SetSteps_Each(int step, double angle)
    {
        var m = CalibratedAt(angle);
        m.SetSteps(step, step);
        Assert.Equal(TiltSteps.SteerFullDeg(step), m.SteerFull);
        Assert.Equal(TiltSteps.GasFullDeg(step), m.GasFull);
        Assert.Equal(TiltSteps.BrakeFullDeg(step), m.BrakeFull);
        double sf = TiltSteps.SteerFullDeg(step), gf = TiltSteps.GasFullDeg(step), bf = TiltSteps.BrakeFullDeg(step);
        Assert.Equal(1, Settle(m, Pose(angle, sf, 0), angle).Steer, 4);
        Assert.Equal(-1, Settle(m, Pose(angle, -sf, 0), angle).Steer, 4);
        Assert.Equal(0, Settle(m, Pose(angle, 2.9, 0), angle).Steer, 6);
        Assert.Equal(1, Settle(m, Pose(angle, 0, gf), angle).Gas, 4);
        Assert.Equal(0, Settle(m, Pose(angle, 0, 4.9), angle).Gas, 6);
        Assert.Equal(1, Settle(m, Pose(angle, 0, -bf), angle).Brake, 4);
        Assert.Equal(0, Settle(m, Pose(angle, 0, -4.9), angle).Brake, 6);
    }

    [Fact]
    public void SetSteps_SteeringAndPedalsAreIndependent()
    {
        var m = CalibratedAt(90);
        m.SetSteps(5, 1);
        Assert.Equal(18, m.SteerFull);
        Assert.Equal(27, m.GasFull);
        Assert.Equal(38, m.BrakeFull);
    }

    [Fact]
    public void SetSteps_KeepsCalibration()
    {
        var m = CalibratedAt(90, 10, 12);
        m.SetSteps(5, 5);
        Assert.True(m.Calibrated);
        var r = Settle(m, Pose(90, 10, 12), 90);
        Assert.Equal(0, r.Steer, 6);
        Assert.Equal(0, r.Gas, 6);
        Assert.Equal(0, r.Brake, 6);
    }
}
