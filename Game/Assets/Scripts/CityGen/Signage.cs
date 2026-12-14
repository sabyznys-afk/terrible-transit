using System;
using System.Collections.Generic;

namespace TerribleTransit.CityGen
{
    public enum SignKind
    {
        SpeedLimit, PriorityRoad, Stop, GiveWay, NoEntry, OneWay, Parking, PedestrianCrossing, Direction, Warning,
        Roadworks, StreetName, ShopFront, StopFlag, Timetable, RouteBoard, AdPanel, Wayfinder,
    }

    /// <summary>One catalogue row: what a kind of sign looks like and where it goes.</summary>
    public sealed class SignType
    {
        public SignKind Kind;
        /// <summary>Plate size and the height of its lower edge. Zero width or height: sized from the text.</summary>
        public float Width, Height, Bottom;
        public int Background, Ink, Accent;
        /// <summary>Districts it appears in; null means all.</summary>
        public DistrictType[] Districts;
        public string Rule;
        /// <summary>Beyond this the sign need not be drawn at all.</summary>
        public float MaxViewM;
    }

    /// <summary>
    /// One sign. Its local frame has the viewer's side at -z (as a building front), x to the viewer's right; At and Yaw
    /// place that frame, Width runs along x and Depth along z.
    /// </summary>
    public sealed class SignSpec
    {
        public SignKind Kind;
        public P2 At;
        public double Yaw, BaseY;
        public float Width, Height, Bottom, Depth = 0.12f;
        /// <summary>Lines are separated by '\n'.</summary>
        public string Text, Text2;
        /// <summary>Per kind: speed limit, warning pictogram, post flags, highlighted stop.</summary>
        public int Value;
        public int Background, Ink;
        /// <summary>Shop fronts: who trades here, whether the board carries the icon, and what hangs about it.</summary>
        public Business Business;
        public bool Icon;
        public List<ShopPart> Parts;

        /// <summary>Ground projection of everything the sign draws.</summary>
        public OBB Footprint
        {
            get
            {
                if (Parts == null) return new OBB(At, Width, Depth, Yaw);
                float x0 = -Width * 0.5f, x1 = Width * 0.5f, z0 = -Depth * 0.5f, z1 = Depth * 0.5f;
                foreach (var part in Parts)
                {
                    Signage.Extent(part, out float a, out float b, out float c, out float d);
                    x0 = Math.Min(x0, a); x1 = Math.Max(x1, b); z0 = Math.Min(z0, c); z1 = Math.Max(z1, d);
                }
                var box = new OBB(At, 1, 1, Yaw);
                return new OBB(At + box.AxisX * ((x0 + x1) * 0.5) + box.AxisZ * ((z0 + z1) * 0.5), x1 - x0, z1 - z0, Yaw);
            }
        }
        /// <summary>The direction the front of the sign looks.</summary>
        public P2 Facing => new OBB(At, 1, 1, Yaw).AxisZ * -1;
    }

    /// <summary>
    /// Signs and wayfinding for a <see cref="CityPlan"/>: road signs, street names, shop fascias, stop furniture and
    /// advertising. <see cref="Plan"/> only reads the city (its hash is untouched); everything comes from the city seed
    /// and positions. All brands and campaigns are invented.
    /// </summary>
    public static partial class Signage
    {
        static SignType T(SignKind kind, float w, float h, float bottom, int back, int ink, int accent, float view, string rule,
                          params DistrictType[] districts) => new SignType
        {
            Kind = kind, Width = w, Height = h, Bottom = bottom, Background = back, Ink = ink, Accent = accent, MaxViewM = view,
            Rule = rule, Districts = districts.Length == 0 ? null : districts
        };

        static readonly SignType[] Types =
        {
            T(SignKind.SpeedLimit, 0.7f, 0.7f, 2.1f, Palette.Cream, Palette.Charcoal, Palette.BrickRed, 160, "right kerb, facing traffic, every 240 m on main roads and at street entries"),
            T(SignKind.PriorityRoad, 0.7f, 0.7f, 2.1f, Palette.Cream, Palette.Charcoal, Palette.Ochre, 160, "major approach to a junction with a minor street"),
            T(SignKind.Stop, 0.75f, 0.75f, 2.1f, Palette.BrickRed, Palette.Cream, Palette.Cream, 160, "some minor approaches in the old town"),
            T(SignKind.GiveWay, 0.85f, 0.75f, 2.1f, Palette.Cream, Palette.Charcoal, Palette.BrickRed, 160, "minor approach to a junction"),
            T(SignKind.NoEntry, 0.65f, 0.65f, 2.1f, Palette.BrickRed, Palette.Cream, Palette.Cream, 160, "exit of a one-way street"),
            T(SignKind.OneWay, 0.6f, 0.6f, 2.1f, Palette.GlassDeep, Palette.Cream, Palette.Cream, 160, "entry of a one-way street", DistrictType.Historic, DistrictType.Commercial),
            T(SignKind.Parking, 0.6f, 0.6f, 2.1f, Palette.GlassDeep, Palette.Cream, Palette.Cream, 120, "beside some parked cars"),
            T(SignKind.PedestrianCrossing, 0.7f, 0.7f, 2.1f, Palette.GlassDeep, Palette.Charcoal, Palette.Cream, 160, "before junctions on main roads"),
            T(SignKind.Direction, 1.7f, 0f, 2.6f, Palette.Cream, Palette.Charcoal, Palette.GlassDeep, 260, "before junctions of two main roads"),
            T(SignKind.Warning, 0.85f, 0.75f, 2.0f, Palette.Cream, Palette.Charcoal, Palette.BrickRed, 160, "parks, river bridges, rail underpass"),
            T(SignKind.Roadworks, 1.2f, 0.75f, 1.3f, Palette.Butter, Palette.Charcoal, Palette.BrickRed, 160, "a few side streets, barrier beside the carriageway"),
            T(SignKind.StreetName, 0f, 0.34f, 2.5f, Palette.BrickRed, Palette.Cream, Palette.Cream, 90, "a corner of each junction, one blade per street"),
            T(SignKind.ShopFront, 0f, 0f, 0f, Palette.DarkTimber, Palette.Cream, Palette.Butter, 140, "flush on the front of generated buildings",
                DistrictType.Historic, DistrictType.Commercial, DistrictType.Business, DistrictType.Waterfront, DistrictType.Residential, DistrictType.Industrial, DistrictType.Outskirts),
            T(SignKind.StopFlag, 0.9f, 0.8f, 2.3f, Palette.GlassDeep, Palette.Cream, Palette.Butter, 200, "kerb, 3.5 m past each stop point"),
            T(SignKind.Timetable, 0.62f, 0.85f, 1.05f, Palette.Cream, Palette.Charcoal, Palette.GlassDeep, 45, "on the stop post, facing the pavement"),
            T(SignKind.RouteBoard, 2.4f, 1.45f, 0.8f, Palette.Cream, Palette.Charcoal, Palette.GlassDeep, 90, "kerb, 5.8 m past each stop point, stop name on the road side"),
            T(SignKind.AdPanel, 1.2f, 1.75f, 0.45f, Palette.Cream, Palette.Charcoal, Palette.BrickRed, 120, "near stops and along the route's kerb"),
            T(SignKind.Wayfinder, 0f, 0f, 2.25f, Palette.DarkTimber, Palette.Cream, Palette.HedgeGreen, 90, "the route's kerb every 130 m, to nearby landmarks and parks"),
        };

        public static IReadOnlyList<SignType> Catalogue => Types;
        public static SignType TypeOf(SignKind kind) => Types[(int)kind];
    }
}
