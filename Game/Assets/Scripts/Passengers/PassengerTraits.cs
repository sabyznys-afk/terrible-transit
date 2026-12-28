using System.Collections.Generic;

namespace TerribleTransit.Passengers
{
    /// <summary>What a type of passenger tends to do, 0..1 each. A new type is a new row. Engine-free. Every number is PROVISIONAL.</summary>
    public readonly struct PassengerTraits
    {
        public readonly float LookAround, Window, Phone, Watch, Reading, Talk, Tidy, Fidget, Restless;

        PassengerTraits(float lookAround, float window, float phone, float watch, float reading, float talk, float tidy, float fidget, float restless)
        {
            LookAround = lookAround; Window = window; Phone = phone; Watch = watch; Reading = reading; Talk = talk; Tidy = tidy; Fidget = fidget; Restless = restless;
        }

        static readonly PassengerTraits Stranger = new PassengerTraits(.5f, .5f, .3f, .3f, .3f, .3f, .3f, .3f, .5f);

        //                                     look  wind  phone watch read  talk  tidy  fidg  restless
        static readonly Dictionary<string, PassengerTraits> Rows = new Dictionary<string, PassengerTraits>
        {
            { "carl",           new PassengerTraits(.5f,  .5f,  .6f,  .6f,  .6f,  .2f,  .2f,  .2f,  .4f) },
            { "gertrude",       new PassengerTraits(.6f,  .7f,  .05f, .1f,  .2f,  .6f,  .3f,  .3f,  .3f) },
            { "zed",            new PassengerTraits(.2f,  .6f,  .9f,  .1f,  .1f,  .05f, .1f,  .3f,  .5f) },
            { "brad",           new PassengerTraits(.5f,  .2f,  .6f,  .2f,  .05f, .6f,  .7f,  .6f,  .6f) },
            { "stan",           new PassengerTraits(.5f,  .3f,  .2f,  .9f,  .7f,  .1f,  .8f,  .3f,  .4f) },
            { "sally",          new PassengerTraits(.2f,  .5f,  .3f,  .2f,  .2f,  .1f,  .1f,  .1f,  .2f) },
            { "chad",           new PassengerTraits(.4f,  .2f,  .8f,  .4f,  .05f, .5f,  .8f,  .4f,  .6f) },
            { "karen",          new PassengerTraits(.8f,  .2f,  .5f,  .7f,  .05f, .7f,  .6f,  .6f,  .8f) },
            { "ron_and_rhonda", new PassengerTraits(.4f,  .5f,  .1f,  .2f,  .2f,  .9f,  .3f,  .2f,  .4f) },
            { "tina",           new PassengerTraits(.95f, .9f,  .5f,  .3f,  .4f,  .4f,  .2f,  .4f,  .7f) },
            { "ian",            new PassengerTraits(.2f,  .4f,  .2f,  .1f,  .95f, .05f, .2f,  .3f,  .3f) },
            { "sid",            new PassengerTraits(.9f,  .4f,  .3f,  .4f,  .1f,  .1f,  .4f,  .4f,  .5f) },
            { "rita",           new PassengerTraits(.5f,  .7f,  .2f,  .2f,  .4f,  .5f,  .3f,  .2f,  .3f) },
            { "pete",           new PassengerTraits(.8f,  .4f,  .4f,  .5f,  .05f, .4f,  .3f,  .8f,  .7f) },
            { "frank",          new PassengerTraits(.5f,  .8f,  .05f, .4f,  .8f,  .5f,  .2f,  .2f,  .3f) },
            { "cathy",          new PassengerTraits(.6f,  .2f,  .6f,  .2f,  .05f, 1f,   .4f,  .4f,  .8f) },
        };

        public static PassengerTraits For(string archetype) => archetype != null && Rows.TryGetValue(archetype, out var t) ? t : Stranger;
        public static bool Has(string archetype) => archetype != null && Rows.ContainsKey(archetype);
    }
}
