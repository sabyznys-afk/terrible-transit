using System;
using System.Collections.Generic;

namespace TerribleTransit.CityGen
{
    public enum BusinessCategory
    {
        Bakery, Cafe, Restaurant, Supermarket, Pharmacy, Bookshop, Clothing, Electronics, Toys, Barber, Hotel, Cinema,
        Music, Furniture, Services, Office, Industry,
    }

    public enum BusinessIcon
    {
        Pretzel, Loaf, Cup, Teapot, Cutlery, Wineglass, Cart, Apple, Cross, Leaf, Book, Glasses, Shirt, Hanger, Shoe,
        Screen, Plug, Blocks, Balloon, Scissors, Comb, Bed, Moon, Film, Note, Record, Chair, Lamp, Flower, Key, Envelope,
        Drop, Cleaver, Icecream, Star, Gear, Chimney, Diamond, Clock, Bars,
    }

    /// <summary>How the fascia board is composed.</summary>
    public enum SignStyle { Framed, Cornice, IconBlock, Twin, Stripe, Marquee, Outline }

    public enum Lettering { Plain, Bold, Light, Slanted, Wide, Shadowed, Raised }

    /// <summary>What a storefront may carry besides its fascia.</summary>
    [Flags]
    public enum StorefrontExtras { None = 0, Hanging = 1, Awning = 2, Display = 4, Lamps = 8, MenuBoard = 16, Posters = 32, Pole = 64 }

    /// <summary>One invented business: a row of <see cref="Businesses"/>.</summary>
    public sealed class Business
    {
        /// <summary>The brand, large on the frontage.</summary>
        public string Name;
        /// <summary>The trade, written small above or before the brand.</summary>
        public string Trade;
        public BusinessCategory Category;
        public BusinessIcon Icon;
        public int Back, Ink, Accent;
        public SignStyle Style;
        public Lettering Lettering;
        /// <summary>Bit per <see cref="DistrictType"/>.</summary>
        public int Districts;
        public StorefrontExtras Extras;
        /// <summary>A family firm made up for this city from a surname, not a registry row.</summary>
        public bool Independent;

        public bool Suits(DistrictType d) => (Districts & (1 << (int)d)) != 0;
        public string Key => Trade + "|" + Name;
    }

    /// <summary>The registry of fictional businesses. All brands are invented.</summary>
    public static class Businesses
    {
        const int Historic = 1 << (int)DistrictType.Historic, Commercial = 1 << (int)DistrictType.Commercial,
            Financial = 1 << (int)DistrictType.Business, Residential = 1 << (int)DistrictType.Residential,
            Suburban = 1 << (int)DistrictType.Suburban, Industrial = 1 << (int)DistrictType.Industrial,
            Waterfront = 1 << (int)DistrictType.Waterfront, Outskirts = 1 << (int)DistrictType.Outskirts, Everywhere = 255;

        // Colour schemes: board, lettering, accent.
        static readonly int[][] Schemes =
        {
            new[] { Palette.DarkTimber, Palette.Cream, Palette.Butter },        // 0 timber
            new[] { Palette.ForestDark, Palette.Cream, Palette.Ochre },         // 1 bottle green
            new[] { Palette.BrickRed, Palette.Cream, Palette.Butter },          // 2 red
            new[] { Palette.GlassDeep, Palette.Cream, Palette.Peach },          // 3 deep blue
            new[] { Palette.Charcoal, Palette.Butter, Palette.Terracotta },     // 4 night
            new[] { Palette.Cream, Palette.Charcoal, Palette.BrickRed },        // 5 enamel
            new[] { Palette.Butter, Palette.DarkTimber, Palette.HedgeGreen },   // 6 butter
            new[] { Palette.Terracotta, Palette.Cream, Palette.DarkTimber },    // 7 clay
            new[] { Palette.Peach, Palette.BrickBrown, Palette.BrickRed },      // 8 pink
            new[] { Palette.SlateRoof, Palette.Cream, Palette.CanopyBright },   // 9 slate
            new[] { Palette.Cream, Palette.GlassDeep, Palette.DustyBlue },      // 10 porcelain
            new[] { Palette.DustyBlue, Palette.Charcoal, Palette.Cream },       // 11 sky
        };

