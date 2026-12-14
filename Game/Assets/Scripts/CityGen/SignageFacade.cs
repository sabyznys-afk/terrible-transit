using System;
using System.Collections.Generic;

namespace TerribleTransit.CityGen
{
    public static partial class Signage
    {
        /// <summary>
        /// Where a building's front can carry a board. The building is built as it will be drawn and its triangles are
        /// rastered onto the front plane, so signs follow whatever <see cref="Arch"/> does: they sit on plain wall or a
        /// blank fascia, never over glass, never behind a balcony or awning.
        /// Local coordinates of the footprint: x across the front, the front toward -z.
        /// </summary>
        internal sealed class FrontScan
        {
            public const float FasciaFrom = 2.2f;
            const float Du = 0.15f, Dv = 0.06f, VMin = 0.3f, DepthTolerance = 0.03f;

            readonly MeshData _mesh = new MeshData();
            float[] _wall, _any;
            bool[] _glass, _masonry;
            int[] _run;
            int _nx, _ny;
            float _x0, _vMax, _depthHalf;

            public void Scan(BuildingSpec spec, float vMax)
            {
                _mesh.Positions.Clear(); _mesh.Normals.Clear(); _mesh.Attributes.Clear(); _mesh.Triangles.Clear();
                Arch.Build(_mesh, spec, 0);

                var box = spec.Footprint;
                P2 ax = box.AxisX, az = box.AxisZ;
                float halfW = (float)box.Width * 0.5f, halfD = (float)box.Depth * 0.5f;
                _x0 = -halfW; _vMax = vMax; _depthHalf = halfD;
                _nx = Math.Max(1, (int)Math.Floor(box.Width / Du)); _ny = (int)((vMax - VMin) / Dv);
                int cells = _nx * _ny;
                if (_wall == null || _wall.Length < cells) { _wall = new float[cells]; _any = new float[cells]; _glass = new bool[cells]; _masonry = new bool[cells]; _run = new int[cells]; }
                for (int i = 0; i < cells; i++) { _wall[i] = _any[i] = float.MaxValue; _glass[i] = false; _masonry[i] = false; }

                var px = new float[3]; var py = new float[3]; var pz = new float[3];
                for (int t = 0; t < _mesh.TriangleCount; t++)
                {
                    for (int k = 0; k < 3; k++)
                    {
                        int v = _mesh.Triangles[t * 3 + k];
                        double dx = _mesh.Positions[v * 3] - box.Center.X, dz = _mesh.Positions[v * 3 + 2] - box.Center.Z;
                        px[k] = (float)(dx * ax.X + dz * ax.Z); pz[k] = (float)(dx * az.X + dz * az.Z); py[k] = _mesh.Positions[v * 3 + 1];
                    }
                    float minZ = Math.Min(pz[0], Math.Min(pz[1], pz[2]));
                    if (minZ > -halfD + 2.2f) continue;
                    float loX = Math.Min(px[0], Math.Min(px[1], px[2])), hiX = Math.Max(px[0], Math.Max(px[1], px[2]));
                    float loY = Math.Min(py[0], Math.Min(py[1], py[2])), hiY = Math.Max(py[0], Math.Max(py[1], py[2]));
                    if (hiY < VMin || loY > vMax) continue;

                    int a = _mesh.Triangles[t * 3];
                    double facing = -(_mesh.Normals[a * 3] * az.X + _mesh.Normals[a * 3 + 2] * az.Z);
                    bool front = facing > 0.99;
                    int surface = _mesh.Attributes[a * 2 + 1];
                    bool glass = surface == Surface.Lamp;
                    bool masonry = surface == Surface.PaintArch || surface == Surface.Brick || surface == Surface.Stone || surface == Surface.Concrete;

                    int i0 = Math.Max(0, (int)Math.Ceiling((loX - _x0) / Du - 0.5f)), i1 = Math.Min(_nx - 1, (int)Math.Floor((hiX - _x0) / Du - 0.5f));
                    int j0 = Math.Max(0, (int)Math.Ceiling((loY - VMin) / Dv - 0.5f)), j1 = Math.Min(_ny - 1, (int)Math.Floor((hiY - VMin) / Dv - 0.5f));
                    float area = (px[1] - px[0]) * (py[2] - py[0]) - (px[2] - px[0]) * (py[1] - py[0]);
                    // Anything at all standing further out, taken generously: every cell its bounds reach into.
                    int a0 = Math.Max(0, (int)Math.Floor((loX - _x0) / Du + 0.02f)), a1 = Math.Min(_nx - 1, (int)Math.Ceiling((hiX - _x0) / Du - 0.02f) - 1);
                    int b0 = Math.Max(0, (int)Math.Floor((loY - VMin) / Dv + 0.02f)), b1 = Math.Min(_ny - 1, (int)Math.Ceiling((hiY - VMin) / Dv - 0.02f) - 1);
                    for (int j = b0; j <= b1; j++)
                        for (int i = a0, c = j * _nx + a0; i <= a1; i++, c++)
                            if (minZ < _any[c]) _any[c] = minZ;
                    if (!front) continue;
                    for (int j = j0; j <= j1; j++)
                        for (int i = i0; i <= i1; i++)
                        {
                            int c = j * _nx + i;
                            {
                                float x = _x0 + (i + 0.5f) * Du, y = VMin + (j + 0.5f) * Dv;
                                float w1 = ((x - px[0]) * (py[2] - py[0]) - (px[2] - px[0]) * (y - py[0])) / area;
                                float w2 = ((px[1] - px[0]) * (y - py[0]) - (x - px[0]) * (py[1] - py[0])) / area;
                                if (w1 >= -0.001f && w2 >= -0.001f && w1 + w2 <= 1.001f)
                                {
                                    float z = pz[0] + (pz[1] - pz[0]) * w1 + (pz[2] - pz[0]) * w2;
                                    if (z < _wall[c]) { _wall[c] = z; _glass[c] = glass; _masonry[c] = masonry; }
                                }
                            }
                        }
                }

                // For each cell, how many cells upward are bare wall at the same depth.
                for (int i = 0; i < _nx; i++)
                    for (int j = _ny - 1; j >= 0; j--)
                    {
                        int c = j * _nx + i;
                        float z = _wall[c];
                        bool bare = z < float.MaxValue && !_glass[c] && _any[c] >= z - 0.015f && z <= -halfD + 1.6f && z >= -halfD - 0.85f;
                        _run[c] = !bare ? 0 : j + 1 < _ny && _run[c + _nx] > 0 && Math.Abs(_wall[c + _nx] - z) < DepthTolerance ? _run[c + _nx] + 1 : 1;
                    }
            }

