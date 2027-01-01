using System;
using System.Collections.Generic;

namespace TerribleTransit.CityGen
{
    /// <summary>One bus as it is driven, metres. The sizes are the game's; the rear axle is assumed, not measured on a model.</summary>
    public readonly struct BusFootprint
    {
        public readonly double HalfLengthM, HalfWidthM;
        /// <summary>How far the rear axle, the point that does not slip sideways, is behind the middle of the body.</summary>
        public readonly double RearAxleM;
        public readonly double WheelbaseM, MaxSteerDeg;

        public BusFootprint(double halfLengthM, double halfWidthM, double rearAxleM, double wheelbaseM, double maxSteerDeg)
        {
            HalfLengthM = halfLengthM; HalfWidthM = halfWidthM; RearAxleM = rearAxleM; WheelbaseM = wheelbaseM; MaxSteerDeg = maxSteerDeg;
        }

        /// <summary>The same bus with room to spare all round.</summary>
        public BusFootprint Grown(double sideM, double endM) => new BusFootprint(HalfLengthM + endM, HalfWidthM + sideM, RearAxleM, WheelbaseM, MaxSteerDeg);
    }

    public readonly struct BodyPose
    {
        public readonly P2 Middle, Heading;
        /// <summary>Metres along the line.</summary>
        public readonly double AtM;
        /// <summary>Front wheel angle the line asks for here, degrees.</summary>
        public readonly double SteerDeg;
        public BodyPose(P2 middle, P2 heading, double atM, double steerDeg) { Middle = middle; Heading = heading; AtM = atM; SteerDeg = steerDeg; }
    }

    /// <summary>
    /// How a bus lies on a line it follows with the middle of its body, the rear axle trailing: the body points from the rear
    /// axle to the middle, so the rear cuts inside a bend and the nose swings wide. Low speed, no tyre slip: a model, and the
    /// same one free driving moves by (<c>BusRouteFollower</c>).
    /// </summary>
    public static class BodyTrack
    {
        public const double StepM = 0.5, AlongBodyM = 1.4;

        public static List<BodyPose> Trace(Path2 path, BusFootprint bus, double stepM = StepM)
        {
            var poses = new List<BodyPose>();
            if (!(path.Length > 0 && path.Length < 1e7)) return poses;
            var first = path.At(0, out var way);
            double a = Math.Max(0.1, bus.RearAxleM);
            var rear = first - way.Normalized * a;
            var heading = way.Normalized;
            for (double s = 0; ; s += stepM)
            {
                double at = Math.Min(s, path.Length);
                var middle = path.At(at, out _);
                var next = (middle - rear).Normalized;
                var moved = middle - next * a;
                double rolled = P2.Distance(moved, rear);
                double turned = Math.Atan2(next.X * heading.Z - next.Z * heading.X, P2.Dot(next, heading));
                double steer = rolled > 1e-3 ? Math.Atan(bus.WheelbaseM * Math.Abs(turned) / rolled) * 180 / Math.PI : 0;
                rear = moved; heading = next;
                poses.Add(new BodyPose(middle, heading, at, steer));
                if (at >= path.Length) return poses;
            }
        }

        /// <summary>Points round the body's outline, as offsets (right, forward) from its middle: the four corners first, which
        /// are what usually leaves the road.</summary>
        public static List<(double Right, double Forward)> Outline(BusFootprint bus)
        {
            double w = bus.HalfWidthM, l = bus.HalfLengthM;
            var points = new List<(double, double)> { (-w, l), (w, l), (-w, -l), (w, -l) };
            int parts = Math.Max(2, (int)Math.Ceiling(2 * l / AlongBodyM));
            for (int i = 1; i < parts; i++)
            {
                double forward = -l + 2 * l * i / parts;
                points.Add((-w, forward));
                points.Add((w, forward));
            }
            points.Add((0, l));
            points.Add((0, -l));
            return points;
        }

        public static P2 At(in BodyPose pose, double right, double forward) => pose.Middle + pose.Heading.Right * right + pose.Heading * forward;

        /// <summary>The furthest any part of the body gets off the carriageway on this line, and where.</summary>
        public static double OffCarriageway(Path2 line, BusFootprint bus, Carriageway road, out double atM, double stopAtM = double.MaxValue)
        {
            var outline = Outline(bus);
            double worst = 0; atM = 0;
            foreach (var pose in Trace(line, bus))
                foreach (var (right, forward) in outline)
                {
                    double off = road.Outside(At(pose, right, forward));
                    if (off <= worst) continue;
                    worst = off; atM = pose.AtM;
                    if (worst > stopAtM) return worst;
                }
            return worst;
        }
    }
}