        sealed class Trade
        {
            public string Word;
            public BusinessIcon Icon;
            public StorefrontExtras Extras;
            public int Districts;
        }

        const StorefrontExtras Hang = StorefrontExtras.Hanging, Awn = StorefrontExtras.Awning, Show = StorefrontExtras.Display,
            Lamp = StorefrontExtras.Lamps, Menu = StorefrontExtras.MenuBoard, Post = StorefrontExtras.Posters, Pole = StorefrontExtras.Pole;

        static Trade T(string word, BusinessIcon icon, StorefrontExtras extras, int districts) =>
            new Trade { Word = word, Icon = icon, Extras = extras, Districts = districts };

        // One row per category, in enum order.
        static readonly Trade[] Trades =
        {
            T("PEKÁRNA", BusinessIcon.Pretzel, Show | Hang | Awn | Lamp, Historic | Commercial | Residential | Suburban | Waterfront | Outskirts),
            T("KAVÁRNA", BusinessIcon.Cup, Show | Awn | Menu | Hang | Lamp, Historic | Commercial | Financial | Residential | Waterfront | Industrial),
            T("RESTAURACE", BusinessIcon.Cutlery, Menu | Lamp | Show | Awn | Hang, Historic | Commercial | Financial | Residential | Waterfront | Industrial),
            T("POTRAVINY", BusinessIcon.Cart, Show | Awn, Everywhere),
            T("LÉKÁRNA", BusinessIcon.Cross, Hang | Show | Lamp, Historic | Commercial | Financial | Residential | Suburban | Outskirts),
            T("KNIHKUPECTVÍ", BusinessIcon.Book, Show | Hang | Lamp | Awn, Historic | Commercial),
            T("MÓDA", BusinessIcon.Hanger, Show | Awn | Lamp | Hang, Historic | Commercial | Waterfront),
            T("ELEKTRO", BusinessIcon.Screen, Show | Hang, Historic | Commercial | Financial),
            T("HRAČKY", BusinessIcon.Blocks, Show | Awn | Hang, Historic | Commercial | Residential),
            T("HOLIČSTVÍ", BusinessIcon.Scissors, Pole | Show | Hang, Historic | Commercial | Financial | Residential),
            T("HOTEL", BusinessIcon.Bed, Hang | Lamp | Awn | Show, Historic | Commercial | Financial | Waterfront),
            T("KINO", BusinessIcon.Film, Post | Lamp | Hang, Historic | Commercial),
            T("HUDBA", BusinessIcon.Note, Show | Hang | Post, Historic | Commercial | Waterfront),
            T("NÁBYTEK", BusinessIcon.Chair, Show | Awn, Commercial | Historic | Residential | Suburban | Outskirts),
            T("SLUŽBY", BusinessIcon.Key, Show | Hang, Everywhere),
            T("", BusinessIcon.Bars, Lamp, Everywhere),
            T("", BusinessIcon.Gear, StorefrontExtras.None, Everywhere),
        };

        static readonly List<Business> Rows = new List<Business>();

        static void B(BusinessCategory c, string name, int scheme, SignStyle style, Lettering letters, string trade = null,
                      BusinessIcon? icon = null, int districts = 0, StorefrontExtras? extras = null)
        {
            var t = Trades[(int)c];
            var colours = Schemes[scheme];
            Rows.Add(new Business
            {
                Category = c, Name = name, Trade = trade ?? t.Word, Icon = icon ?? t.Icon, Back = colours[0], Ink = colours[1],
                Accent = colours[2], Style = style, Lettering = letters, Districts = districts != 0 ? districts : t.Districts,
                Extras = extras ?? t.Extras
            });
        }

