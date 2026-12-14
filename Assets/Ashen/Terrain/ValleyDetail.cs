using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;
using Random = Unity.Mathematics.Random;

namespace Ashen
{
    // The backdrop and roadside set dressing are each one static mesh. Neither
    // participates in navigation or the Voxer edits on the playable floor.
    static class ValleyDetail
    {
        static Color32 Pigment(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 0);
        static readonly Color32 Iron = Pigment(0x514343), Rust = Pigment(0xA45833),
            Brass = Pigment(0xCE8D40), Coal = Pigment(0x37343A), Sand = Pigment(0xBFA68F);

        // A 2 m inside edge overlaps the Voxer skirt. Vertex spacing increases
        // with distance. Only some 3k triangles cover the background.
        public static void Horizon(Mesh target, int seed, ValleyBiome biome)
        {
            var b = new DetailMesh();
            var (shadow, light) = biome switch
            {
                ValleyBiome.Quarry => (Pigment(0x485D71), Pigment(0x738C9B)),
                ValleyBiome.Sulphur => (Pigment(0x746546), Pigment(0x87764A)),
                ValleyBiome.Caldera => (Pigment(0x453943), Pigment(0x654344)),
                _ => (Pigment(0x6C534B), Pigment(0x76574B))
            };
            var rng = Random.CreateFromIndex(((uint)seed & 0x7fffffff) + 29);
            float2 phase = rng.NextFloat2(-90, 90);
            float[] rings = { 0, 3, 6, 10, 16, 25, 40, 65, 110, 200 };
            for (int edge = 0; edge < 4; edge++)
            {
                int steps = edge % 2 == 0 ? 32 : 64;
                for (int band = 1; band < rings.Length; band++)
                {
                    Vector3 a = Point(-1, rings[band - 1]), d = Point(-1, rings[band]);
                    for (int j = 1; j <= steps; j++)
                    {
                        float t = 2f * j / steps - 1;
                        Vector3 next = Point(t, rings[band - 1]), outer = Point(t, rings[band]);
                        Color32 color = rng.NextFloat() < .67f ? shadow : light;
                        b.Tri(a, next, outer, color);
                        b.Tri(a, outer, d, color);
                        a = next;
                        d = outer;
                    }
                }
                Vector3 Point(float t, float offset)
                {
                    float u = 30 + offset, v = 62 + offset;
                    float2 pos = edge switch
                    {
                        0 => new float2(t * u, -v),
                        1 => new float2(u, t * v),
                        2 => new float2(-t * u, v),
                        _ => new float2(-u, -t * v)
                    };
                    float level = math.smoothstep(2, 15, offset);
                    float crest = 7 + 6 * noise.snoise(pos * .063f + phase)
                                    + 3 * noise.snoise(pos * .15f + phase);
                    return new Vector3(pos.x, -1.1f + level * math.max(1, crest), pos.y);
                }
            }
            b.Upload(target);
        }

