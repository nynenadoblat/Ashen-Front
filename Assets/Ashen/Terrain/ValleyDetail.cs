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
        // with distance. The harbour overview also sees the outer slopes from above.
        public static void Horizon(Mesh target, int seed, ValleyBiome biome, RectInt bounds)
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
            float[] rings = bounds.width>0
                ? new float[]{ 0, 3, 6, 10, 14, 18, 23, 28, 34, 40, 47, 55, 64, 74, 86, 100, 118, 140, 170, 210, 270 }
                : new float[]{ 0, 3, 6, 10, 16, 25, 40, 65, 110, 200 };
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
                    // At maximum width the eastern or western foothills lie beyond
                    // the last near chunk. Continue them over the same horizon mesh.
                    if ((edge == 1 && bounds.xMax == 28) || (edge == 3 && bounds.xMin == -28))
                        level = math.max(level, math.smoothstep(0, 7, offset) * (1 - math.smoothstep(46, 62, math.abs(pos.y))));
                    float crest = 7 + 6 * noise.snoise(pos * .063f + phase)
                                    + 3 * noise.snoise(pos * .15f + phase);
                    return new Vector3(pos.x, -1.1f + level * math.max(1, crest), pos.y);
                }
            }
            b.Upload(target);
        }

        public static void Wayside(Mesh target, int seed, Valley valley, ValleyBiome biome)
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
                    float slopeX = rng.NextFloat(13.7f, 18f), slopeZ = rng.NextFloat(-51, 51);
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
                    float x = 13.48f * side, z = step * 9;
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
                    float x = side * 14.2f;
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

        // The inside edge of each curtain is the build limit. All static geometry
        // stays outside that rectangle and outside the 4.5 m south entrance.
        public static void Perimeter(Mesh target, int seed, Valley valley, RectInt bounds)
        {
            var b = new DetailMesh();
            var rng = Random.CreateFromIndex(((uint)seed & 0x7fffffff) + 39);
            float w = bounds.xMin, e = bounds.xMax, s = bounds.yMin, n = bounds.yMax;
            var steel = Pigment(0x56606B);
            var rim = Pigment(0x929A9C);
            var enamel = Pigment(0x37404A);
            var glass = Pigment(0x86D3DD);
            var beacon = Pigment(0xFFCB62);
            var up = Vector3.up;

            // A recessed observation deck and an illuminated sight slit sit
            // between the armoured footing and the roof parapet of each tower.
            void Tower(float x, float z, bool gate, bool mast)
            {
                var p = new Vector3(x, 0, z);
                float h = gate ? 3.1f : mast ? 3.56f : 2.74f;
                b.Box(p - up * .23f, 2, .64f, 2, Coal);
                b.Box(p + up * .41f, 1.8f, h - 1.6f, 1.8f, steel);
                b.Box(p + up * (h - 1.19f), 1.94f, .21f, 1.94f, Brass);
                b.Box(p + up * (h - .98f), 1.66f, .68f, 1.66f, enamel);
                b.Box(p + up * (h - .80f), 1.68f, .19f, 1.68f, gate ? beacon : glass);
                b.Box(p + up * (h - .3f), 2, .19f, 2, rim);
                b.Box(p + up * (h - .11f), 1.65f, .11f, 1.65f, Coal);
                for (int i = -1; i <= 1; i += 2)
                {
                    var rib = p + Vector3.right * (i * .77f);
                    b.Box(rib + up * .36f, .23f, h - .66f, 1.91f, enamel);
                    b.Box(rib + up * (h - .26f), .27f, .19f, 1.96f, Brass);
                }
                if (!mast) return;
                var aerial = p + up * h;
                b.Box(aerial, .71f, .35f, .71f, steel);
                b.Box(aerial + up * .34f, .13f, 1.72f, .13f, rim);
                b.Box(aerial + up * 1.58f, .91f, .10f, .1f, Coal);
                b.Box(aerial + up * 2.06f, .21f, .21f, .21f, beacon);
            }

            void Curtain(Vector3 a, Vector3 end, bool near = false)
            {
                var dir = (end - a).normalized;
                var outwards = Vector3.Cross(up, dir);
                var rot = Quaternion.LookRotation(dir);
                float distance = Vector3.Distance(a, end);
                int bays = Mathf.CeilToInt(distance / 3.15f);
                float stride = distance / bays;
                float h = near ? .91f : 1.29f;
                for (int k = 0; k < bays; k++)
                {
                    var joint = a + dir * (k * stride);
                    var p = joint + dir * (stride * .5f) + outwards * .62f;
                    b.Box(p - up * .24f, .78f, h + .24f, stride - .035f, steel, rot);
                    b.Box(p + up * h, .92f, .135f, stride - .046f, enamel, rot);
                    b.Box(p + up * (h + .14f), .33f, .065f, stride - .37f, rim, rot);
                    b.Box(p + up * (h * .53f), .81f, .13f, stride - .45f, Coal, rot);
                    if (k == 0) continue;
                    var shoe = joint + outwards * .65f;
                    bool strong = k % 4 == 0;
                    float height = h + (strong ? .75f : .35f);
                    b.Box(shoe - up * .18f, 1.16f, height, strong ? .93f : .43f, Coal, rot);
                    b.Box(shoe + up * (height - .33f), 1.23f, .13f, strong ? .98f : .49f, Brass, rot);
                    if (!strong) continue;
                    b.Box(shoe + up * (height - .18f), 1, .21f, .76f, steel, rot);
                    b.Box(shoe + up * (height + .03f), .73f, .10f, .32f, glass, rot);
                }
            }

            Vector3 At(float x, float z) => new Vector3(x, 0, z);
            Curtain(At(w,s), At(-2.25f,s), true);
            Curtain(At(6.25f,s), At(e,s), true);
            Curtain(At(e,s), At(e,n));
            Curtain(At(e,n), At(w,n));
            Curtain(At(w,n), At(w,s));
            Tower(w-1, s-1, false, false);
            Tower(e+1, s-1, false, false);
            Tower(w-1, n+1, false, true);
            Tower(e+1, n+1, false, true);
            Tower(-1.25f, s-1, true, false);
            Tower(5.25f, s-1, true, false);
            Port(b, bounds);

            // Reinforced checkpoints lead up to the two gatehouses. The open
            // lane between x = -.25 and 4.25 is reserved for convoy traffic.
            for (int side = -1; side <= 1; side += 2)
            {
                for (int k = 0; k < 5; k++)
                {
                    var p = At(2 + side * 2.86f, s - 3.4f - 2.65f * k);
                    b.Box(p - up * .12f, .62f, .42f, .84f, Coal);
                    b.Box(p + up * .30f, .34f, .46f, .42f, steel);
                    b.Box(p + up * .76f, .36f, .17f, .45f, beacon);
                    if (k < 4) b.Box(p + up * .39f - Vector3.forward * 1.325f, .17f, .13f, 2.65f, Brass);
                }

                // Banded heat conduits sit on exterior brackets below the parapet.
                float pipeX = side < 0 ? w - 1.65f : e + 1.65f;
                int sections = Mathf.FloorToInt((n - s - 8) / 8);
                for (int j = 0; j < sections; j++)
                {
                    float z = s + 4 + j * 8;
                    if ((j + side) % 4 == 0) continue;
                    var basePoint = new Vector3(pipeX, .68f, z);
                    b.Pipe(basePoint, 7.83f, .28f, Rust);
                    for (int i = 0; i <= 2; i++)
                    {
                        var p = basePoint + Vector3.forward * (3.78f * i);
                        b.Pipe(p, .28f, .4f, Coal);
                        b.Pipe(p + Vector3.forward * .08f, .12f, .42f, Brass);
                        b.Box(p - up * .84f, .75f, .55f, .63f, Iron);
                    }
                }
            }

            // Keep the industrial fittings sparse. Rock shards take their height
            // directly from the resized surface and avoid the cut at the road.
            var shale = new[] { Iron, Coal, Pigment(0x836351), Pigment(0x715549), Pigment(0xB6784D) };
            for (int i = 0; i < 176; i++)
            {
                float x = rng.NextFloat(w, e), z = rng.NextFloat(s, n);
                float edge = rng.NextFloat(2.68f, 7.65f);
                switch (i % 4)
                {
                    case 0: x = w - edge; break;
                    case 1: x = e + edge; break;
                    case 2: z = n + edge; break;
                    default: z = s - edge; break;
                }
                if (math.abs(x) > 30 || (z < s && x < e - 3)) continue;
                for (int j = 0; j < 3; j++)
                {
                    float tx = x + rng.NextFloat(-.46f, .46f);
                    float tz = z + rng.NextFloat(-.46f, .46f);
                    float r = rng.NextFloat(.36f, .92f) / (1 + j * .65f);
                    var p = new Vector3(tx, valley.Height(tx, tz) - r * .34f, tz);
                    var peak = p + new Vector3(.32f, rng.NextFloat(.95f,2), -.17f) * r;
                    var color = shale[rng.NextInt(shale.Length)];
                    float angle = rng.NextFloat(0, 6.28f);
                    for (int k = 0; k < 5; k++)
                    {
                        float a = angle + 1.2566371f * k;
                        float d = a + 1.2566371f;
                        b.Tri(p + new Vector3(math.cos(a), 0, math.sin(a)) * r, peak,
                            p + new Vector3(math.cos(d), 0, math.sin(d)) * r, color);
                    }
                }
            }
            b.Upload(target);
        }

        // All of the pier uses south-relative positions. Moving the southern
        // wall carries the terminal with it, including its water and moorings.
        static void Port(DetailMesh b, RectInt bounds)
        {
            float south = bounds.yMin;
            Vector3 P(float x, float d, float h = 0) => new Vector3(x,h,south-d);
            var masonry = Pigment(0x8F8076);
            var edge = Pigment(0xDBC29B);
            var steel = Pigment(0x495764);
            var tar = Pigment(0x312F38);
            var paint = Pigment(0xFFBC43);
            float left = math.max(-29, bounds.xMin-3), right = bounds.xMax;
            // Pure blue is the AshenTalus water material marker.
            b.Quad(P(left,60+south,-.51f),P(left,2,-.51f),P(right,2,-.51f),P(right,60+south,-.51f),Pigment(0x0000FF));

            // Concrete quay, cargo finger and retaining walls on the two sides
            // of the entrance road. Keep the existing gate and road deck clear.
            float width = right-left-2;
            b.Box(P(left + width*.5f,2.6f,-1.5f),width,1.58f,1.3f,masonry);
            b.Box(P(-5.75f,6.1f,-1.34f),7.5f,1.48f,6,steel);
            b.Box(P(-5.75f,6.1f,.14f),7.5f,.12f,6,masonry);
            for(int side=-1;side<=1;side+=2)
            {
                float x=2+side*3.16f;
                b.Box(P(x,9.7f,-1.6f),.62f,1.66f,13.25f,steel);
                b.Box(P(x,9.7f,.06f),.66f,.19f,13.25f,masonry);
                for(int k=0;k<9;k++)
                    b.Box(P(x,3.72f+1.5f*k,.25f),.42f,.034f,1.24f,k%3==0?paint:edge);
            }
            // Alternating curb paint, rubber fenders and brass bollards.
            for(int i=0;i<12;i++)
            {
                float x=-9.16f+i*.62f;
                b.Box(P(x,8.93f,.2f),.61f,.10f,.3f,i%2==0?paint:tar);
                if(i%3!=0)continue;
                b.Box(P(x,9.14f,-.76f),.4f,.87f,.3f,tar);
                b.Box(P(x,8.68f,.2f),.28f,.43f,.3f,Coal);
                b.Box(P(x,8.68f,.63f),.43f,.12f,.4f,paint);
            }
            for(int k=0;k<8;k++)
                b.Box(P(-9.36f,3.52f+k*.73f,.2f),.25f,.14f,.71f,k%2==0?edge:steel);
            for(float x=left+.48f;x<right-2.45f;x+=1.0f)
            {
                if(x> -9.8f&&x<5.7f)continue;
                b.Box(P(x,3.09f,.08f),.95f,.15f,.36f,edge);
                b.Box(P(x,3.31f,-.86f),.15f,1.15f,.28f,steel);
            }
            // Pallet stacks leave a service aisle and a clear space for the load.
            Color32[] cargo = { Pigment(0xA54834), Pigment(0x477E82), Pigment(0xB87339), steel };
            for(int i=0;i<4;i++)
            {
                float x=-8.5f+1.34f*i;
                Container(b,P(x,7.37f,.2f),cargo[i]);
                if(i<3)Container(b,P(x,5.4f,.2f),cargo[(i+1)%4]);
                if(i==1)Container(b,P(x,5.4f,1.15f),cargo[2]);
            }
            Warehouse(b,P(-7.65f,2.4f,.26f));
            Crane(b,P(-4.02f,3.35f,0));
            // The access road ends on the roll-on deck of a freight lighter.
            Lighter(b,P(2,16.6f,0));
        }

        static void Lighter(DetailMesh b, Vector3 landing)
        {
            Vector3 At(float x,float h,float d)=>landing+new Vector3(x,h,-d);
            var hull=Pigment(0x3C4653);
            var deck=Pigment(0x847870);
            var amber=Pigment(0xF2AB47);
            var glass=Pigment(0x7DD7DE);
            var paint=Pigment(0xD1C09F);
            b.Box(At(0,-1,2.3f),10.2f,1,4.6f,hull);
            b.Box(At(0,-.32f,2.3f),10.32f,.22f,4.63f,Rust);
            b.Box(At(0,0,2.3f),10,.12f,4.54f,deck);
            b.Box(At(0,.09f,-.28f),2.76f,.08f,2.24f,Coal);
            for(int i=-1;i<=1;i+=2)
            {
                b.Box(At(i*1.24f,.18f,-.28f),.15f,.045f,2.24f,amber);
                for(int k=0;k<3;k++)
                    b.Box(At(i*(1.7f+k*1.38f),.12f,4.44f),.76f,.24f,.19f,Coal);
            }
            for(int i=0;i<4;i++)
                Container(b,At(-4.13f+1.34f*i,.12f,3.09f),i%2==0?Rust:Pigment(0x516665));
            for(int j=0;j<2;j++)Container(b,At(-4.13f+1.34f*j,.12f,1.1f),Brass);
            b.Box(At(3.45f,.12f,2.33f),2.56f,1.24f,3.03f,paint);
            b.Box(At(3.45f,1.37f,2.33f),2.68f,.18f,3.14f,Coal);
            b.Box(At(3.45f,1.55f,1.92f),2.25f,.77f,2.09f,Rust);
            b.Box(At(3.45f,1.76f,1.92f),2.28f,.4f,2.12f,glass);
            b.Box(At(3.45f,2.32f,1.92f),2.52f,.16f,2.36f,paint);
            b.Box(At(3.45f,2.48f,1.92f),.11f,1.48f,.11f,Coal);
            b.Box(At(3.45f,3.78f,1.92f),.82f,.12f,.12f,amber);
        }

        static void Container(DetailMesh b, Vector3 p, Color32 color)
        {
            b.Box(p,1.17f,.95f,1.78f,color);
            for(int i=-1;i<=1;i+=2)
            {
                b.Box(p+new Vector3(i*.51f,0,0),.088f,.99f,1.81f,Iron);
                b.Box(p+new Vector3(i*.255f,.13f,-.903f),.052f,.7f,.055f,Sand);
            }
            for(int i=-1;i<=1;i++)
                b.Box(p+new Vector3(.26f*i,.95f,0),.11f,.046f,1.64f,color);
        }

        static void Warehouse(DetailMesh b, Vector3 p)
        {
            var white=Pigment(0xEBDCC5);
            var steel=Pigment(0x505669);
            var gold=Pigment(0xE9AB49);
            var roof=Pigment(0x96193D);
            var roofLight=Pigment(0xBD2B50);
            var roofShade=Pigment(0x711734);
            b.Box(p-Vector3.up*.5f,4.36f,.65f,4.34f,Coal);
            b.Box(p+Vector3.up*.14f,4.06f,2.1f,4.02f,white);
            b.Box(p+Vector3.up*.14f,4.16f,.29f,4.16f,steel);
            b.Box(p+new Vector3(0,.16f,-2.02f),2.7f,2.04f,.13f,Coal);
            for(int k=0;k<5;k++)
                b.Box(p+new Vector3(0,.54f+.29f*k,-2.09f),2.38f,.24f,.07f,steel);
            for(int side=-1;side<=1;side+=2)
            {
                b.Box(p+new Vector3(side*1.4f,.16f,-2.09f),.2f,2.08f,.24f,gold);
                for(int i=-2;i<=2;i++)
                    b.Box(p+new Vector3(side*2.02f,.14f,i*.94f),.19f,2.1f,.14f,gold);
            }
            b.Box(p+new Vector3(0,1.95f,-2.18f),1.0f,.15f,.075f,Pigment(0x8CE6F5));
            // Longitudinal rolled metal sheets, separated by proud brass ribs.
            Vector3 Arch(int i,float z,float r=0)
            {
                float angle=math.PI*i/10;
                return p+new Vector3((2.23f+r)*math.cos(angle),2.23f+(1.46f+r)*math.sin(angle),z);
            }
            for(int i=0;i<10;i++)
            {
                b.Quad(Arch(i,-2.24f),Arch(i+1,-2.24f),Arch(i+1,2.24f),Arch(i,2.24f),
                    i<2||i>=8?roofShade:i<6?roofLight:roof);
                b.Tri(p+new Vector3(0,2.23f,-2.24f),Arch(i+1,-2.24f),Arch(i,-2.24f),roofShade);
                b.Tri(p+new Vector3(0,2.23f,2.24f),Arch(i,2.24f),Arch(i+1,2.24f),roofShade);
                for(int k=-2;k<=2;k++)
                {
                    float z=1.09f*k;
                    b.Quad(Arch(i,z-.078f,.06f),Arch(i+1,z-.078f,.06f),
                        Arch(i+1,z+.078f,.06f),Arch(i,z+.078f,.06f),gold);
                }
            }
        }

        static void Crane(DetailMesh b, Vector3 p)
        {
            Vector3 P(float x,float h,float z)=>p+new Vector3(x,h,z);
            var warm=Pigment(0xF5A72D);
            var sun=Pigment(0xFFCE55);
            var dark=Pigment(0x9C4D1D);
            var steel=Pigment(0x313849);
            var window=Pigment(0x6296A6);
            b.Box(P(0,-1.2f,0),2.7f,1.67f,2.7f,steel);
            b.Box(P(0,.47f,0),2.54f,.23f,2.54f,warm);
            for(int side=-1;side<=1;side+=2)
            {
                for(int j=-1;j<=1;j+=2)
                {
                    var foot=P(.98f*side,.67f,.98f*j);
                    b.Box(foot,.6f,.47f,.6f,dark);
                    b.Beam(foot,P(.59f*side,5.4f,.59f*j),.29f,warm);
                }
                for(int i=0;i<3;i++)
                {
                    float h=.97f+1.43f*i, d=.96f-.12f*i, s=i%2==0?1:-1;
                    b.Beam(P(d*s,h,d*side),P((d-.12f)*-s,h+1.43f,(d-.12f)*side),.15f,sun);
                    b.Beam(P(d*side,h,d*s),P((d-.12f)*side,h+1.43f,(d-.12f)*-s),.15f,sun);
                }
            }
            b.Box(P(0,5.25f,0),2.46f,.29f,2.26f,steel);
            b.Box(P(0,5.54f,0),2.28f,.37f,2.08f,sun);
            b.Box(P(.55f,5.89f,-.4f),1.42f,1.50f,1.36f,warm);
            b.Box(P(.55f,6.25f,-.4f),1.46f,.85f,1.4f,window);
            b.Box(P(.55f,7.10f,-.4f),1.53f,.18f,1.52f,steel);
            b.Box(P(.55f,6.25f,-1.1f),.1f,.85f,.12f,steel);
            b.Box(P(.09f,7.31f,-.42f),.23f,.28f,.23f,Pigment(0xFF572E));
            b.Box(P(-.6f,5.92f,1.12f),1.41f,1.76f,1.6f,dark);
            b.Box(P(-.6f,6.55f,1.12f),1.46f,.44f,1.65f,steel);
            b.Box(P(-.6f,7.52f,1.12f),1.47f,.22f,1.68f,warm);
            // Open truss, support stays and four-part lifting tackle.
            var arm=new Vector3(.42f,0,-.9075f);
            var cross=new Vector3(.9075f,0,.42f);
            Vector3 Jib(float along,float height,float side)=>P(-.45f,6.2f,0)+arm*along+Vector3.up*(height+.27f*along)+cross*side;
            var crown=Jib(.28f,2.52f,0);
            b.Beam(Jib(0,0,0),crown,.23f,warm);
            for(int j=-1;j<=1;j+=2)
            {
                float f=j*.44f;
                b.Beam(Jib(-1.15f,0,f),Jib(5.5f,0,f),.21f,warm);
                b.Beam(Jib(-1.15f,.73f,f),Jib(5.5f,.73f,f),.2f,sun);
                for(int i=0;i<8;i++)
                    b.Beam(Jib(-1.15f+.83f*i,i%2*.73f,f),Jib(-.32f+.83f*i,(1-i%2)*.73f,f),.13f,warm);
                b.Beam(crown,Jib(5.42f,.73f,f),.059f,steel);
                b.Beam(crown,Jib(-1.15f,.73f,f),.094f,steel);
                b.Beam(Jib(5.25f,0,f),Jib(5.25f,-4.14f,f),.064f,steel);
            }
            b.Beam(Jib(5.25f,-4.14f,-.62f),Jib(5.25f,-4.14f,.62f),.32f,warm);
            var hook=Jib(5.25f,-4.14f,0);
            for(int i=-1;i<=1;i+=2)
                b.Beam(hook,hook+new Vector3(.57f*i,-.75f,0),.071f,steel);
            Container(b,hook-Vector3.up*1.72f,Pigment(0xC45B32));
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

            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color32 color)
            {
                int index = _p.Count;
                Vector3 n = Vector3.Cross(b - a, c - a).normalized;
                Add(a, n, color); Add(b, n, color); Add(c, n, color); Add(d, n, color);
                _indices.Add(index); _indices.Add(index + 1); _indices.Add(index + 2);
                _indices.Add(index); _indices.Add(index + 2); _indices.Add(index + 3);
            }

            public void Box(Vector3 p, float width, float height, float depth, Color32 color)
                =>Box(p,width,height,depth,color,Quaternion.identity);

            public void Beam(Vector3 a, Vector3 b, float thickness, Color32 color)
            {
                var axis=(b-a).normalized;
                var across=Mathf.Abs(axis.y)>.98f?Vector3.forward:Vector3.up;
                var x=Vector3.Cross(across,axis).normalized*(thickness*.5f);
                var y=Vector3.Cross(axis,x);
                Quad(a-x-y,a-x+y,a+x+y,a+x-y,color);
                Quad(b-x-y,b+x-y,b+x+y,b-x+y,color);
                Quad(a+x-y,a+x+y,b+x+y,b+x-y,color);
                Quad(a-x-y,b-x-y,b-x+y,a-x+y,color);
                Quad(a-x+y,b-x+y,b+x+y,a+x+y,color);
                Quad(a-x-y,a+x-y,b+x-y,b-x-y,color);
            }

            public void Box(Vector3 p, float width, float height, float depth, Color32 color,Quaternion rotation)
            {
                Vector3 x = rotation*Vector3.right * width, y = Vector3.up * height, z = rotation*Vector3.forward * depth;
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