            int Column(float u) => Math.Max(0, Math.Min(_nx - 1, (int)Math.Floor((u - _x0) / Du)));
            int Row(float v) => Math.Max(0, Math.Min(_ny - 1, (int)Math.Floor((v - VMin) / Dv)));

            /// <summary>
            /// True when the whole rectangle is flat wall with nothing in front of it, all at one depth (returned in z);
            /// <paramref name="masonry"/> also asks that it is not a door, shutter or panel.
            /// </summary>
            public bool Bare(float u0, float u1, float v0, float v1, bool masonry, out float z)
            {
                z = 0f;
                if (u0 < _x0 || u1 > -_x0 || v0 < VMin || v1 > _vMax) return false;
                int i0 = Column(u0), i1 = Column(u1 - 0.001f), j0 = Row(v0), j1 = Row(v1 - 0.001f);
                z = _wall[j0 * _nx + i0];
                for (int i = i0; i <= i1; i++)
                {
                    if (_run[j0 * _nx + i] < j1 - j0 + 1 || Math.Abs(_wall[j0 * _nx + i] - z) >= DepthTolerance) return false;
                    if (masonry)
                        for (int j = j0; j <= j1; j++)
                            if (!_masonry[j * _nx + i]) return false;
                }
                return true;
            }

            /// <summary>The nearest anything comes to the street over a rectangle (most negative local z).</summary>
            public float Front(float u0, float u1, float v0, float v1)
            {
                float best = float.MaxValue;
                for (int i = Column(u0); i <= Column(u1 - 0.001f); i++)
                    for (int j = Row(v0); j <= Row(v1 - 0.001f); j++)
                        best = Math.Min(best, _any[j * _nx + i]);
                return best;
            }

