using System;
using System.Collections.Generic;
using TerribleTransit.Contracts;

namespace TerribleTransit.Routes
{
    /// <summary>Generates exactly-150 m greybox chunks (straight or circular arc) so authors only write a few lines.</summary>
    public static class ChunkBuilder
    {
        public const int Segments = 60;      // 2.5 m per segment => < 1 deg tangent step even on a 90 deg chunk

        /// <summary>heading 0 deg = +Z, positive turn = right (+X). Returns the chunk and the end pose for chaining.</summary>
        public static ChunkData Build(string id, int stage, Float3 start, float headingDeg, float turnDeg, float[] stops, out Float3 endPos, out float endHeadingDeg)
        {
            const float L = RouteConstants.ChunkLengthMeters;
            var pts = new Float3[Segments + 1];
            float h0 = headingDeg * MathF.PI / 180f, turn = turnDeg * MathF.PI / 180f;
            pts[0] = start;
            if (Math.Abs(turn) < 1e-6f)
            {
                for (int i = 1; i <= Segments; i++) pts[i] = start + new Float3(MathF.Sin(h0), 0, MathF.Cos(h0)) * (L * i / Segments);
            }
            else
            {
                float R = L / Math.Abs(turn); float sgn = Math.Sign(turn);
                for (int i = 1; i <= Segments; i++)
                {
                    float a = turn * i / Segments;                       // heading change so far
                    // position on the circle: integrate heading exactly
                    float x = sgn * R * (MathF.Cos(h0) - MathF.Cos(h0 + a));
                    float z = sgn * R * (MathF.Sin(h0 + a) - MathF.Sin(h0));
                    pts[i] = new Float3(start.X + x, start.Y, start.Z + z);
                }
            }
            endPos = pts[Segments]; endHeadingDeg = headingDeg + turnDeg;
            return new ChunkData { Id = id, Stage = stage, Points = pts, Stops = stops ?? Array.Empty<float>() };
        }
    }
}