        static Businesses()
        {
            const BusinessCategory bak = BusinessCategory.Bakery, caf = BusinessCategory.Cafe, res = BusinessCategory.Restaurant,
                sup = BusinessCategory.Supermarket, pha = BusinessCategory.Pharmacy, boo = BusinessCategory.Bookshop,
                clo = BusinessCategory.Clothing, ele = BusinessCategory.Electronics, toy = BusinessCategory.Toys,
                bar = BusinessCategory.Barber, hot = BusinessCategory.Hotel, cin = BusinessCategory.Cinema,
                mus = BusinessCategory.Music, fur = BusinessCategory.Furniture, ser = BusinessCategory.Services,
                off = BusinessCategory.Office, ind = BusinessCategory.Industry;
            const SignStyle framed = SignStyle.Framed, cornice = SignStyle.Cornice, block = SignStyle.IconBlock, twin = SignStyle.Twin,
                stripe = SignStyle.Stripe, marquee = SignStyle.Marquee, outline = SignStyle.Outline;
            const Lettering plain = Lettering.Plain, bold = Lettering.Bold, light = Lettering.Light, slant = Lettering.Slanted,
                wide = Lettering.Wide, shadow = Lettering.Shadowed, raised = Lettering.Raised;

            B(bak, "U KLASU", 0, cornice, shadow);
            B(bak, "BOCHÁNEK", 6, framed, bold, icon: BusinessIcon.Loaf);
            B(bak, "ZLATÁ KŮRKA", 7, twin, plain);
            B(bak, "HOUSKA", 5, block, bold);
            B(bak, "U PECE", 2, cornice, slant, icon: BusinessIcon.Loaf);
            B(bak, "ROHLÍČEK", 8, stripe, plain);
            B(bak, "VĚTRNÍK", 8, outline, slant, "CUKRÁRNA", BusinessIcon.Icecream);
            B(bak, "KOBLIHA", 6, framed, shadow, "CUKRÁRNA", BusinessIcon.Icecream);

            B(caf, "MODRÝ HRNEK", 10, framed, plain);
            B(caf, "LIPKA", 1, cornice, slant);
            B(caf, "U HODIN", 4, framed, raised, icon: BusinessIcon.Clock);
            B(caf, "ZRNO", 0, block, wide);
            B(caf, "PÁRA", 9, outline, light);
            B(caf, "TŘI LÍSTKY", 1, framed, light, "ČAJOVNA", BusinessIcon.Teapot);
            B(caf, "BEAN & CO", 4, block, bold, "COFFEE", districts: Commercial | Financial | Waterfront);
            B(caf, "KOTVA", 3, stripe, shadow, districts: Waterfront);
            B(caf, "SEDMÉ NEBE", 11, twin, slant);

            B(res, "U LVA", 2, cornice, raised);
            B(res, "NA RŮŽKU", 0, framed, shadow, "BISTRO");
            B(res, "SKLÍPEK", 4, cornice, slant, "VINÁRNA", BusinessIcon.Wineglass);
            B(res, "STARÁ PLTNICE", 3, framed, plain, "HOSTINEC");
            B(res, "KNEDLÍK", 7, block, bold);
            B(res, "ZELNÝ TRH", 1, stripe, plain, "JÍDELNA");
            B(res, "PEPŘ A SŮL", 5, twin, slant);
            B(res, "DOCKSIDE", 3, outline, wide, "GRILL", districts: Waterfront);
            B(res, "U RAKA", 2, framed, bold, "HOSPODA", BusinessIcon.Wineglass);

            B(sup, "KOŠÍK", 2, block, bold);
            B(sup, "U JANKA", 1, framed, plain);
            B(sup, "SPIŽÍRNA", 7, stripe, shadow);
            B(sup, "JABLKO", 1, block, plain, "OVOCE", BusinessIcon.Apple);
            B(sup, "MÁSLÍČKO", 6, framed, bold, icon: BusinessIcon.Drop);
            B(sup, "DOBROTA", 3, twin, bold, "MARKET");
            B(sup, "VEČERKA", 4, block, wide);
            B(sup, "U VOLKA", 2, cornice, raised, "ŘEZNICTVÍ", BusinessIcon.Cleaver);
            B(sup, "ZELINKA", 6, stripe, slant, "ZELENINA", BusinessIcon.Leaf);

            B(pha, "U HADA", 10, framed, plain);
            B(pha, "HEŘMÁNEK", 1, block, light, icon: BusinessIcon.Cross);
            B(pha, "U BÍLÉ LILIE", 5, cornice, slant);
            B(pha, "VITALIA", 3, twin, wide);
            B(pha, "MÝDLINKA", 8, stripe, plain, "DROGERIE", BusinessIcon.Drop);
            B(pha, "ŠALVĚJ", 9, block, bold);

            B(boo, "SOVA", 0, cornice, raised);
            B(boo, "LISTOVÁNÍ", 7, framed, slant);
            B(boo, "U ČTENÁŘE", 1, twin, plain);
            B(boo, "MOLÍK", 4, block, light, "ANTIKVARIÁT");
            B(boo, "DRUHÁ KAPITOLA", 3, framed, plain);
            B(boo, "TUŽKA", 6, stripe, bold, "PAPÍRNICTVÍ");

            B(clo, "NITKA", 5, outline, light);
            B(clo, "ELEGANCE", 4, framed, wide);
            B(clo, "KABÁTEK", 7, cornice, slant);
            B(clo, "ŠNĚROVADLO", 0, framed, shadow, "OBUV", BusinessIcon.Shoe);
            B(clo, "KROK", 2, block, bold, "OBUV", BusinessIcon.Shoe);
            B(clo, "THREADWORKS", 9, block, wide, "FASHION", BusinessIcon.Shirt, Commercial | Waterfront);
            B(clo, "PUNTÍK", 8, stripe, bold, icon: BusinessIcon.Shirt);
            B(clo, "KLOBOUČNÍK", 3, cornice, raised);
            B(clo, "BRÝLIČKY", 10, twin, plain, "OPTIKA", BusinessIcon.Glasses);

            B(ele, "JISKRA", 4, outline, bold, icon: BusinessIcon.Plug);
            B(ele, "PIXEL POINT", 9, block, wide, "TECH");
            B(ele, "VOLTÍK", 3, stripe, bold, icon: BusinessIcon.Plug);
            B(ele, "SIGNÁL", 11, block, slant, "TELEFONY");
            B(ele, "BYTE BARN", 4, outline, wide, "COMPUTERS");
            B(ele, "ŽÁROVKA", 6, framed, plain, icon: BusinessIcon.Lamp);

            B(toy, "KOLOTOČ", 2, stripe, bold);
            B(toy, "KOSTIČKA", 11, block, bold);
            B(toy, "BALÓNEK", 8, twin, slant, icon: BusinessIcon.Balloon);
            B(toy, "DŘEVĚNÝ KŮŇ", 0, framed, raised);
            B(toy, "PIŠKVORKA", 6, outline, plain);

            B(bar, "BŘITVA", 4, framed, slant);
            B(bar, "U KNÍRU", 3, twin, shadow);
            B(bar, "KADEŘ", 8, outline, light, "SALON", BusinessIcon.Comb);
            B(bar, "HŘEBÍNEK", 10, block, plain, "KADEŘNICTVÍ", BusinessIcon.Comb);
            B(bar, "SHARP", 9, block, wide, "BARBERS", districts: Commercial | Financial);

            B(hot, "ZLATÝ JELEN", 1, cornice, raised, icon: BusinessIcon.Star);
            B(hot, "MĚSÍC", 3, marquee, raised, icon: BusinessIcon.Moon);
            B(hot, "U ŘEKY", 3, cornice, slant, districts: Waterfront);
            B(hot, "BÍLÁ VĚŽ", 5, framed, raised);
            B(hot, "ŠTĚSTÍ", 7, cornice, shadow, "PENZION", BusinessIcon.Key);
            B(hot, "HARBOUR INN", 4, framed, wide, districts: Waterfront);
            B(hot, "TŘI PÁVI", 0, twin, raised, icon: BusinessIcon.Star);

            B(cin, "HVĚZDA", 4, marquee, bold, icon: BusinessIcon.Star);
            B(cin, "SVĚTOZOR", 2, marquee, raised);
            B(cin, "PROMÍTAČ", 3, marquee, wide);
            B(cin, "LUCERNIČKA", 0, marquee, slant);
            B(cin, "ORION", 9, marquee, bold);

            B(mus, "DOREMI", 8, stripe, bold);
            B(mus, "GRAMOFON", 4, block, slant, "DESKY", BusinessIcon.Record);
            B(mus, "BASOVÝ KLÍČ", 0, twin, plain);
            B(mus, "STRUNA", 7, framed, light);
            B(mus, "VINYL YARD", 9, block, wide, "RECORDS", BusinessIcon.Record);

            B(fur, "DUBOVÝ DŮM", 0, framed, raised);
            B(fur, "PELÍŠEK", 3, block, plain, icon: BusinessIcon.Bed);
            B(fur, "TRUHLÍK", 7, cornice, bold);
            B(fur, "LUCERNA", 4, outline, light, "SVÍTIDLA", BusinessIcon.Lamp);
            B(fur, "POHODA", 11, twin, plain);

            B(ser, "POMNĚNKA", 10, stripe, slant, "KVĚTINY", BusinessIcon.Flower);
            B(ser, "TIKTAK", 0, framed, plain, "HODINÁŘ", BusinessIcon.Clock);
            B(ser, "HŘEBÍK", 4, block, bold, "ŽELEZÁŘSTVÍ", BusinessIcon.Gear);
            B(ser, "BUBLINKA", 11, outline, plain, "PRÁDELNA", BusinessIcon.Drop);
            B(ser, "PSANÍČKO", 6, block, plain, "POŠTA", BusinessIcon.Envelope, extras: StorefrontExtras.Hanging);
            B(ser, "KLÍČEK", 2, framed, bold, "ZÁMEČNICTVÍ");
            B(ser, "SVĚT CEST", 3, stripe, wide, "CESTOVKA", BusinessIcon.Balloon);
            B(ser, "FIALKA", 8, cornice, light, "KVĚTINY", BusinessIcon.Flower);

            B(off, "NORVIA", 3, outline, wide, "POJIŠŤOVNA", BusinessIcon.Diamond);
            B(off, "KVADRANT", 4, block, wide, "DATA");
            B(off, "SEVERKA", 9, block, plain, "ENERGIE", BusinessIcon.Star);
            B(off, "LIPOVÁ", 1, framed, plain, "SPOŘITELNA", BusinessIcon.Leaf);
            B(off, "KRUŽÍTKO", 5, outline, light, "ATELIÉR", BusinessIcon.Diamond);
            B(off, "ORBITKA", 3, block, slant, "SOFTWARE", BusinessIcon.Record);
            B(off, "BRÁZDA A SYN", 0, framed, plain, "ADVOKÁTI", BusinessIcon.Key);
            B(off, "MERIDIA", 9, outline, wide, "PROJEKT", BusinessIcon.Bars);
            B(off, "VOSTOK", 2, block, bold, "REALITY", BusinessIcon.Key);
            B(off, "KOMPAS", 4, framed, plain, "PORADENSTVÍ", BusinessIcon.Diamond);
            B(off, "HOLUB", 10, block, bold, "KURÝŘI", BusinessIcon.Envelope);

            B(ind, "BRONEK", 5, framed, bold, "STROJÍRNY");
            B(ind, "DORAN", 3, block, wide, "SKLADY", BusinessIcon.Blocks);
            B(ind, "JEŘÁBEK", 5, framed, bold, "MLÝNY", BusinessIcon.Leaf);
            B(ind, "TRUMPETA", 2, block, bold, "KOVOVÝROBA");
            B(ind, "VLNA", 3, stripe, bold, "PAPÍRNY", BusinessIcon.Drop);
            B(ind, "KOTVA", 3, block, bold, "PŘEKLADIŠTĚ", BusinessIcon.Blocks);
            B(ind, "RUDOŠ", 2, framed, bold, "CIHELNY", BusinessIcon.Chimney);
            B(ind, "KOZLÍK", 1, twin, bold, "PIVOVAR", BusinessIcon.Wineglass);
            B(ind, "JISKRA", 5, stripe, bold, "SKLÁRNY", BusinessIcon.Chimney);
            B(ind, "MRAVENEC", 5, block, wide, "LOGISTIKA", BusinessIcon.Cart);
            B(ind, "NITKA", 3, framed, bold, "TEXTILKA", BusinessIcon.Chimney);
        }

