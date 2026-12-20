using TerribleTransit.Contracts;
using TerribleTransit.Crew;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// The body of the chosen bus: its layout file (crew stations, doors, seats, roof) and its model. The city bus keeps the numbers it
    /// always had; a bus with its own body takes them from its layout. A bus without one (the party bus) drives in the city bus's body.
    /// </summary>
    public sealed partial class DemoGame
    {
        public GameObject MiniBusPrefab;
        public TextAsset MiniBusLayoutData;

        /// <summary>The inner half sizes of city_bus_layout.json, which the placements around the bus were made for.</summary>
        const float CityHalfLength = 7.11f, CityHalfWidth = 1.18f;
        TextAsset _shapeData;

        /// <summary>The layout of the bus on the road now.</summary>
        public BusLayout BusShape { get; private set; }
        /// <summary>The bus on the road is the minibus, in its own body.</summary>
        public bool MiniBody { get; private set; }
        public GameObject BodyPrefab => MiniBody ? MiniBusPrefab : BusPrefab;
        /// <summary>Seats, priority seats and riders allowed aboard: the city bus's approved numbers, else counted from the layout.</summary>
        public int BusSeatCount => MiniBody ? BusShape.seats.Length : DemoShift.Seats;
        public int BusPrioritySeats => MiniBody ? 2 : DemoShift.PrioritySeats;
        public int BusCapacity => MiniBody ? BusShape.seats.Length + BusShape.standing.Length : DemoShift.Capacity;

        float LengthScale => MiniBody ? CrewWorld.Layout.halfLength / CityHalfLength : 1f;
        float WidthScale => MiniBody ? CrewWorld.Layout.halfWidth / CityHalfWidth : 1f;

        /// <summary>Take the layout of the chosen bus; the walking world is rebuilt only when the body changes.</summary>
        void UseBusBody()
        {
            MiniBody = MiniBusPrefab != null && MiniBusLayoutData != null && DepotCatalog.Buses[ShiftBus].Type == BusType.Minibus;
            var data = MiniBody ? MiniBusLayoutData : BusLayoutData;
            if (data == _shapeData) return;
            _shapeData = data;
            BusShape = BusLayout.Parse(data.text);
            CrewWorld = new CrewWorld(CrewLayoutJson.Parse(data.text));
            _own = new OwnWalk(CrewWorld);
        }

        /// <summary>A place around the bus measured on the city bus, moved to the same place on this one.</summary>
        Vector3 OnThisBus(Vector3 cityPlace) => Vector3.Scale(cityPlace, new Vector3(WidthScale, 1f, LengthScale));

        /// <summary>The luggage cases on the rack of this bus.</summary>
        void ShowLuggage()
        {
            float deck = CrewWorld.Layout.roofY;
            if (!MiniBody) { BusArt.SetLuggage(View.RoofItems, View.Unstrapped, CrewWorld.Layout.roofWork.z - 0.5f, deck, RoadMaterial); return; }
            const float step = 0.4f;
            var rack = BusShape.roofSolids[0];
            foreach (var s in BusShape.roofSolids) if (s.id == "luggage_rack") rack = s;
            BusArt.SetLuggage(View.RoofItems, View.Unstrapped, rack.z + 1.1f - 2f * step, deck, RoadMaterial, rack.x, step);
        }
    }
}
