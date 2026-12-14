using System.Collections.Generic;

namespace TerribleTransit.CityGen
{
    /// <summary>
    /// The industrial complexes: everything inside the zones where <see cref="LandUseZone.IsIndustry"/>.
    /// The plan is in IndustryLayout.cs; the meshes are in IndustryHalls.cs, IndustryPlant.cs and IndustryYard.cs.
    /// Item frame: W runs along local x, D along local z, H is the height that matters (eaves, tank shell, mast);
    /// the front (docks, open side, cab) is local -z. <see cref="SiteItem.Variant"/> carries a style in its low four
    /// bits, flags in the next four and a finish seed above them.
    /// </summary>
    public static partial class Industry
    {
        /// <summary>What a <see cref="SiteItem.Kind"/> means.</summary>
        public const int Hall = 1, Furnace = 2, Stoves = 3, PipeRack = 4, Chimney = 5, Gasholder = 6, Conveyor = 7, Heap = 8,
            Warehouse = 9, Truck = 10, Gatehouse = 11, Fence = 12, Gate = 13, Wagon = 14, Loco = 15, Containers = 16, Gantry = 17,
            FreightShed = 18, OpenShed = 19, Storage = 20, Tank = 21, CoolingTower = 22, Transformer = 23, BusGantry = 24,
            Pylon = 25, Wires = 26, LightMast = 27, Office = 28, Equipment = 29, Stacker = 30, Canopy = 31, Bund = 32,
            BufferStop = 33;

        /// <summary>Roof and body shapes of a <see cref="Hall"/>.</summary>
        public const int HallMonitor = 0, HallVault = 1, HallSawtooth = 2, HallMultiGable = 3, HallShed = 4, HallStepped = 5,
            HallFlat = 6, HallGable = 7;

        public static int Style(SiteItem item) => (int)(item.Variant & 15);
        static int Flags(SiteItem item) => (int)((item.Variant >> 4) & 15);

        public static List<SiteItem> Plan(CityPlan city) => Layout(city).Items;

        public static void Build(MeshData mesh, SiteItem item, int lod)
        {
            mesh.SetFrame(item.At, item.Yaw, item.Y);
            // The flags are left out, so the pieces of one long building choose the same roof and fittings.
            var random = new CityRandom(unchecked((int)(item.Variant >> 8)), CityStream.Detail, (ulong)Style(item));
            switch (item.Kind)
            {
                case Hall: BuildHall(mesh, item, lod, ref random); break;
                case Warehouse: BuildWarehouse(mesh, item, lod, ref random); break;
                case FreightShed: BuildFreightShed(mesh, item, lod, ref random); break;
                case OpenShed: BuildOpenShed(mesh, item, lod, ref random); break;
                case Office: BuildOffice(mesh, item, lod, ref random); break;
                case Gatehouse: BuildGatehouse(mesh, item, lod); break;
                case Canopy: BuildCanopy(mesh, item, lod); break;

                case Furnace: BuildFurnace(mesh, item, lod); break;
                case Stoves: BuildStoves(mesh, item, lod); break;
                case PipeRack: BuildPipeRack(mesh, item, lod, ref random); break;
                case Chimney: BuildChimney(mesh, item, lod); break;
                case Gasholder: BuildGasholder(mesh, item, lod); break;
                case Conveyor: BuildConveyor(mesh, item, lod); break;
                case Heap: BuildHeap(mesh, item, lod, ref random); break;
                case Stacker: BuildStacker(mesh, item, lod); break;
                case Tank: BuildTank(mesh, item, lod, ref random); break;
                case CoolingTower: BuildCoolingTower(mesh, item, lod); break;
                case Transformer: BuildTransformer(mesh, item, lod); break;
                case BusGantry: BuildBusGantry(mesh, item, lod); break;
                case Pylon: BuildPylon(mesh, item, lod); break;
                case Wires: BuildWires(mesh, item, lod); break;
                case Bund: BuildBund(mesh, item, lod); break;

                case Truck: BuildTruck(mesh, item, lod, ref random); break;
                case Fence: BuildFence(mesh, item, lod); break;
                case Gate: BuildGate(mesh, item, lod); break;
                case Wagon: BuildWagon(mesh, item, lod, ref random); break;
                case Loco: BuildLoco(mesh, item, lod); break;
                case Containers: BuildContainers(mesh, item, lod); break;
                case Gantry: BuildGantry(mesh, item, lod); break;
                case Storage: BuildStorage(mesh, item, lod, ref random); break;
                case Equipment: BuildEquipment(mesh, item, lod, ref random); break;
                case LightMast: BuildLightMast(mesh, item, lod); break;
                case BufferStop: BuildBufferStop(mesh, item, lod); break;
            }
            mesh.ResetFrame();
        }
    }
}
