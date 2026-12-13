using System;
using System.Collections.Generic;

namespace TerribleTransit.CityGen
{
    public static partial class Signage
    {
        static int SeedOf(CityPlan plan) => plan.Manifest != null && plan.Manifest.Config != null ? plan.Manifest.Config.Seed : 0;

        /// <summary>The number of the bus line this city's stops serve.</summary>
        /// <summary>The number on the authored stop flag (BM_BusStop) the game places at every stop.</summary>
        public static int LineNumber(CityPlan plan) => 11;

        // Three candidates for each road of the masterplan; the seed picks one.
        static string[] Pool(string road)
        {
            switch (road)
            {
                case "Downtown Line": return new[] { "HLAVNÍ TŘÍDA", "MĚSTSKÁ TŘÍDA", "DLOUHÁ TŘÍDA" };
                case "West Ring": return new[] { "ZÁPADNÍ OKRUH", "OKRUŽNÍ", "PLZEŇSKÝ OKRUH" };
                case "East Ring": return new[] { "VÝCHODNÍ OKRUH", "OBCHVATOVÁ", "SLEZSKÝ OKRUH" };
                case "Old Town West": return new[] { "HRADEBNÍ", "U BRÁNY", "PRAŠNÁ" };
                case "Old Town East": return new[] { "MOSTECKÁ", "KARMELITSKÁ", "STAROMĚSTSKÁ" };
                case "Sidings Road": return new[] { "NÁDRAŽNÍ", "KOLEJNÍ", "DEPOZITNÍ" };
                case "Exchange Avenue": return new[] { "BURZOVNÍ TŘÍDA", "KUPECKÁ TŘÍDA", "OBCHODNÍ TŘÍDA" };
                case "Estate Road": return new[] { "SÍDLIŠTNÍ", "PANELOVÁ", "SOUSEDSKÁ" };
                case "Depot Road": return new[] { "VOZOVNÍ", "SKLADIŠTNÍ", "DÍLENSKÁ" };
                case "Railside South": return new[] { "ZA TRATÍ", "PODJEZDOVÁ", "PARNÍ" };
                case "Railside North": return new[] { "U DRÁHY", "ŽELEZNIČNÍ", "PŘED VIADUKTEM" };
                case "Northern Boulevard": return new[] { "SEVERNÍ TŘÍDA", "TŘÍDA SVOBODY", "TŘÍDA MÍRU" };
                case "Meadow Road": return new[] { "LUČNÍ", "K LOUKÁM", "PASTEVNÍ" };
                case "South Embankment": return new[] { "RYBÁŘSKÉ NÁBŘEŽÍ", "JIŽNÍ NÁBŘEŽÍ", "PŘÍSTAVNÍ NÁBŘEŽÍ" };
                case "North Embankment": return new[] { "LODNÍ NÁBŘEŽÍ", "SEVERNÍ NÁBŘEŽÍ", "LABUTÍ NÁBŘEŽÍ" };
                default: return null;
            }
        }

        static readonly string[] Streets =
        {
            "LIPOVÁ", "JAVOROVÁ", "BŘEZOVÁ", "DUBOVÁ", "JILMOVÁ", "OLŠOVÁ", "VRBOVÁ", "JASANOVÁ", "BUKOVÁ", "TOPOLOVÁ",
            "KAŠTANOVÁ", "OŘECHOVÁ", "TŘEŠŇOVÁ", "ŠVESTKOVÁ", "JABLOŇOVÁ", "MALINOVÁ", "ŠÍPKOVÁ", "FIALKOVÁ", "RŮŽOVÁ",
            "TULIPÁNOVÁ", "LEVANDULOVÁ", "PEKAŘSKÁ", "ŘEZNICKÁ", "KOVÁŘSKÁ", "TRUHLÁŘSKÁ", "SOUKENICKÁ", "BARVÍŘSKÁ",
            "HRNČÍŘSKÁ", "KOŽELUŽSKÁ", "TKALCOVSKÁ", "ZLATNICKÁ", "SEDLÁŘSKÁ", "PROVAZNICKÁ", "MLYNÁŘSKÁ", "SLADOVNICKÁ",
            "ZVONAŘSKÁ", "HODINÁŘSKÁ", "KNIHAŘSKÁ", "SKLENÁŘSKÁ", "VINAŘSKÁ", "ZAHRADNÍ", "POLNÍ", "LESNÍ", "SADOVÁ",
            "KVĚTNÁ", "SLUNEČNÁ", "VĚTRNÁ", "TICHÁ", "KLIDNÁ", "KRÁTKÁ", "ÚZKÁ", "ŠIROKÁ", "PŘÍČNÁ", "KOSTELNÍ", "ŠKOLNÍ",
            "RADNIČNÍ", "TRŽNÍ", "MLÝNSKÁ", "STUDENTSKÁ", "DIVADELNÍ", "MUZEJNÍ", "PARKOVÁ", "U STUDNY", "U PIVOVARU",
            "U SÝPKY", "U KAPLIČKY", "U STARÉ POŠTY", "U TŘÍ LIP", "U RYBNÍKA", "NA HRÁZI", "NA VÝSLUNÍ", "NA KOPCI",
            "NA PŘÍKOPĚ", "NA VYHLÍDCE", "NA POŘÍČÍ", "K PŘÍVOZU", "K VĚTRNÍKU", "ZA KOSTELEM", "POD SKALKOU", "POD KAŠTANY",
        };
        static readonly string[] Prefixes =
        {
            "", "MALÁ ", "NOVÁ ", "HORNÍ ", "DOLNÍ ", "STARÁ ", "VELKÁ ", "PROSTŘEDNÍ ", "ZADNÍ ", "PŘEDNÍ ", "PRVNÍ ", "DRUHÁ ",
            "TŘETÍ ", "HOŘEJŠÍ ", "DOLEJŠÍ ",
        };

