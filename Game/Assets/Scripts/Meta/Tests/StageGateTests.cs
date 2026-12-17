using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using TerribleTransit.Game;
using TerribleTransit.TestSupport;

namespace TerribleTransit.Meta.Tests
{
    public class StageGateTests
    {
        // stage, shifts, cash in stage, last shifts' stars, moves up
        private static readonly object[] Cases =
        {
            new object[] { 0, 7, 1200, "2,2,2,1,1", true },
            new object[] { 0, 6, 1200, "5,5,5,5,5", false },
            new object[] { 0, 7, 1199, "5,5,5,5,5", false },
            new object[] { 0, 7, 1200, "2,2,1,1,1", false },
            new object[] { 0, 7, 1200, "5,5,5,5", false },
            new object[] { 0, 7, 1200, "5,5,5,1,1,1", false },
            new object[] { 1, 12, 5000, "3,1,3,1,3", true },
            new object[] { 1, 11, 5000, "3,3,3,3,3", false },
            new object[] { 1, 12, 4999, "3,3,3,3,3", false },
            new object[] { 1, 12, 5000, "3,3,2,2,2", false },
            new object[] { 2, 13, 12000, "3,3,3,1,1", true },
            new object[] { 2, 12, 12000, "5,5,5,5,5", false },
            new object[] { 2, 13, 11999, "5,5,5,5,5", false },
            new object[] { 3, 1000, 1000000, "5,5,5,5,5", false },
            new object[] { -1, 1000, 1000000, "5,5,5,5,5", false },
        };

        [TestCaseSource(nameof(Cases))]
        public void Gate_Table(int stage, int shifts, int cash, string stars, bool up)
        {
            var recent = new List<int>(Array.ConvertAll(stars.Split(','), int.Parse));
            Assert.AreEqual(up, StageGates.CanAdvance(stage, shifts, cash, recent));
        }

        [Test]
        public void The_Gates_Repeat_The_Balance_Data_File()
        {
            var json = File.ReadAllText(FindUpwards(Path.Combine("Tools", "Simulation", "economy_tables.json")));
            var rows = Regex.Matches(json, "\"name\": \"S\\d\",\\s*\"shifts\": (\\d+),\\s*\"income\": (\\d+),\\s*\"gate\": (\\d+),\\s*\"need\": (\\d+)");
            Assert.AreEqual(StageGates.Count, rows.Count, "every stage of the file was read");
            for (int i = 0; i < rows.Count; i++)
            {
                var gate = StageGates.Get(i);
                Assert.AreEqual(int.Parse(rows[i].Groups[1].Value), gate.MinShifts, "shifts, stage " + i);
                Assert.AreEqual(int.Parse(rows[i].Groups[2].Value), gate.Income, "income, stage " + i);
                Assert.AreEqual(int.Parse(rows[i].Groups[3].Value), gate.CashGate, "cash gate, stage " + i);
                Assert.AreEqual(int.Parse(rows[i].Groups[4].Value), gate.StarsNeeded, "stars, stage " + i);
            }
        }

        [Test]
        public void The_Gates_Agree_With_The_Game_Over_Random_Careers()
        {
            Assert.AreEqual(Progression.Stages.Length, StageGates.Count);
            var random = SeededRng.Create(77);
            var promotions = new int[StageGates.Count];
            for (int career = 0; career < 300; career++)
            {
                var company = new Company();
                for (int shift = 0; shift < 80; shift++)
                {
                    int stage = company.Stage, stars = random.Next(1, 6), cash = random.Next(0, 1500);
                    int shifts = company.Shifts + 1, money = company.Cash + cash;
                    var recent = new List<int>(company.Recent) { stars };
                    bool expected = StageGates.CanAdvance(stage, shifts, money, recent);
                    Assert.AreEqual(expected, company.Record(stars, cash), "career " + career + " shift " + shift);
                    if (expected) promotions[stage]++;
                }
            }
            for (int i = 0; i < StageGates.Count - 1; i++) Assert.Greater(promotions[i], 0, "stage " + i + " was never passed");
        }

        private static string FindUpwards(string relative)
        {
            foreach (var start in new[] { Directory.GetCurrentDirectory(), AppDomain.CurrentDomain.BaseDirectory, TestContext.CurrentContext.TestDirectory })
                for (var dir = new DirectoryInfo(start); dir != null; dir = dir.Parent)
                {
                    var path = Path.Combine(dir.FullName, relative);
                    if (File.Exists(path)) return path;
                }
            Assert.Fail("not found: " + relative);
            return null;
        }
    }
}