        public static IReadOnlyList<Business> All => Rows;

        public static string TradeWord(BusinessCategory c) => Trades[(int)c].Word;

        // ------------------------------------------------------------ family firms

        static readonly string[] Surnames =
        {
            "NOVÁK", "SVOBODA", "NOVOTNÝ", "DVOŘÁK", "ČERNÝ", "PROCHÁZKA", "KUČERA", "VESELÝ", "HORÁK", "NĚMEC", "POKORNÝ",
            "MAREK", "POSPÍŠIL", "HÁJEK", "JELÍNEK", "KRÁL", "RŮŽIČKA", "BENEŠ", "FIALA", "SEDLÁČEK", "DOLEŽAL", "ZEMAN",
            "KOLÁŘ", "NAVRÁTIL", "ČERMÁK", "VANĚK", "URBAN", "BLAŽEK", "KŘÍŽ", "KOVÁŘ", "BARTOŠ", "VLČEK", "POLÁK", "MUSIL",
            "ŠIMEK", "KOPECKÝ", "KONEČNÝ", "MALÝ", "HOLUB", "ŠTĚPÁNEK", "KADLEC", "DOSTÁL", "SOUKUP", "STANĚK", "MAREŠ",
            "MORAVEC", "SÝKORA", "TICHÝ", "VÁVRA", "MATOUŠEK", "ŘÍHA", "BUREŠ", "ŠEVČÍK", "HRUŠKA", "MAŠEK", "PAVLÍK",
            "DUŠEK", "JANDA", "HAVLÍK", "MICHÁLEK",
        };