        /// <summary>
        /// A Czech street name for every road of the plan, in the order of <see cref="CityPlan.Roads"/>. Pieces of one
        /// straight side street share a name; no other two roads do.
        /// </summary>
        public static string[] StreetNames(CityPlan plan)
        {
            int seed = SeedOf(plan);
            var names = new string[plan.Roads.Count];
            var used = new HashSet<string>(StringComparer.Ordinal);
            var order = new List<int>();
            for (int i = 0; i < names.Length; i++)
            {
                var pool = Pool(plan.Roads[i].Name);
                if (pool == null) { order.Add(i); continue; }
                var random = new CityRandom(seed, CityStream.Detail, CityRandom.Id(plan.Roads[i].Name));
                names[i] = random.Pick(pool);
                used.Add(names[i]);
            }

            // Shuffle the adjective names once per seed; prefixed forms only once those run out.
            var free = (string[])Streets.Clone();
            var shuffle = new CityRandom(seed, CityStream.Detail, CityRandom.Id("street names"));
            for (int i = free.Length - 1; i > 0; i--) { int j = shuffle.Int(0, i); var t = free[i]; free[i] = free[j]; free[j] = t; }
            int next = 0;
            string Take()
            {
                for (; ; next++)
                {
                    string prefix = Prefixes[next / free.Length % Prefixes.Length], stem = free[next % free.Length];
                    // "MALÁ U STUDNY" is not Czech: prefixes go with adjectives only.
                    if (prefix.Length > 0 && (stem.IndexOf(' ') >= 0 || !stem.EndsWith("Á", StringComparison.Ordinal))) continue;
                    var name = prefix + stem;
                    // A plan with more side streets than names reuses them; secondary streets were named first.
                    if (used.Add(name) || next >= free.Length * Prefixes.Length) { next++; return name; }
                }
            }

            // Main streets first, so they get the plain names.
            var byClass = new List<int>(order);
            byClass.Sort((a, b) => plan.Roads[a].Class != plan.Roads[b].Class ? plan.Roads[a].Class.CompareTo(plan.Roads[b].Class) : a.CompareTo(b));
            foreach (int i in byClass)
            {
                if (names[i] != null) continue;
                names[i] = Take();
                // Carry the name along the line: grow the chain until no further piece joins.
                var chain = new List<int> { i };
                for (int c = 0; c < chain.Count; c++)
                    foreach (int j in order)
                        if (names[j] == null && Continues(plan.Roads[chain[c]], plan.Roads[j])) { names[j] = names[i]; chain.Add(j); }
            }
            return names;
        }

        static bool Continues(Road a, Road b)
        {
            P2 a0 = a.Points[0], a1 = a.Points[a.Points.Count - 1], b0 = b.Points[0], b1 = b.Points[b.Points.Count - 1];
            var d = (a1 - a0).Normalized;
            if (Math.Abs(P2.Dot(d, (b1 - b0).Normalized.Right)) > 0.02) return false;
            if (Math.Abs(P2.Dot(b0 - a0, d.Right)) > 3) return false;
            double gap = Math.Min(Math.Min(P2.Distance(a0, b0), P2.Distance(a0, b1)), Math.Min(P2.Distance(a1, b0), P2.Distance(a1, b1)));
            return gap < 75;
        }

        static string LandmarkName(Family family)
        {
            switch (family)
            {
                case Family.RailwayStation: return "NÁDRAŽÍ";
                case Family.Cathedral: return "KATEDRÁLA";
                case Family.TownHall: return "RADNICE";
                case Family.ClockTower: return "TRŽIŠTĚ";
                case Family.OperaHouse: return "OPERA";
                case Family.DepartmentStore: return "PASÁŽ";
                case Family.TowerNeedle: return "BURZA";
                case Family.GrainSilo: return "PŘÍSTAV";
                default: return null;
            }
        }

