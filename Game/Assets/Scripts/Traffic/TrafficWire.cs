using System;
using System.Collections.Generic;

namespace TerribleTransit.Traffic
{
    /// <summary>
    /// The host's traffic for joining clients: the signal clock and the vehicles nearest the bus, small enough for one
    /// gameplay message. Little-endian. On a single street seven bytes each (positions to a quarter of a metre along and an
    /// eighth across); on a network nine bytes each (place to a quarter of a metre, heading to 1.4 degrees).
    /// </summary>
    public static class TrafficWire
    {
        public const int MaxVehicles = 32, HeaderBytes = 5, VehicleBytes = 7;
        const float FromM = -100f, AlongStep = 0.25f, AcrossStep = 0.125f, SpeedStep = 0.1f;

        public const int MaxRoadVehicles = 27, RoadVehicleBytes = 9;
        const int RoadFlag = 128;

        /// <summary>For a network: the vehicles nearest the place the bus is at.</summary>
        public static byte[] EncodeRoads(TrafficSim sim, float busX, float busZ)
        {
            var near = new List<Vehicle>(sim.Vehicles);
            near.Sort((a, b) =>
            {
                int c = TrafficNet.Distance(a.PosX, a.PosZ, busX, busZ).CompareTo(TrafficNet.Distance(b.PosX, b.PosZ, busX, busZ));
                return c != 0 ? c : a.Id.CompareTo(b.Id);
            });
            int count = Math.Min(near.Count, MaxRoadVehicles);
            var data = new byte[HeaderBytes + count * RoadVehicleBytes];
            Clock(data, sim.Seconds);
            data[4] = (byte)(count | RoadFlag);
            for (int i = 0, at = HeaderBytes; i < count; i++, at += RoadVehicleBytes)
            {
                var v = near[i];
                data[at] = (byte)v.Id; data[at + 1] = (byte)(v.Id >> 8);
                int turn = v.Indicator < 0 ? 1 : v.Indicator > 0 ? 2 : 0;
                data[at + 2] = (byte)((int)v.Kind | (turn << 3) | (v.Overtaking ? 32 : 0) | (v.Crashed ? 64 : 0) | (v.Braking ? 128 : 0));
                Short(data, at + 3, v.PosX); Short(data, at + 5, v.PosZ);
                data[at + 7] = (byte)((int)Math.Round(v.Heading / (2 * Math.PI) * 256) & 255);
                data[at + 8] = (byte)Math.Max(0, Math.Min(255, (int)Math.Round(v.Speed / SpeedStep)));
            }
            return data;
        }

        static void Short(byte[] data, int at, float metres)
        {
            int q = Math.Max(short.MinValue, Math.Min(short.MaxValue, (int)Math.Round(metres / AlongStep)));
            data[at] = (byte)q; data[at + 1] = (byte)(q >> 8);
        }

        static float Metres(byte[] data, int at) => (short)(data[at] | (data[at + 1] << 8)) * AlongStep;

        static void Clock(byte[] data, float seconds)
        {
            var clock = BitConverter.GetBytes(seconds);
            if (!BitConverter.IsLittleEndian) Array.Reverse(clock);
            Array.Copy(clock, data, 4);
        }

        public static byte[] Encode(TrafficSim sim, float busS)
        {
            var near = new List<Vehicle>(sim.Vehicles);
            near.Sort((a, b) => Math.Abs(a.S - busS).CompareTo(Math.Abs(b.S - busS)));
            int count = Math.Min(near.Count, MaxVehicles);
            var data = new byte[HeaderBytes + count * VehicleBytes];
            Clock(data, sim.Seconds);
            data[4] = (byte)count;
            for (int i = 0, at = HeaderBytes; i < count; i++, at += VehicleBytes)
            {
                var v = near[i];
                int along = Math.Max(0, Math.Min(ushort.MaxValue, (int)Math.Round((v.S - FromM) / AlongStep)));
                int across = Math.Max(-127, Math.Min(127, (int)Math.Round(v.X / AcrossStep)));
                data[at] = (byte)v.Id; data[at + 1] = (byte)(v.Id >> 8);
                data[at + 2] = (byte)((int)v.Kind | (v.Direction < 0 ? 8 : 0) | (v.Overtaking ? 16 : 0) | (v.Crashed ? 32 : 0) | (v.Braking ? 64 : 0));
                data[at + 3] = (byte)along; data[at + 4] = (byte)(along >> 8);
                data[at + 5] = (byte)(sbyte)across;
                data[at + 6] = (byte)Math.Max(0, Math.Min(255, (int)Math.Round(v.Speed / SpeedStep)));
            }
            return data;
        }

        /// <summary>False, and nothing changes, when the bytes are not a whole message.</summary>
        public static bool TryApply(byte[] data, TrafficSim sim)
        {
            if (data == null || sim == null || data.Length < HeaderBytes) return false;
            bool roads = sim.Net != null;
            if (((data[4] & RoadFlag) != 0) != roads) return false;
            int count = data[4] & ~RoadFlag, size = roads ? RoadVehicleBytes : VehicleBytes;
            if (count > (roads ? MaxRoadVehicles : MaxVehicles) || data.Length != HeaderBytes + count * size) return false;
            var clock = new byte[4]; Array.Copy(data, clock, 4);
            if (!BitConverter.IsLittleEndian) Array.Reverse(clock);
            float seconds = BitConverter.ToSingle(clock, 0);
            if (float.IsNaN(seconds) || float.IsInfinity(seconds) || seconds < 0f) return false;
            var heard = new List<Vehicle>(count);
            if (roads)
            {
                for (int i = 0, at = HeaderBytes; i < count; i++, at += RoadVehicleBytes)
                {
                    int f = data[at + 2], turn = (f >> 3) & 3;
                    var k = (VehicleKind)(f & 7);
                    if (turn == 3) return false;
                    heard.Add(new Vehicle
                    {
                        Id = data[at] | (data[at + 1] << 8), Kind = k, Spec = VehicleSpec.Of(k), Direction = 1,
                        Indicator = turn == 1 ? -1 : turn == 2 ? 1 : 0, Overtaking = (f & 32) != 0, Crashed = (f & 64) != 0,
                        Accel = (f & 128) != 0 ? -1f : 0f, PosX = Metres(data, at + 3), PosZ = Metres(data, at + 5),
                        Heading = (float)((sbyte)data[at + 7] * (2 * Math.PI) / 256), Speed = data[at + 8] * SpeedStep
                    });
                }
                sim.Hear(seconds, heard);
                return true;
            }
            for (int i = 0, at = HeaderBytes; i < count; i++, at += VehicleBytes)
            {
                int flags = data[at + 2];
                if (flags > 127) return false;
                var kind = (VehicleKind)(flags & 7);
                bool crashed = (flags & 32) != 0;
                heard.Add(new Vehicle
                {
                    Id = data[at] | (data[at + 1] << 8), Kind = kind, Spec = VehicleSpec.Of(kind), Direction = (flags & 8) != 0 ? -1 : 1,
                    Overtaking = (flags & 16) != 0, Crashed = crashed, Accel = (flags & 64) != 0 ? -1f : 0f,
                    S = (data[at + 3] | (data[at + 4] << 8)) * AlongStep + FromM, X = (sbyte)data[at + 5] * AcrossStep, Speed = data[at + 6] * SpeedStep
                });
            }
            sim.Hear(seconds, heard);
            return true;
        }
    }
}
