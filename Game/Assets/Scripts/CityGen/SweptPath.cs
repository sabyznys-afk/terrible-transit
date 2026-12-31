using System;
using System.Collections.Generic;

namespace TerribleTransit.CityGen
{
    /// <summary>
    /// A rigid bus as the swept path sees it, metres. Lengths and widths are the layout files', front axles the bus models',
    /// wheelbases and full lock the handling profiles'. A tag axle is left out. The city bus's drawn drive axle stands
    /// 0.95 m behind its handling wheelbase; the handling one is used here.
    /// </summary>
    public readonly struct SweptBus
    {
        public readonly string Id;
        public readonly double WheelbaseM, FrontOverhangM, RearOverhangM, WidthM, MaxSteerDeg;

        public SweptBus(string id, double wheelbaseM, double frontOverhangM, double rearOverhangM, double widthM, double maxSteerDeg)
        {
            Id = id; WheelbaseM = wheelbaseM; FrontOverhangM = frontOverhangM; RearOverhangM = rearOverhangM;
            WidthM = widthM; MaxSteerDeg = maxSteerDeg;
        }

        public double LengthM => FrontOverhangM + WheelbaseM + RearOverhangM;

        public static readonly SweptBus Minibus = new SweptBus("minibus", 3.6, 3.05, 1.55, 2.45, 36);
        public static readonly SweptBus City = new SweptBus("city", 7.4, 2.85, 4.25, 2.55, 32);
        public static readonly SweptBus Regional = new SweptBus("regional", 6.0, 2.4, 2.6, 2.5, 28);
        public static readonly SweptBus Highway = new SweptBus("highway", 7.0, 2.6, 3.4, 2.55, 26);
        public static readonly SweptBus Party = new SweptBus("party", 6.0, 2.5, 3.0, 2.5, 30);
        public static IReadOnlyList<SweptBus> All => new[] { Minibus, City, Regional, Highway, Party };
    }

    /// <summary>Where the bus is at one step: its two axles' middles and the way its body points.</summary>
    public readonly struct SweptPose
    {
        public readonly P2 FrontAxle, RearAxle, Heading;
        public SweptPose(P2 front, P2 rear, P2 heading) { FrontAxle = front; RearAxle = rear; Heading = heading; }
    }

    public sealed class SweptReport
    {
        public SweptBus Bus;
        /// <summary>How far the rear axle runs inside the line the front axle follows.</summary>
        public double OffTrackingM;
        /// <summary>The most front-wheel angle the line asks for.</summary>
        public double SteerDeg;
        /// <summary>The widest strip, across the line, that the body covers at one moment.</summary>
        public double SweptWidthM;
        /// <summary>How far any part of the body goes beyond the street's middle, into the other direction's lane.</summary>
        public double OncomingM;
        /// <summary>Least room to the kerb, negative beyond it: for the wheels, and for the body that may overhang.</summary>
        public double WheelKerbM = double.PositiveInfinity, BodyKerbM = double.PositiveInfinity;
        /// <summary>Metres along the line where the wheels come nearest to the kerb, or cross it furthest.</summary>
        public double WorstAtM;

        public bool Steers => SteerDeg <= Bus.MaxSteerDeg + 1;     // a bend drawn in chords reads up to a degree high
        public bool WheelsStayOnRoad => WheelKerbM >= 0;
        public bool KeepsToItsLane => OncomingM <= 0.01;
        /// <summary>Some of the body, overhang included, reaches into a building (only where buildings were given).</summary>
        public bool IntoBuilding;
        public bool BodyStaysOnRoad => BodyKerbM >= 0;
        /// <summary>Wheels and body inside the kerbs, in its own lane, clear of buildings, within the bus's lock.</summary>
        public bool Passes => Steers && WheelsStayOnRoad && BodyStaysOnRoad && KeepsToItsLane && !IntoBuilding;

        public override string ToString() =>
            $"{Bus.Id}: off-track {OffTrackingM:0.00} m, steer {SteerDeg:0.0} of {Bus.MaxSteerDeg:0} deg, swept {SweptWidthM:0.00} m, " +
            $"oncoming {OncomingM:0.00} m, wheels to kerb {WheelKerbM:0.00} m, body to kerb {BodyKerbM:0.00} m";
    }

    /// <summary>
    /// The swept path of a turning bus: the front axle's middle follows the line and the rear axle trails it, so the body
    /// cuts in on the inside of a bend and its tail swings out. Low speed, no tyre slip: a model, not a measurement.
    /// </summary>
    public static class SweptPath
    {
        public const double StepM = 0.25;
        const double BoxEveryM = 0.75, WheelInsetM = 0.15;
        const int BodyPoints = 9;

        /// <summary>The bus's places along the line, one every <see cref="StepM"/>; empty for a line without length.</summary>
        public static List<SweptPose> Trace(IReadOnlyList<P2> line, SweptBus bus)
        {
            var poses = new List<SweptPose>();
            if (line == null || line.Count < 2) return poses;
            var path = new Path2(line);
            if (!(path.Length > 0 && path.Length < 1e7)) return poses;
            var start = path.At(0, out var way);
            var rear = start - way.Normalized * bus.WheelbaseM;
            for (double s = 0; ; s += StepM)
            {
                double at = Math.Min(s, path.Length);
                var front = path.At(at, out _);
                var heading = (front - rear).Normalized;
                rear = front - heading * bus.WheelbaseM;
                poses.Add(new SweptPose(front, rear, heading));
                if (at >= path.Length) return poses;
            }
        }

