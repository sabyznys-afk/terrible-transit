using System;
using TerribleTransit.Contracts;
using TerribleTransit.Crew;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>A bus type with a body of its own: its model and its layout file.</summary>
    [Serializable]
    public sealed class BusBody
    {
        public BusType Type;
        public GameObject Prefab;
        public TextAsset Layout;
    }

    /// <summary>
    /// The body of the chosen bus: its layout file (crew stations, doors, seats, roof) and its model. The city bus keeps the numbers it
    /// always had; a bus with its own body (an entry in <see cref="Bodies"/>) takes them from its layout. A bus without one drives in
    /// the city bus's body.
    /// </summary>
    public sealed partial class DemoGame
    {
        /// <summary>The buses that are not drawn as the city bus (the city bus is BusPrefab and BusLayoutData).</summary>
        public BusBody[] Bodies = new BusBody[0];

        /// <summary>The inner half sizes and floor of city_bus_layout.json, which the placements around the bus were made for.</summary>
        const float CityHalfLength = 7.11f, CityHalfWidth = 1.18f, CityFloor = 0.38f;
        /// <summary>Tyre radius of the generated models that have their own body.</summary>
        const float OwnWheelRadius = 0.4f;
        TextAsset _shapeData;

        /// <summary>The layout of the bus on the road now.</summary>
        public BusLayout BusShape { get; private set; }
        /// <summary>The own body of the bus on the road, or null while it is the city bus's.</summary>
        public BusBody OwnBody { get; private set; }
        public GameObject BodyPrefab => OwnBody != null ? OwnBody.Prefab : BusPrefab;
        /// <summary>Seats, priority seats and riders allowed aboard: the city bus's approved numbers, else counted from the layout.</summary>
        public int BusSeatCount => OwnBody != null ? BusShape.seats.Length : DemoShift.Seats;
        public int BusPrioritySeats => OwnBody != null ? Mathf.Min(DemoShift.PrioritySeats, BusShape.seats.Length / 4) : DemoShift.PrioritySeats;
        public int BusCapacity => OwnBody != null ? BusShape.seats.Length + BusShape.standing.Length : DemoShift.Capacity;

        float LengthScale => OwnBody != null ? CrewWorld.Layout.halfLength / CityHalfLength : 1f;
        float WidthScale => OwnBody != null ? CrewWorld.Layout.halfWidth / CityHalfWidth : 1f;
        /// <summary>How much higher this bus's floor (and with it everything above) is than the city bus's.</summary>
        float FloorLift => OwnBody != null ? CrewWorld.Layout.floorY - CityFloor : 0f;

        /// <summary>The own body of a bus type, or null (no entry, or one without its model or layout).</summary>
        public BusBody BodyOf(BusType type)
        {
            if (Bodies != null)
                foreach (var body in Bodies)
                    if (body != null && body.Type == type && body.Prefab != null && body.Layout != null) return body;
            return null;
        }

        /// <summary>The own body of a bus of the catalogue. A later bus has none yet, whatever type it shares.</summary>
        public BusBody BodyOfBus(int bus) => DepotCatalog.AllBuses[bus].Fleet == null ? BodyOf(DepotCatalog.AllBuses[bus].Type) : null;

        /// <summary>Take the layout of the chosen bus; the walking world is rebuilt only when the body changes.</summary>
        void UseBusBody()
        {
            OwnBody = BodyOfBus(ShiftBus);
            var data = OwnBody != null ? OwnBody.Layout : BusLayoutData;
            if (data == _shapeData) return;
            _shapeData = data;
            BusShape = BusLayout.Parse(data.text);
            CrewWorld = new CrewWorld(CrewLayoutJson.Parse(data.text));
            _own = new OwnWalk(CrewWorld);
        }

        /// <summary>A place around the bus measured on the city bus, moved to the same place on this one (what is at wheel height stays there).</summary>
        Vector3 OnThisBus(Vector3 cityPlace) => new Vector3(cityPlace.x * WidthScale, cityPlace.y + (cityPlace.y > 0.8f ? FloorLift : 0f), cityPlace.z * LengthScale);

        /// <summary>The luggage cases on the rack of this bus.</summary>
        void ShowLuggage()
        {
            float deck = CrewWorld.Layout.roofY;
            if (OwnBody == null) { BusArt.SetLuggage(View.RoofItems, View.Unstrapped, CrewWorld.Layout.roofWork.z - 0.5f, deck, RoadMaterial); return; }
            const float step = 0.4f;
            var rack = BusShape.roofSolids[0];
            foreach (var s in BusShape.roofSolids) if (s.id == "luggage_rack") rack = s;
            BusArt.SetLuggage(View.RoofItems, View.Unstrapped, rack.z + 1.1f - 2f * step, deck, RoadMaterial, rack.x, step);
        }
    }
}
