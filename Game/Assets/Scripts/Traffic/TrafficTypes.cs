using System;
using System.Collections.Generic;

namespace TerribleTransit.Traffic
{
    public enum VehicleKind { SmallCar, Sedan, Suv, Van, Delivery, Truck, Service, Emergency }

    public enum TrafficDensity { Quiet, Normal, Rush, Night, Event }

    public enum SignalColour { Green, Amber, Red }

    /// <summary>Size and temper of one kind of vehicle. Metres, metres per second, metres per second squared. Modelled, not measured.</summary>
    public readonly struct VehicleSpec
    {
        public readonly float Length, Width, Height, TopSpeed, Accel, ComfortBrake, HeadwaySeconds;

        public VehicleSpec(float length, float width, float height, float topSpeed, float accel, float brake, float headway)
        {
            Length = length; Width = width; Height = height; TopSpeed = topSpeed; Accel = accel; ComfortBrake = brake; HeadwaySeconds = headway;
        }

        public static VehicleSpec Of(VehicleKind kind)
        {
            switch (kind)
            {
                case VehicleKind.SmallCar: return new VehicleSpec(3.6f, 1.65f, 1.5f, 12.5f, 2.2f, 2.8f, 1.3f);
                case VehicleKind.Sedan: return new VehicleSpec(4.6f, 1.82f, 1.45f, 13.4f, 2.4f, 2.8f, 1.4f);
                case VehicleKind.Suv: return new VehicleSpec(4.7f, 1.95f, 1.75f, 12.9f, 2.0f, 2.6f, 1.5f);
                case VehicleKind.Van: return new VehicleSpec(5.2f, 2.0f, 2.3f, 12f, 1.6f, 2.4f, 1.6f);
                case VehicleKind.Delivery: return new VehicleSpec(6.4f, 2.15f, 2.8f, 11f, 1.3f, 2.2f, 1.8f);
                case VehicleKind.Truck: return new VehicleSpec(8.5f, 2.4f, 3.3f, 10.5f, 0.9f, 2.0f, 2.1f);
                case VehicleKind.Service: return new VehicleSpec(5.6f, 2.1f, 2.4f, 10f, 1.4f, 2.2f, 1.8f);
                default: return new VehicleSpec(5.4f, 2.05f, 2.4f, 16f, 2.6f, 3.2f, 1.2f);
            }
        }
    }

    /// <summary>
    /// One vehicle. On a single street the frame is the route's: <see cref="S"/> metres along it to the vehicle's middle,
    /// <see cref="X"/> metres right of the middle of the street, and <see cref="Direction"/> is +1 the way the bus goes and -1
    /// the other way. On a <see cref="TrafficNet"/> the frame is its arc's, in the order of travel, and Direction is always +1.
    /// </summary>
    public sealed class Vehicle
    {
        public int Id;
        public VehicleKind Kind;
        public VehicleSpec Spec;
        public int Direction;
        public float S, X;
        /// <summary>Speed in its own direction of travel, never negative.</summary>
        public float Speed;
        public float Accel;
        /// <summary>This driver's share of the top speed.</summary>
        public float Keenness;
        public bool Overtaking, Crashed;
        public float CrashedSeconds, WaitedSeconds;
        public bool Braking => !Crashed && (Accel < -0.8f || Speed < 0.2f);

        /// <summary>On a network: the arc it is on (-1 for a client's copy) and the one it takes after the junction. S beyond
        /// the arc's length is in the junction.</summary>
        public int Arc = -1, Next = -1;
        /// <summary>The junction it has been let into, and the movement it was let in for.</summary>
        public int GrantNode = -1, GrantIn, GrantOut;
        public float ArrivedAt = -1f;
        /// <summary>On a network: the place on the ground and the heading, radians from +z towards +x.</summary>
        public float PosX, PosZ, Heading;
        /// <summary>The way it turns at the junction ahead: -1 left, 0 straight on, +1 right.</summary>
        public int Turn;
        /// <summary>The indicator it shows for that: as Turn, only once the junction is near.</summary>
        public int Indicator;

        public float Front => S + Direction * Spec.Length * 0.5f;
        public float Rear => S - Direction * Spec.Length * 0.5f;
    }

    /// <summary>The bus as traffic sees it, in the route's frame.</summary>
    public struct TrafficBus
    {
        /// <summary><see cref="Speed"/> is the part along the route: negative when it rolls back or drives the other way.</summary>
        public float S, X, Speed, Length, Width;
        /// <summary>Heading against the route's, radians, positive turned to the right. A free-driving bus can stand any way.</summary>
        public float Yaw;
        /// <summary>On a network: where it is and which way it faces (radians from +z towards +x); Speed is along that.</summary>
        public float PosX, PosZ, Heading;
        /// <summary>The room it takes along the route and across it.</summary>
        public float Along => Math.Abs((float)Math.Cos(Yaw)) * Length + Math.Abs((float)Math.Sin(Yaw)) * Width;
        public float Across => Math.Abs((float)Math.Sin(Yaw)) * Length + Math.Abs((float)Math.Cos(Yaw)) * Width;
        /// <summary>
        /// False while nobody is at the wheel: the automatic drive does not look for cars, so none is put in its lane ahead.
        /// </summary>
        public bool CanAvoid;
    }

