using NUnit.Framework;
using TerribleTransit.Stations;

namespace TerribleTransit.Game.EditModeTests
{
    /// <summary>J11: each damage and comic moment is reported once, when it starts.</summary>
    public class VfxMomentsTests
    {
        static ShiftView Quiet() => new ShiftView { Tyres = 100f };

        static void Once(System.Action<ShiftView> happen, string effect)
        {
            var reader = new VfxMoments(); var v = Quiet();
            CollectionAssert.IsEmpty(reader.Read(v, 0));
            happen(v);
            CollectionAssert.AreEqual(new[] { effect }, reader.Read(v, 0));
            CollectionAssert.IsEmpty(reader.Read(v, 0));
        }

        [Test] public void Each_Change_Of_The_View_Shows_Its_Effect_Once()
        {
            Once(v => { v.RoadHits = 1; v.LastHitKind = (byte)ShiftEventKind.Pothole; }, VfxMoments.RoadHit);
            Once(v => v.FuseBlown = true, VfxMoments.FuseBlows);
            Once(v => v.Tyres = 0f, VfxMoments.TyreBursts);
            Once(v => v.Overheating = true, VfxMoments.SteamVents);
            Once(v => v.RoofLost = 1, VfxMoments.LuggageLost);
            Once(v => v.Door = DoorState.Jammed, VfxMoments.DoorJams);
            Once(v => v.Tumbles = 1, VfxMoments.RiderFalls);
            Once(v => { v.BagKnocks = 1; v.Tumbles = 1; }, VfxMoments.BagHits);
            Once(v => v.Broken = (byte)(1 << (int)TerribleTransit.Sim.BusSystem.Lights), VfxMoments.LightsFail);
        }

        [Test] public void A_Case_Coming_Down_Splats_And_A_Reset_Starts_Quietly()
        {
            var reader = new VfxMoments(); var v = Quiet();
            reader.Read(v, 0);
            CollectionAssert.IsEmpty(reader.Read(v, 1));
            CollectionAssert.AreEqual(new[] { VfxMoments.BagLands }, reader.Read(v, 0));
            reader.Reset(); v.FuseBlown = true;
            CollectionAssert.IsEmpty(reader.Read(v, 0));
        }
    }
}
