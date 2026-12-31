using System.Collections.Generic;
using TerribleTransit.Sim;

namespace TerribleTransit.Game
{
    /// <summary>
    /// Crash damage to the bus's body, part by part. The host reads where the outline met something and how fast
    /// (<see cref="BusImpact"/>), keeps the zones (<see cref="BusBodyDamage"/>), and bends the driving with them.
    /// Like fuel and wear, damage stays with a bus whose shift was started from the depot.
    /// </summary>
    public sealed partial class DemoGame
    {
        /// <summary>What has been struck on the bus on the road, zone by zone.</summary>
        public BusBodyDamage BodyDamage { get; } = new BusBodyDamage();

        public const string BodyField = "bodydamage";
        const float BodySaveAfter = 3f;                 // a hit is written down this long after it, scraping or not

        BusImpact _impact = new BusImpact();
        readonly float[] _bodyBefore = new float[BusBodyDamage.ZoneCount];
        BusBodyBooks _bodyBooks = new BusBodyBooks();
        bool _bodyStays, _bodyFromDepot, _bodyUnreadable;
        string _bodyBus;
        float _bodySaveIn;

        // SpawnBus, before the old bus is thrown away
        void BodyBeforeRespawn()
        {
            _bodyStays = _legChange || Resuming;       // the same bus goes on
            if (_bodyBus == null) return;
            if (Replica) { _bodyBus = null; return; }
            _bodyBooks.Store(_bodyBus, BodyDamage);
            _bodyBus = null;
            SaveCompany();
        }

        // SpawnBus, at the end
        void BodyAfterSpawn()
        {
            _impact = new BusImpact();
            _bodySaveIn = 0f;
            if (Replica) return;                                      // a client's copy is the host's word
            if (!_bodyStays) BodyDamage.RepairAll();
            if (_bodyFromDepot && !DemoMode) ArmBody(!_bodyStays);
            Bus.Controller.Bus.Handling = BodyDamage.Handling(null);
        }

        // BoardFromDepot: the bus leaves as it was last left
        void BodyFromDepot()
        {
            _bodyFromDepot = true;
            if (!DemoMode) ArmBody(true);
        }

        /// <summary>Back in the depot.</summary>
        public void LeaveBodyRun()
        {
            BodyBeforeRespawn();
            _bodyFromDepot = false;
        }

        void ArmBody(bool load)
        {
            if (_bodyBus != null || Replica || Shift == null) return;
            _bodyBus = DepotCatalog.Buses[ShiftBus].Id;
            if (load) _bodyBooks.Load(_bodyBus, BodyDamage);
        }

        // ------------------------------------------------------------ books

        // LoadWallet
        void LoadBodyBooks()
        {
            string saved = Storage.Get(BodyField);
            _bodyBooks = new BusBodyBooks(); _bodyUnreadable = false;
            if (saved == null) return;
            if (BusBodyBooks.TryParse(saved, out var books)) _bodyBooks = books; else _bodyUnreadable = true;
        }

        // WalletFields: a field this build cannot read is left as it is in the file
        void AddBodyFields(Dictionary<string, string> fields)
        {
            if (_bodyBus != null && !Replica) _bodyBooks.Store(_bodyBus, BodyDamage);
            if (!_bodyUnreadable) fields[BodyField] = _bodyBooks.Write();
        }

        // host and offline, every physics step
        void TickBody(float dt, BusRouteFollower bus)
        {
            if (BreakdownsOn)
            {
                BodyDamage.CopyPoints(_bodyBefore);
                if (_impact.Step(dt, bus, BodyDamage) > 0f)
                {
                    BodyDamage.StrainSystems(Shift.Damage, _bodyBefore);
                    if (_bodySaveIn <= 0f) _bodySaveIn = BodySaveAfter;
                }
            }
            if (_bodySaveIn > 0f && (_bodySaveIn -= dt) <= 0f && _bodyBus != null) SaveCompany();
            bus.Handling = BodyDamage.Handling(null);      // the systems' share goes in through power, brakes and steer bias
        }
    }
}