        public static void Wayside(Mesh target, int seed, Valley valley, ValleyBiome biome,bool city=false)
        {
            var b = new DetailMesh();
            var rng = Random.CreateFromIndex(((uint)seed & 0x7fffffff) + 37);
            // Vary the silhouette and materials without adding renderers or draws.
            var (pipe, band, cap, spire) = biome switch
            {
                ValleyBiome.Quarry => (Pigment(0x566F83), Pigment(0xE89A40), Pigment(0xDAE3DD), 2.15f),
                ValleyBiome.Sulphur => (Pigment(0x397971), Pigment(0xCA814B), Pigment(0xDACF77), .83f),
                ValleyBiome.Caldera => (Pigment(0x483D43), Pigment(0xCF6031), Pigment(0xF0A758), 1.68f),
                _ => (Rust, Brass, Sand, 1.25f)
            };
            Color32[] shale = biome switch
            {
                ValleyBiome.Quarry => new[] { Coal, Pigment(0x526578), Pigment(0x94ACBB), Pigment(0x7FA2BA), cap },
                ValleyBiome.Sulphur => new[] { Iron, Pigment(0x796538), Pigment(0xA4974B), pipe, cap },
                ValleyBiome.Caldera => new[] { Coal, Pigment(0x4F3C46), Pigment(0x6E4141), Iron, Pigment(0x994233) },
                _ => new[] { Iron, Coal, Pigment(0x836351), Pigment(0x715549), Pigment(0xB6784D) }
            };
            for (int side = -1; side <= 1; side += 2)
            {
                // Talus falls towards the road in small fans.
                for (int i = 0; i < 49; i++)
                {
                    float slopeX = rng.NextFloat(13.7f, 18f)+(city?9:0), slopeZ = rng.NextFloat(-51, 51);
                    for (int j = 0; j < 5; j++)
                    {
                        float x = side * (slopeX + rng.NextFloat(-.62f, .55f));
                        float z = slopeZ + rng.NextFloat(-1.5f, 1.5f);
                        float r = rng.NextFloat(.12f, .68f) / (1 + j * .43f);
                        Vector3 p = new Vector3(x, valley.Height(x, z) - r * .34f, z);
                        Vector3 tip = p + new Vector3(-side * .37f, spire, -.2f) * r;
                        var color = shale[rng.NextInt(shale.Length)];
                        float theta = rng.NextFloat(0, 6.28f);
                        for (int face = 0; face < 5; face++)
                        {
                            float a = theta + face * 1.2566371f;
                            float d = a + 1.2566371f;
                            Vector3 first = p + new Vector3(math.cos(a), 0, math.sin(a)) * r;
                            Vector3 next = p + new Vector3(math.cos(d), 0, math.sin(d)) * r;
                            b.Tri(first, tip, next, color);
                        }
                    }
                }
                for (int step = -5; step <= 5; step++)
                {
                    if (step == 0 || step == side * 3) continue;
                    float x = (city?22.48f:13.48f) * side, z = step * 9;
                    float top = valley.Height(x, z);
                    Vector3 p = new Vector3(x, top, z);
                    b.Box(p, .4f, .43f, .42f, Iron);
                    b.Box(p + Vector3.up * .41f, .23f, .47f, .19f, Coal);
                    b.Box(p + Vector3.up * .69f, .24f, .09f, .2f, band);
                    b.Box(p + Vector3.up * .85f, .27f, .1f, .22f, cap);
                }

                // Rusting exposed sections of an old surface conduit. Broken ends
                // are capped; rings and supports share a single draw call.
                for (int j = 0; j < 5; j++)
                {
                    float x = side * (city?23.2f:14.2f);
                    float z = -46 + 18 * j + rng.NextFloat(0, 3);
                    float level = .71f + valley.Height(x, z);
                    var p = new Vector3(x, level, z);
                    int sections = rng.NextInt(2, 5);
                    const float pitch = 3.1f;
                    b.Pipe(p, pitch * sections, .33f, pipe);
                    for (int joint = 0; joint <= sections; joint++)
                    {
                        Vector3 n = p + Vector3.forward * (pitch * joint);
                        b.Pipe(n - Vector3.forward * .14f, .28f, .42f, Coal);
                        b.Pipe(n - Vector3.forward * .065f, .13f, .433f, band);
                        b.Box(n - Vector3.up * .66f, .56f, .89f, .51f, Iron);
                    }
                }
            }
            b.Upload(target);
        }

        sealed class DetailMesh
        {
            readonly List<Vector3> _p = new(19000);
            readonly List<Vector3> _n = new(19000);
            readonly List<Color32> _c = new(19000);
            readonly List<int> _indices = new(26000);

            void Add(Vector3 p, Vector3 n, Color32 c)
            {
                _p.Add(p);
                _n.Add(n);
                _c.Add(c);
            }

            public void Tri(Vector3 a, Vector3 b, Vector3 c, Color32 color)
            {
                int index = _p.Count;
                Vector3 n = Vector3.Cross(b - a, c - a).normalized;
                Add(a, n, color); Add(b, n, color); Add(c, n, color);
                _indices.Add(index); _indices.Add(index + 1); _indices.Add(index + 2);
            }

            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color32 color)
            {
                int index = _p.Count;
                Vector3 n = Vector3.Cross(b - a, c - a).normalized;
                Add(a, n, color); Add(b, n, color); Add(c, n, color); Add(d, n, color);
                _indices.Add(index); _indices.Add(index + 1); _indices.Add(index + 2);
                _indices.Add(index); _indices.Add(index + 2); _indices.Add(index + 3);
            }

            public void Box(Vector3 p, float width, float height, float depth, Color32 color)
            {
                Vector3 x = Vector3.right * width, y = Vector3.up * height, z = Vector3.forward * depth;
                Vector3 a = p - (x + z) * .5f;
                Quad(a, a + y, a + x + y, a + x, color);
                Quad(a + x, a + x + y, a + x + z + y, a + x + z, color);
                Quad(a + x + z, a + x + z + y, a + z + y, a + z, color);
                Quad(a + z, a + z + y, a + y, a, color);
                Quad(a + y, a + y + z, a + x + y + z, a + x + y, color);
            }

            public void Pipe(Vector3 p, float length, float radius, Color32 color)
            {
                Vector3 end = length * Vector3.forward;
                for (int j = 0; j < 8; j++)
                {
                    float t = math.PI * .25f * j;
                    Vector3 a = p + radius * new Vector3(math.cos(t), math.sin(t), 0);
                    t += math.PI * .25f;
                    Vector3 b = p + radius * new Vector3(math.cos(t), math.sin(t), 0);
                    Quad(a, b, b + end, a + end, color);
                    Tri(p, b, a, Coal);
                    Tri(p + end, a + end, b + end, Coal);
                }
            }

            public void Upload(Mesh target)
            {
                target.Clear();
                target.SetVertices(_p);
                target.SetNormals(_n);
                target.SetColors(_c);
                target.SetTriangles(_indices, 0);
            }
        }
    }
}
