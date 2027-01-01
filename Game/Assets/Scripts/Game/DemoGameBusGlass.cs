using System;
using TerribleTransit.Audio;
using TerribleTransit.Glass;
using TerribleTransit.Sim;
using UnityEngine;

namespace TerribleTransit.Game
{
    public sealed partial class ShiftView
    {
        /// <summary>Faults from crash damage. Not sent: every machine works them out from the zones it has.</summary>
        public BusFault BodyFaults;
    }

    /// <summary>
    /// The bus's own glass breaking, as seen and heard: a tick when a pane cracks, and when it shatters fragments into the cabin
    /// (riding with the bus) and on to the road, gone after a while. Every machine does it from the panes it has, so clients see
    /// what the host sees. The panes themselves are drawn by <see cref="BusDamageView"/>.
    /// </summary>
    public sealed partial class DemoGame
    {
        public const float BusGlassSeconds = 30f;
        public const int CabinGlassPieces = 200, RoadGlassPieces = 240;

        /// <summary>The fragments lying in the cabin and on the road; null until a window of this bus has cracked.</summary>
        public GlassShards CabinGlass { get; private set; }
        public GlassShards RoadGlass { get; private set; }
        /// <summary>Panes seen to shatter since this bus was spawned.</summary>
        public int BusPanesShattered { get; private set; }

        readonly PaneStage[] _paneHeard = new PaneStage[BusGlazing.PaneCount];

        // SpawnBus: the old pools went with the old world
        void NewBusGlass()
        {
            Array.Clear(_paneHeard, 0, _paneHeard.Length);
            CabinGlass = RoadGlass = null;
            BusPanesShattered = 0;
        }

        // after the panes are drawn
        void TickBusGlass(bool news)
        {
            View.BodyFaults = BodyDamage.Faults;
            BusArt.LightsFlicker = (View.BodyFaults & BusFault.Electrical) != 0;
            BusArt.SteadyLamps = Settings.ReducedMotion;
            bool cracked = false, any = false;
            Vector3 where = default;
            for (int i = 0; i < BusGlazing.PaneCount; i++)
            {
                var stage = BodyDamage.Pane(i);
                var was = _paneHeard[i];
                _paneHeard[i] = stage;
                any |= stage == PaneStage.Shattered;
                if (!news || !GlassOn || stage <= was || !BusArt.Damage.PaneFrame(BodyDamage.Glazing, i, out var centre, out var outward, out var size)) continue;
                EnsureBusGlass();
                if (stage == PaneStage.Shattered) ShatterBusPane(centre, outward, size);
                else { cracked = true; where = centre; }
            }
            if (cracked) CabinGlass.Crack(where);
            if (!any && CabinGlass != null) CabinGlass.Clear();          // mended: the cabin is swept
        }

        void EnsureBusGlass()
        {
            float volume = Audio == null || Audio.Paused ? 0f : Audio.Volume(AudioBusId.Sfx) * Audio.Volume(AudioBusId.Master);
            if (CabinGlass == null)
            {
                CabinGlass = GlassShards.Create(BusVisual, CabinGlassPieces, true);
                CabinGlass.Lifetime = BusGlassSeconds;
                CabinGlass.Walls = new Vector2(CrewWorld.Layout.halfWidth - 0.04f, CrewWorld.Layout.halfLength - 0.04f);
            }
            if (RoadGlass == null)
            {
                RoadGlass = GlassShards.Create(_world.transform, RoadGlassPieces);
                RoadGlass.Lifetime = BusGlassSeconds;
            }
            CabinGlass.Volume = RoadGlass.Volume = volume;
        }

        void ShatterBusPane(Vector3 centre, Vector3 outward, Vector2 size)
        {
            // the blow comes from outside: most of the pane goes in
            CabinGlass.Burst(centre - outward * 0.08f, Quaternion.LookRotation(-outward), size, -outward * 1.8f, CrewWorld.Layout.floorY, 0.6f);
            var away = BusVisual.TransformDirection(outward);
            var at = BusVisual.TransformPoint(centre + outward * 0.12f);
            float floor = _city != null ? _city.Ground.Height(at.x, at.z) : BusVisual.position.y;
            var push = away * 1.2f + BusVisual.forward * (View.SpeedKph / 3.6f * 0.5f);
            RoadGlass.Volume = 0f;                                        // one smash, not two
            RoadGlass.Burst(at, Quaternion.LookRotation(away), size, push, floor, 0.4f);
            BusPanesShattered++;
        }
    }
}