        /// <param name="kerb">Metres from a point to the kerb, negative on the pavement; null leaves the kerb out.</param>
        /// <param name="laneOffsetM">How far right of the street's middle the line runs.</param>
        public static SweptReport Analyse(IReadOnlyList<P2> line, SweptBus bus, Func<P2, double> kerb = null,
                                          double laneOffsetM = CityGenerator.StreetOffsetFromRoute, Func<P2, bool> building = null)
        {
            var report = new SweptReport { Bus = bus };
            var poses = Trace(line, bus);
            if (poses.Count == 0) return report;
            var path = new Path2(line);
            var tangents = new P2[poses.Count];
            for (int i = 0; i < poses.Count; i++)
            {
                path.At(Math.Min(i * StepM, path.Length), out var t);
                tangents[i] = t.Normalized;
            }
            int back = (int)((bus.WheelbaseM + bus.RearOverhangM + 8) / StepM), ahead = (int)((bus.WheelbaseM + bus.FrontOverhangM + 5) / StepM);

            // the line's sample nearest a point, among those beside the bus: a route may cross itself further on
            int Nearest(P2 p, int i)
            {
                int best = i;
                double near = double.MaxValue;
                for (int j = Math.Max(0, i - back), to = Math.Min(poses.Count - 1, i + ahead); j <= to; j++)
                {
                    var d = p - poses[j].FrontAxle;
                    double square = P2.Dot(d, d);
                    if (square < near) { near = square; best = j; }
                }
                return best;
            }

            for (int i = 0; i < poses.Count; i++)
            {
                var pose = poses[i];
                double cos = Math.Max(-1, Math.Min(1, P2.Dot(tangents[i], pose.Heading)));
                report.SteerDeg = Math.Max(report.SteerDeg, Math.Acos(cos) * 180 / Math.PI);
                int beside = Nearest(pose.RearAxle, i);
                if (beside > 0)     // before the start there is no line to be off
                    report.OffTrackingM = Math.Max(report.OffTrackingM, Math.Abs(P2.Dot(pose.RearAxle - poses[beside].FrontAxle, tangents[beside].Right)));

                var right = pose.Heading.Right;
                double half = bus.WidthM * 0.5, low = double.MaxValue, high = double.MinValue;
                for (int k = 0; k < BodyPoints; k++)
                {
                    var on = pose.RearAxle + pose.Heading * (-bus.RearOverhangM + bus.LengthM * k / (BodyPoints - 1));
                    for (int side = -1; side <= 1; side += 2)
                    {
                        var p = on + right * (side * half);
                        int j = Nearest(p, i);
                        double lateral = P2.Dot(p - poses[j].FrontAxle, tangents[j].Right);
                        low = Math.Min(low, lateral); high = Math.Max(high, lateral);
                        if (kerb != null) report.BodyKerbM = Math.Min(report.BodyKerbM, kerb(p));
                        if (building != null && building(p)) report.IntoBuilding = true;
                    }
                }
                report.SweptWidthM = Math.Max(report.SweptWidthM, high - low);
                report.OncomingM = Math.Max(report.OncomingM, -low - laneOffsetM);

                if (kerb == null) continue;
                for (int w = 0; w < 4; w++)
                {
                    var wheel = (w < 2 ? pose.FrontAxle : pose.RearAxle) + right * (((w & 1) == 0 ? -1 : 1) * (half - WheelInsetM));
                    double room = kerb(wheel);
                    if (room < report.WheelKerbM) { report.WheelKerbM = room; report.WorstAtM = i * StepM; }
                }
            }
            return report;
        }

        /// <summary>
        /// A test for <see cref="PlannerOptions.PathFree"/> that moves the body as it really sweeps, not centred on the line.
        /// </summary>
        /// <param name="boxFree">Whether a box touches nothing: centre, half width, half length, yaw in radians from +z to +x.</param>
        public static Func<IReadOnlyList<P2>, bool> PathFree(SweptBus bus, Func<P2, double, double, double, bool> boxFree, double sideRoomM = 0.3)
        {
            if (boxFree == null) throw new ArgumentNullException(nameof(boxFree));
            return line =>
            {
                if (line.Count < 2) return true;
                var poses = Trace(line, bus);
                if (poses.Count == 0) return false;
                int every = (int)(BoxEveryM / StepM);
                for (int i = 0; i < poses.Count; i = i == poses.Count - 1 ? poses.Count : Math.Min(poses.Count - 1, i + every))
                {
                    var pose = poses[i];
                    var centre = pose.RearAxle + pose.Heading * (bus.LengthM * 0.5 - bus.RearOverhangM);
                    if (!boxFree(centre, bus.WidthM * 0.5 + sideRoomM, bus.LengthM * 0.5, Math.Atan2(pose.Heading.X, pose.Heading.Z))) return false;
                }
                return true;
            };
        }
    }
}