    /// <summary>A stop line with a signal, for one direction of travel. Lines of one junction share a phase.</summary>
    public struct StopLine
    {
        public float S;
        public int Direction, Junction;
    }

    /// <summary>A part of one lane that cannot be driven: an accident or roadworks.</summary>
    public struct LaneBlock
    {
        public float From, To;
        public int Direction;
        /// <summary>On a network: the arc it closes part of, From and To metres along it.</summary>
        public int Arc;
    }

    public enum BusZone { Front, Rear, Left, Right }

    public struct BusContact
    {
        public int VehicleId;
        public VehicleKind Kind;
        public BusZone Zone;
        /// <summary>Speed at which the two met, metres per second.</summary>
        public float ClosingSpeed;
    }

    /// <summary>A fixed-time signal: the route's green, then the cross street's.</summary>
    public static class SignalPlan
    {
        public const float GreenSeconds = 24f, AmberSeconds = 3f, AllRedSeconds = 2f, CrossSeconds = 16f;
        public const float CycleSeconds = GreenSeconds + AmberSeconds + AllRedSeconds + CrossSeconds + AllRedSeconds;
        const float OffsetSeconds = 17f;

        /// <summary>The cross street's lamps: green while the main street has its long red.</summary>
        public static SignalColour Cross(int junction, float seconds)
        {
            float t = (seconds + junction * OffsetSeconds) % CycleSeconds;
            if (t < 0f) t += CycleSeconds;
            t -= GreenSeconds + AmberSeconds + AllRedSeconds;
            if (t < 0f || t >= CrossSeconds) return SignalColour.Red;
            return t < CrossSeconds - AmberSeconds ? SignalColour.Green : SignalColour.Amber;
        }

        public static SignalColour At(int junction, float seconds)
        {
            float t = (seconds + junction * OffsetSeconds) % CycleSeconds;
            if (t < 0f) t += CycleSeconds;
            if (t < GreenSeconds) return SignalColour.Green;
            return t < GreenSeconds + AmberSeconds ? SignalColour.Amber : SignalColour.Red;
        }

        /// <summary>
        /// Stop lines from the places of the signal poles beside the route. A pole stands on the side of the traffic it
        /// faces; poles within <paramref name="junctionM"/> of each other along the route are one junction.
        /// </summary>
        public static List<StopLine> FromPoles(IEnumerable<(float s, float x)> poles, float junctionM = 45f)
        {
            var sorted = new List<(float s, float x)>(poles);
            sorted.Sort((a, b) => a.s.CompareTo(b.s));
            var lines = new List<StopLine>();
            int junction = -1;
            float last = float.NegativeInfinity;
            foreach (var p in sorted)
            {
                if (p.s - last > junctionM) junction++;
                last = p.s;
                int direction = p.x >= 0f ? 1 : -1;
                if (lines.Exists(l => l.Junction == junction && l.Direction == direction)) continue;
                lines.Add(new StopLine { S = p.s, Direction = direction, Junction = junction });
            }
            return lines;
        }
    }

    public static class Densities
    {
        /// <summary>Vehicles wanted per kilometre of one lane.</summary>
        public static float PerKm(TrafficDensity density)
        {
            switch (density)
            {
                case TrafficDensity.Quiet: return 6f;
                case TrafficDensity.Night: return 4f;
                case TrafficDensity.Rush: return 32f;
                case TrafficDensity.Event: return 42f;
                default: return 16f;
            }
        }

        /// <summary>The density for an hour of the day, 0 to 24.</summary>
        public static TrafficDensity ForHour(float hour)
        {
            if (hour >= 22f || hour < 5.5f) return TrafficDensity.Night;
            if ((hour >= 7f && hour < 9f) || (hour >= 16f && hour < 18.5f)) return TrafficDensity.Rush;
            return hour >= 20f ? TrafficDensity.Quiet : TrafficDensity.Normal;
        }

        public static VehicleKind Pick(Random random, TrafficDensity density)
        {
            // weights: small, sedan, suv, van, delivery, truck, service, emergency
            var w = density == TrafficDensity.Night
                ? new[] { 24, 34, 18, 6, 4, 8, 3, 3 }
                : new[] { 24, 30, 18, 11, 8, 5, 3, 1 };
            int total = 0;
            foreach (int v in w) total += v;
            int roll = random.Next(total);
            for (int i = 0; i < w.Length; i++)
                if ((roll -= w[i]) < 0) return (VehicleKind)i;
            return VehicleKind.Sedan;
        }
    }
}