            bool Pane(int c) => _glass[c] && _wall[c] <= -_depthHalf + 1.6f && _any[c] >= _wall[c] - 0.015f;

            /// <summary>
            /// Shop windows between x = from and x = to: clear glass with a sill 0.4 to 1.6 m up (doors reach lower), at
            /// least <paramref name="minWidth"/> wide and 0.7 high. Each is u0, u1, sill, head, depth of the glass.
            /// </summary>
            public void Windows(float from, float to, float minWidth, List<(float U0, float U1, float V0, float V1, float Z)> found)
            {
                found.Clear();
                int first = Math.Max(0, (int)Math.Ceiling((from - _x0) / Du)), last = Math.Min(_nx - 1, (int)Math.Floor((to - _x0) / Du) - 1);
                int lowest = Math.Max(1, Row(0.4f)), highest = Row(1.6f);
                int start = -1, sill = 0, head = 0; float depth = 0f;
                for (int i = first; i <= last + 1; i++)
                {
                    int bottom = -1, top = 0;
                    if (i <= last)
                        for (int j = lowest; j <= highest; j++)
                        {
                            if (!Pane(j * _nx + i) || Pane((j - 1) * _nx + i)) continue;
                            top = j;
                            while (top + 1 < _ny && Pane((top + 1) * _nx + i) && Math.Abs(_wall[(top + 1) * _nx + i] - _wall[j * _nx + i]) < DepthTolerance) top++;
                            if ((top - j + 1) * Dv >= 0.7f && VMin + (top + 1) * Dv <= 4.6f) { bottom = j; break; }
                        }
                    bool same = bottom >= 0 && start >= 0 && Math.Abs(bottom - sill) <= 1 && Math.Abs(_wall[bottom * _nx + i] - depth) < DepthTolerance;
                    if (same) { sill = Math.Max(sill, bottom); head = Math.Min(head, top); continue; }
                    if (start >= 0 && (i - start) * Du >= minWidth)
                        found.Add((_x0 + start * Du, _x0 + i * Du, VMin + sill * Dv, VMin + (head + 1) * Dv, depth));
                    start = -1;
                    if (bottom >= 0) { start = i; sill = bottom; head = top; depth = _wall[bottom * _nx + i]; }
                }
            }

            /// <summary>
            /// The lowest bare rectangle of at least height x width between x = from and x = to. Returns its bottom, its
            /// run of x and the depth of the wall.
            /// </summary>
            public bool Find(float from, float to, float height, float width, out float v0, out float u0, out float u1, out float z,
                             float minV = FasciaFrom)
            {
                v0 = u0 = u1 = z = 0f;
                int rows = (int)Math.Ceiling(height / Dv);
                int first = Math.Max(0, (int)Math.Ceiling((from - _x0) / Du)), last = Math.Min(_nx - 1, (int)Math.Floor((to - _x0) / Du) - 1);
                for (int j = Math.Max(0, (int)Math.Ceiling((minV - VMin) / Dv)); j + rows <= _ny; j++)
                {
                    int start = -1; float depth = 0f;
                    for (int i = first; i <= last + 1; i++)
                    {
                        bool ok = i <= last && _run[j * _nx + i] >= rows;
                        if (ok && start >= 0 && Math.Abs(_wall[j * _nx + i] - depth) >= DepthTolerance) ok = false;
                        if (ok) { if (start < 0) { start = i; depth = _wall[j * _nx + i]; } continue; }
                        if (start >= 0 && (i - start) * Du >= width)
                        {
                            v0 = VMin + j * Dv; u0 = _x0 + start * Du; u1 = _x0 + i * Du; z = depth;
                            return true;
                        }
                        // A step in depth starts a new run at this column.
                        start = -1;
                        if (i <= last && _run[j * _nx + i] >= rows) { start = i; depth = _wall[j * _nx + i]; }
                    }
                }
                return false;
            }
        }
    }
}