        /// <summary>A name for each stop, in the order given: a landmark close by, else the nearest side street. Unique.</summary>
        public static string[] StopNames(CityPlan plan, IReadOnlyList<StopSite> stops) => StopNames(plan, stops, StreetNames(plan));

        static string[] StopNames(CityPlan plan, IReadOnlyList<StopSite> stops, string[] streets)
        {
            var names = new string[stops.Count];
            var used = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < stops.Count; i++)
            {
                var at = stops[i].At;
                string best = null; double near = 140;
                foreach (var b in plan.Buildings)
                {
                    if (!b.Landmark) continue;
                    var name = LandmarkName(b.Family);
                    double d = P2.Distance(at, b.Footprint.Center);
                    if (name != null && d < near && !used.Contains(name)) { near = d; best = name; }
                }
                if (best == null)
                {
                    near = double.MaxValue;
                    for (int r = 1; r < plan.Roads.Count; r++)
                    {
                        if (used.Contains(streets[r])) continue;
                        var p = plan.Roads[r].Points;
                        for (int k = 0; k + 1 < p.Count; k++)
                        {
                            double d = SegmentDistance(at, p[k], p[k + 1]);
                            if (d < near) { near = d; best = streets[r]; }
                        }
                    }
                }
                if (best == null) best = "ZASTÁVKA " + (i + 1);
                used.Add(best);
                names[i] = best;
            }
            return names;
        }

        static double SegmentDistance(P2 p, P2 a, P2 b)
        {
            var ab = b - a;
            double len = P2.Dot(ab, ab);
            double t = len < 1e-12 ? 0 : Math.Max(0, Math.Min(1, P2.Dot(p - a, ab) / len));
            return P2.Distance(p, a + ab * t);
        }

        // ------------------------------------------------------------ businesses and campaigns, all invented

        static readonly string[] Shops =
        {
            "PEKÁRNA U KLASU", "PEKÁRNA BOCHÁNEK", "KAVÁRNA MODRÝ HRNEK", "KAVÁRNA LIPKA", "KAVÁRNA U HODIN", "POTRAVINY U JANKA",
            "POTRAVINY KOŠÍK", "LÉKÁRNA U HADA", "LÉKÁRNA HEŘMÁNEK", "KNIHKUPECTVÍ SOVA", "KVĚTINÁŘSTVÍ POMNĚNKA",
            "ŘEZNICTVÍ U VOLKA", "VINÁRNA SKLÍPEK", "CUKRÁRNA VĚTRNÍK", "HOLIČSTVÍ BŘITVA", "HODINÁŘ TIKTAK",
            "HRAČKY KOLOTOČ", "OVOCE A ZELENINA", "DROGERIE MÝDLINKA", "ŽELEZÁŘSTVÍ HŘEBÍK", "OBUV ŠNĚROVADLO",
            "PAPÍRNICTVÍ TUŽKA", "ČAJOVNA TŘI LÍSTKY", "BISTRO NA ROHU",
        };
        static readonly string[] Hotels = { "HOTEL ZLATÝ JELEN", "HOTEL MĚSÍC", "HOTEL U ŘEKY", "PENZION ŠTĚSTÍ", "HOTEL BÍLÁ VĚŽ" };
        static readonly string[] Offices =
        {
            "NORVIA POJIŠŤOVNA", "KVADRANT DATA", "SEVERKA ENERGIE", "LIPOVÁ SPOŘITELNA", "ATELIÉR KRUŽÍTKO", "ORBITKA SOFTWARE",
            "BRÁZDA A SYN", "MERIDIA PROJEKT", "VOSTOK REALITY", "KOMPAS PORADENSTVÍ", "HOLUBÍ POŠTA",
        };
        static readonly string[] Works =
        {
            "STROJÍRNY BRONEK", "SKLADY DORAN", "MLÝNY JEŘÁBEK", "KOVOVÝROBA TRUMPETA", "PAPÍRNY VLNA", "PŘEKLADIŠTĚ KOTVA",
            "CIHELNY RUDOŠ", "PIVOVAR KOZLÍK", "SKLÁRNY JISKRA", "LOGISTIKA MRAVENEC", "TEXTILKA NITKA",
        };
        static readonly string[] Campaigns =
        {
            "LIMONÁDA\nŠŤOVÍK\nOSVĚŽÍ", "CIRKUS\nPAPRIKA\nOD SOBOTY", "JEZDI\nAUTOBUSEM\nS ÚSMĚVEM", "SÝRY\nKRTEK\nZE SKLEPA",
            "LETNÍ KINO\nNA NÁBŘEŽÍ", "ZUBNÍ PASTA\nBĚLÍNKA", "DOVOLENÁ\nU RYBNÍKA\nLEVNĚ", "TRH\nKAŽDÝ PÁTEK",
        };
    }
}
