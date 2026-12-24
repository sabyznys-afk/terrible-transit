using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Crew;

namespace TerribleTransit.Game.EditModeTests
{
    /// <summary>A03: standing passengers are in the way of walking crew, without ever shutting anybody out.</summary>
    public class CrowdBumpTests
    {
        const float Dt = 0.02f;

        static List<(float x, float z)> One(float x, float z) => new List<(float x, float z)> { (x, z) };

        [Test] public void Walking_Head_On_Stops_At_First_Then_Squeezes_Past_Slowly()
        {
            float leaning = 0f, mx = 0f, mz = 1f;
            CrowdBump.Filter(ref mx, ref mz, 0f, 0f, One(0f, 0.4f), ref leaning, Dt);
            Assert.AreEqual(0f, mz, 1e-5f);
            for (float t = 0f; t < CrowdBump.ShoveAfterSec; t += Dt) { mx = 0f; mz = 1f; CrowdBump.Filter(ref mx, ref mz, 0f, 0f, One(0f, 0.4f), ref leaning, Dt); }
            Assert.AreEqual(CrowdBump.ShoveSpeed, mz, 1e-5f);
        }

        [Test] public void Only_The_Part_Of_The_Step_Into_Them_Is_Stopped()
        {
            float leaning = 0f, mx = 0.6f, mz = 0.8f;
            CrowdBump.Filter(ref mx, ref mz, 0f, 0f, One(0f, 0.4f), ref leaning, Dt);
            Assert.AreEqual(0.6f, mx, 1e-5f); Assert.AreEqual(0f, mz, 1e-5f);
        }

        [Test] public void Walking_Away_Or_Out_Of_Reach_Is_Free_And_Forgets_The_Leaning()
        {
            float leaning = 0.3f, mx = 0f, mz = -1f;
            CrowdBump.Filter(ref mx, ref mz, 0f, 0f, One(0f, 0.4f), ref leaning, Dt);
            Assert.AreEqual(-1f, mz); Assert.AreEqual(0f, leaning);
            mz = 1f;
            CrowdBump.Filter(ref mx, ref mz, 0f, 0f, One(0f, CrowdBump.ReachM + 0.01f), ref leaning, Dt);
            Assert.AreEqual(1f, mz);
        }

        [Test] public void The_Roster_Walks_Slower_Through_A_Passenger_And_Still_Gets_Past()
        {
            var world = new CrewWorld(CrewLayoutJson.Parse(File.ReadAllText("Assets/Layout/city_bus_layout.json")));
            float Walked(bool passenger)
            {
                var roster = new CrewRoster(world); var me = new PlayerId(1); roster.Add(me);
                if (passenger) roster.Riders.Add((CrewRoster.SpawnX, CrewRoster.SpawnZ - 0.6f));
                var arrived = new List<(PlayerId, StationId)>();
                for (int i = 0; i < 100; i++)
                {
                    roster.Wish(me, new CrewInput { MoveZ = -1f });
                    roster.Step(Dt, 0f, 0f, CrewDoors.Moving, _ => null, arrived);
                }
                roster.TryGet(me, out var s);
                return CrewRoster.SpawnZ - s.Z;
            }
            float free = Walked(false), crowded = Walked(true);
            Assert.Greater(free, 1.5f);
            Assert.Less(crowded, free - 0.5f);
            Assert.Greater(crowded, 0.7f, "past the passenger, not stuck on them");
        }
    }
}
