using System;
using System.Collections.Generic;

namespace TerribleTransit.Traffic
{
    /// <summary>
    /// The host's traffic for joining clients: the signal clock and the vehicles nearest the bus, seven bytes each, small
    /// enough for one gameplay message. Little-endian; positions to a quarter of a metre along and an eighth across.
    /// </summary>
    public static class TrafficWire
    {
        public const int MaxVehicles = 32, HeaderBytes = 5, VehicleBytes = 7;
        const float FromM = -100f, AlongStep = 0.25f, AcrossStep = 0.125f, SpeedStep = 0.1f;

        public static byte[] Encode(TrafficSim sim, float busS)
        {
            var near = new List<Vehicle>(sim.Vehicles);
            near.Sort((a, b) => Math.Abs(a.S - busS).CompareTo(Math.Abs(b.S - busS)));
            int count = Math.Min(near.Count, MaxVehicles);
            var data = new byte[HeaderBytes + count * VehicleBytes];
            var clock = BitConverter.GetBytes(sim.Seconds);
            if (!BitConverter.IsLittleEndian) Array.Reverse(clock);
            Array.Copy(clock, data, 4);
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
            int count = data[4];
            if (count > MaxVehicles || data.Length != HeaderBytes + count * VehicleBytes) return false;
            var clock = new byte[4]; Array.Copy(data, clock, 4);
            if (!BitConverter.IsLittleEndian) Array.Reverse(clock);
            float seconds = BitConverter.ToSingle(clock, 0);
            if (float.IsNaN(seconds) || float.IsInfinity(seconds) || seconds < 0f) return false;
            var heard = new List<Vehicle>(count);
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
