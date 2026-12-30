using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace TerribleTransit.Crew
{
    /// <summary>Reads the layout JSON into <see cref="CrewLayout"/> without UnityEngine. Throws FormatException on bad or missing data.</summary>
    public static class CrewLayoutJson
    {
        public static CrewLayout Parse(string json)
        {
            if (json == null) throw new ArgumentNullException(nameof(json));
            int at = 0;
            var root = Obj(Value(json, ref at));
            var l = new CrewLayout
            {
                halfWidth = Num(root, "halfWidth"), halfLength = Num(root, "halfLength"), floorY = Num(root, "floorY"), roofY = Num(root, "roofY"),
                crewRadius = Num(root, "crewRadius"), crewHeight = Num(root, "crewHeight"), crewEye = Num(root, "crewEye"), zoneRadius = Num(root, "zoneRadius"),
                seatWidth = Num(root, "seatWidth"), seatLength = Num(root, "seatLength"),
                doors = Map(root, "doors", o => new CrewLayout.Door { id = Str(o, "id"), z = Num(o, "z"), width = Num(o, "width") }),
                solids = Map(root, "solids", Solid), roofSolids = Map(root, "roofSolids", Solid),
                stations = Map(root, "stations", o => new CrewLayout.Station { id = Str(o, "id"), x = Num(o, "x"), y = Num(o, "y"), z = Num(o, "z"), eye = o.TryGetValue("eye", out var e) && e is double ed ? (float)ed : 0f }),
                seats = Map(root, "seats", o => new CrewLayout.Spot { x = Num(o, "x"), z = Num(o, "z") })
            };
            l.ceilingY = Optional(root, "ceilingY"); l.doorHeight = Optional(root, "doorHeight"); l.seatHeight = Optional(root, "seatHeight");
            if (root.ContainsKey("poles")) l.poles = Map(root, "poles", o => new CrewLayout.Pole { x = Num(o, "x"), z = Num(o, "z"), y0 = Num(o, "y0"), y1 = Num(o, "y1"), r = Num(o, "r") });
            if (root.ContainsKey("rails")) l.rails = Map(root, "rails", o => new CrewLayout.Rail { x = Num(o, "x"), y = Num(o, "y"), z0 = Num(o, "z0"), z1 = Num(o, "z1"), r = Num(o, "r") });
            var h = Obj(Get(root, "hatch")); l.hatch = new CrewLayout.Hatch { x = Num(h, "x"), z = Num(h, "z"), size = Num(h, "size") };
            var w = Obj(Get(root, "roofWalk")); l.roofWalk = new CrewLayout.Walk { x0 = Num(w, "x0"), x1 = Num(w, "x1"), z0 = Num(w, "z0"), z1 = Num(w, "z1") };
            var k = Obj(Get(root, "roofWork")); l.roofWork = new CrewLayout.Work { x = Num(k, "x"), z = Num(k, "z") };
            if (root.TryGetValue("stepWell", out var sw) && sw is Dictionary<string, object> swo)
            {
                float run = Num(swo, "run"); int risers = (int)Num(swo, "risers");
                if (!(run > 0f) || risers < 1) throw new FormatException("layout: bad stepWell");
                l.stepWell = new CrewLayout.StepWell { run = run, risers = risers };
            }
            return l;
        }

        static CrewLayout.Solid Solid(Dictionary<string, object> o) =>
            new CrewLayout.Solid { id = Str(o, "id"), x = Num(o, "x"), y = Num(o, "y"), z = Num(o, "z"), w = Num(o, "w"), h = Num(o, "h"), l = Num(o, "l") };

        static object Get(Dictionary<string, object> o, string key) => o.TryGetValue(key, out var v) ? v : throw new FormatException("layout: missing " + key);
        static Dictionary<string, object> Obj(object v) => v as Dictionary<string, object> ?? throw new FormatException("layout: object expected");
        static float Optional(Dictionary<string, object> o, string key) => o.ContainsKey(key) ? Num(o, key) : 0f;
        static float Num(Dictionary<string, object> o, string key) => Get(o, key) is double d ? (float)d : throw new FormatException("layout: number expected for " + key);
        static string Str(Dictionary<string, object> o, string key) => Get(o, key) as string ?? throw new FormatException("layout: text expected for " + key);

        static T[] Map<T>(Dictionary<string, object> o, string key, Func<Dictionary<string, object>, T> make)
        {
            var list = Get(o, key) as List<object> ?? throw new FormatException("layout: array expected for " + key);
            var result = new T[list.Count];
            for (int i = 0; i < list.Count; i++) result[i] = make(Obj(list[i]));
            return result;
        }

        static char Peek(string s, ref int at)
        {
            while (at < s.Length && (char.IsWhiteSpace(s[at]) || s[at] == '﻿')) at++;
            return at < s.Length ? s[at] : throw new FormatException("layout: unexpected end");
        }

        static void Expect(string s, ref int at, char c)
        {
            if (Peek(s, ref at) != c) throw new FormatException("layout: expected '" + c + "' at " + at);
            at++;
        }

        static object Value(string s, ref int at)
        {
            char c = Peek(s, ref at);
            if (c == '{')
            {
                at++;
                var o = new Dictionary<string, object>();
                while (Peek(s, ref at) != '}')
                {
                    var key = Text(s, ref at); Expect(s, ref at, ':'); o[key] = Value(s, ref at);
                    if (Peek(s, ref at) != '}') Expect(s, ref at, ',');
                }
                at++; return o;
            }
            if (c == '[')
            {
                at++;
                var a = new List<object>();
                while (Peek(s, ref at) != ']')
                {
                    a.Add(Value(s, ref at));
                    if (Peek(s, ref at) != ']') Expect(s, ref at, ',');
                }
                at++; return a;
            }
            if (c == '"') return Text(s, ref at);
            int start = at;
            while (at < s.Length && ",}] \t\r\n".IndexOf(s[at]) < 0) at++;
            var word = s.Substring(start, at - start);
            if (word == "true") return true;
            if (word == "false") return false;
            if (word == "null") return null;
            return double.TryParse(word, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : throw new FormatException("layout: bad value at " + start);
        }

        static string Text(string s, ref int at)
        {
            Expect(s, ref at, '"');
            var b = new StringBuilder();
            while (at < s.Length && s[at] != '"')
            {
                char c = s[at++];
                if (c == '\\' && at < s.Length)
                {
                    c = s[at++];
                    if (c == 'n') c = '\n';
                    else if (c == 't') c = '\t';
                    else if (c == 'u' && at + 4 <= s.Length) { c = (char)int.Parse(s.Substring(at, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture); at += 4; }
                }
                b.Append(c);
            }
            Expect(s, ref at, '"');
            return b.ToString();
        }
    }
}