        public static int SurnameCount => Surnames.Length;

        /// <summary>A family firm: the colours and manner of a registry row, under a surname.</summary>
        public static Business Independent(Business like, int surname) => new Business
        {
            Name = Surnames[(surname % Surnames.Length + Surnames.Length) % Surnames.Length], Trade = like.Trade,
            Category = like.Category, Icon = like.Icon, Back = like.Back, Ink = like.Ink, Accent = like.Accent, Style = like.Style,
            Lettering = like.Lettering, Districts = like.Districts, Extras = like.Extras, Independent = true
        };

        /// <summary>How likely a category is on a shop front of a district.</summary>
        public static double Weight(DistrictType d, BusinessCategory c)
        {
            if (c >= BusinessCategory.Office) return 0;
            // Bakery Cafe Restaurant Supermarket Pharmacy Bookshop Clothing Electronics Toys Barber Hotel Cinema Music Furniture Services
            switch (d)
            {
                case DistrictType.Historic: return Historics[(int)c];
                case DistrictType.Commercial: return Commercials[(int)c];
                case DistrictType.Business: return Financials[(int)c];
                case DistrictType.Waterfront: return Waterfronts[(int)c];
                case DistrictType.Residential: return Residentials[(int)c];
                case DistrictType.Industrial: return Industrials[(int)c];
                default: return Suburbans[(int)c];
            }
        }

        static readonly double[]
            Historics = { 3, 4, 3, 1, 1, 2.5, 2, 0.5, 2, 1, 1, 0.5, 1, 0.5, 2 },
            Commercials = { 1.5, 2, 2, 2, 1, 1.5, 4, 3, 1.5, 1, 0.5, 0.7, 1, 1, 2 },
            Financials = { 0, 3, 2.5, 1, 1, 0, 0, 2, 0, 1, 1, 0, 0, 0, 2.5 },
            Waterfronts = { 1, 4, 4, 0.5, 0, 0, 1, 0, 0, 0, 2, 0, 1, 0, 1 },
            Residentials = { 3, 1.5, 1, 4, 2, 0, 0, 0, 0.7, 2, 0, 0, 0, 0.7, 3 },
            Industrials = { 0, 1, 1, 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 2 },
            Suburbans = { 2, 0, 0, 4, 1, 0, 0, 0, 0, 0, 0, 0, 0, 1, 2 };
    }
}
