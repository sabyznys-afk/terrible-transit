using System.Collections.Generic;
using TerribleTransit.CityGen;
using TerribleTransit.Passengers;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// Rider segments and demand in the played game: free driving, the fixed lines included. Levels, contracts and the night
    /// shift keep the crowd they are balanced with. Host and offline; a client draws what the host says.
    /// </summary>
    public sealed partial class DemoGame
    {
        /// <summary>A played game has rider segments; automated runs ask for them.</summary>
        public bool RiderSegmentsOn { get; set; }
        /// <summary>PROVISIONAL: the clock hour free driving takes its demand from; the night line has its own.</summary>
        public const float DayDemandHour = 12f, NightDemandHour = 23.5f;

        float _nextRiderWords;

        // NewShift, before the checkpoint is put back
        void StaffRiders(DemoShift shift)
        {
            if (!RiderSegmentsOn || Run != null || shift.Night != null) return;
            var places = new List<PlaceKind>(shift.StopCount);
            for (int i = 0; i < shift.StopCount; i++) places.Add(PlaceOfStop(i));
            bool night = FixedLine != null && FixedLine.Night;
            shift.UseRiders(ShiftSeed, DemandContext.At(night ? NightDemandHour : DayDemandHour), places, FixedLine != null);
            _nextRiderWords = 0f;
            shift.RiderComplained += OnRiderComplained;
        }

        /// <summary>What kind of place a stop of the shift being built stands in.</summary>
        PlaceKind PlaceOfStop(int stop)
        {
            P2 at;
            CityPlan city;
            if (Scenario != null && stop < Scenario.Stops.Count)
            {
                if (Scenario.Planned.Stops[stop].Name == "University") return PlaceKind.University;
                at = Scenario.Stops[stop].Site.At; city = _basePlan;
            }
            else
            {
                if (stop >= _stopDistances.Count) return PlaceKind.Residential;
                var p = RouteScenery.Point(_route, _stopDistances[stop], 0f, 0f, out _);
                at = new P2(p.x, p.z); city = _city != null ? _city.Plan : _basePlan;
            }
            return city?.Masterplan == null ? PlaceKind.Residential : PlaceOf(city.Masterplan.TypeAt(at));
        }

        /// <summary>A district of the city as the demand table knows places.</summary>
        public static PlaceKind PlaceOf(DistrictType district)
        {
            switch (district)
            {
                case DistrictType.Historic: return PlaceKind.CityCentre;
                case DistrictType.Commercial: return PlaceKind.Shopping;
                case DistrictType.Business: return PlaceKind.Business;
                case DistrictType.Industrial: return PlaceKind.Industrial;
                case DistrictType.Waterfront: return PlaceKind.Waterfront;
                default: return PlaceKind.Residential;
            }
        }

        // one spoken complaint at a time
        void OnRiderComplained(RiderComplaint complaint)
        {
            if (Time.time < _nextRiderWords) return;
            _nextRiderWords = Time.time + PeeveGapSeconds;
            Notice = string.Format(_loc.T("passengers.says"), _loc.T(RiderBehaviour.SegmentKey(complaint.Segment)), _loc.T(complaint.LineKey));
            _noticeFor = NoticeSeconds;
        }
    }
}
