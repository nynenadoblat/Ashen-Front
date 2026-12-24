using System;
using System.Collections.Generic;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;

namespace Ashen
{
    // Also used by AshenTalus. A region's seed controls its relief independently.
    enum ValleyBiome { Foundry, Quarry, Sulphur, Caldera }

    /// <summary>
    /// Fixed arena in world space. The Voxer mesher consumes all 32 near chunks
    /// at load time. There is no camera-driven world streamer or far ring.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class Valley : MonoBehaviour
    {
        const int Size = 16, Pad = WorldGenerator.SMOOTH_PAD, Dim = Size + 2 * Pad;
        const int Margin = 2, Nodes = Size + 2 * Margin + 1, Bottom = -3;
        const int Columns = 4, Rows = 8, HalfX = Columns * Size / 2, HalfZ = Rows * Size / 2;
        const int Width = 2 * (HalfX + Pad), Length = 2 * (HalfZ + Pad);
        const int Slots = 4, GrainSize = 256;
        const int EditableHalfX = 13, EditableHalfZ = 29;
        const byte ImpactSurface = 8;
        const float MaxRadius = 2.75f;

        // Voxer surface IDs 1..8: drift, hardpan, ash, shale, basalt, seam, dust, impact.
        static readonly int[,] Palettes =
        {
            { 0x987960, 0x826450, 0x6E5B4F, 0x685045, 0x4E4646, 0x995D3E, 0xA99176, 0x3D3431 },
            { 0x90A7B5, 0x72899A, 0x536778, 0x526576, 0x303947, 0x92B7CB, 0xC7D8DC, 0x32404D },
            { 0xA5925C, 0x8E784F, 0x695D48, 0x756141, 0x48433B, 0xBCAD59, 0xC6B671, 0x413930 },
            { 0x776469, 0x62535B, 0x50464E, 0x563C40, 0x332F39, 0x8B4439, 0x998883, 0x302930 }
        };

        // A column is solid up to its fractional top block. Height and shading
        // are shared by adjacent chunk halos, including after a deformation.
        struct Column
        {
            public float height;
            public byte surface;
        }

        readonly ChunkSurface[] _scratch = new ChunkSurface[Slots];
        readonly Mesh[] _chunks = new Mesh[Columns * Rows];
        readonly JobHandle[] _pending = new JobHandle[Slots];
        readonly int[] _targets = new int[Slots];
        // A column enters the journal only on its first hit. Reserve the playable strip
        // once so overlapping craters never allocate or overwrite the original material.
        readonly List<(int index, Column original)> _edits = new(4 * EditableHalfX * EditableHalfZ);
        readonly bool[] _changedChunks = new bool[Columns * Rows];
        int? _seed;
        ValleyBiome _biome;
        RectInt _cityBounds;
        NativeArray<Column> _field;
        NativeArray<byte> _layers, _sharp;
        NativeArray<Color32> _colors;
        NativeArray<float> _occlusion;
        Texture2D _grain;
        Material _ground;
        Mesh _horizon, _debris;
        int _inFlight;
        float _nextCrater;
        Vector3 _impact;

        public void Generate(int seed, int biome = 0, bool city = false)
            => GenerateTerrain(seed, biome, city ? new RectInt(-19, -19, 38, 38) : default);

        public void GenerateCity(int seed, RectInt bounds, int biome = 0)
        {
            if (bounds.xMin < -28 || bounds.xMin > -19 || bounds.xMax < 19 || bounds.xMax > 28 ||
                bounds.yMin < -37 || bounds.yMin > -19 || bounds.yMax < 19 || bounds.yMax > 37)
                throw new ArgumentOutOfRangeException(nameof(bounds));
            GenerateTerrain(seed, biome, bounds);
        }

        void GenerateTerrain(int seed, int biome, RectInt bounds)
        {
            if ((uint)biome > (uint)ValleyBiome.Caldera) throw new ArgumentOutOfRangeException(nameof(biome));
            bool city = bounds.width > 0;
            bool sameMap = _seed == seed && _biome == (ValleyBiome)biome && _cityBounds.Equals(bounds);
            if (city && sameMap && _edits.Count == 0 && _inFlight == 0 && _impact.z == 0) return;
            if (!_field.IsCreated) Allocate();
            // Do not upload the last battle's pending meshes. The jobs must still
            // release their read access to the field before we restore its columns.
            CompleteMeshes(upload: false);
            _nextCrater = 0;
            _impact = default;
            if (sameMap)
            {
                if (_edits.Count == 0) return;
                foreach (var edit in _edits) _field[edit.index] = edit.original;
            }
            else
            {
                _seed = null;
                _biome = (ValleyBiome)biome;
                // The upper four palettes share the city surface and tidal basin.
                _ground.SetFloat("_Biome", city ? 4 + biome : biome);
                _cityBounds = bounds;
                var limits = new float4(bounds.xMin, bounds.yMin, bounds.xMax, bounds.yMax);
                _ground.SetVector("_CityBounds", new Vector4(limits.x, limits.y, limits.z, limits.w));
                for (int i = 1; i <= ImpactSurface; i++)
                {
                    int rgb = Palettes[biome, i - 1];
                    _colors[i] = new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
                }
                new TerrainJob { Field = _field, Offset = SeedOrigin(seed), Biome = _biome, Bounds = limits }
                    .Schedule(_field.Length, 64).Complete();
            }

            for (int i = 0; i < _chunks.Length; i++)
            {
                if (sameMap && !_changedChunks[i]) continue;
                ScheduleChunk(i);
                if (_inFlight == Slots) CompleteMeshes();
            }
            CompleteMeshes();
            if (!sameMap)
            {
                ValleyDetail.Horizon(_horizon, seed, _biome, bounds);
                if (city) ValleyDetail.Perimeter(_debris, seed, this, bounds);
                else ValleyDetail.Wayside(_debris, seed, this, _biome);
                _seed = seed;
            }
            _edits.Clear();
            Array.Clear(_changedChunks, 0, _changedChunks.Length);
        }

        static float2 SeedOrigin(int seed)
        {
            var rng = Unity.Mathematics.Random.CreateFromIndex((uint)seed & 0x7fffffff);
            return rng.NextFloat2(-120f, 120f);
        }

        // Mobile actors sample this array directly; no raycasts or hierarchy
        // queries. The actual voxel samples are at the centres of their cells.
        public float Height(float x, float z)
        {
            float u = math.clamp(x + HalfX + Pad - .5f, 0, Width - 1);
            float v = math.clamp(z + HalfZ + Pad - .5f, 0, Length - 1);
            int a = math.min((int)u, Width - 2), b = math.min((int)v, Length - 2);
            int n = a * Length + b;
            return math.lerp(
                math.lerp(_field[n].height, _field[n + 1].height, v - b),
                math.lerp(_field[n + Length].height, _field[n + Length + 1].height, v - b), u - a);
        }

        // Coalesce effects during a salvo. A shallow bowl changes the real voxel
        // fill but never creates a wall, blocks a base pad or edits a mine.
        public void Crater(float x, float z, float radius)
        {
            if (!_field.IsCreated || radius <= 0 || math.abs(x) > EditableHalfX || math.abs(z) >= EditableHalfZ) return;
            float r = math.clamp(radius, 1.35f, MaxRadius);
            if (x * x + z * z < (3 + r) * (3 + r)) return;
            if (r >= _impact.z) _impact = new Vector3(x, z, r);
        }

        void LateUpdate()
        {
            if (_inFlight > 0)
            {
                for (int i = 0; i < _inFlight; i++)
                    if (!_pending[i].IsCompleted) return;
                CompleteMeshes();  // swap all sides of a seam in the same frame
            }
            if (_impact.z <= 0 || Time.unscaledTime < _nextCrater) return;
            _nextCrater = Time.unscaledTime + .18f;
            Deform(_impact.x, _impact.y, _impact.z);
            _impact = default;
        }

        void Deform(float x, float z, float radius)
        {
            bool changed = false;
            int x0 = (int)math.floor(x - radius), x1 = (int)math.floor(x + radius);
            int z0 = (int)math.floor(z - radius), z1 = (int)math.floor(z + radius);
            for (int cx = x0; cx <= x1; cx++)
            for (int cz = z0; cz <= z1; cz++)
            {
                float d = math.distance(new float2(cx + .5f, cz + .5f), new float2(x, z)) / radius;
                if (d >= 1 || math.abs(cx + .5f) >= EditableHalfX || math.abs(cz + .5f) >= EditableHalfZ) continue;
                int index = (cx + HalfX + Pad) * Length + cz + HalfZ + Pad;
                Column c = _field[index];
                float target = -.48f * (1f - math.smoothstep(0f, .93f, d));
                float lowered = math.min(c.height, target);
                if (c.surface != ImpactSurface) _edits.Add((index, c));
                else if (lowered == c.height) continue;
                c.height = lowered;
                c.surface = ImpactSurface;
                _field[index] = c;
                changed = true;
            }
            if (!changed) return;
            // Radius + halo < half a chunk. At most four chunks intersect.
            int minX = (x0 + HalfX - Pad) / Size, maxX = (x1 + HalfX + Pad) / Size;
            int minZ = (z0 + HalfZ - Pad) / Size, maxZ = (z1 + HalfZ + Pad) / Size;
            for (int a = minX; a <= maxX; a++)
            for (int b = minZ; b <= maxZ; b++)
            {
                int chunk = a * Rows + b;
                _changedChunks[chunk] = true;  // includes seam neighbours read through Pad
                ScheduleChunk(chunk);
            }
            JobHandle.ScheduleBatchedJobs();
        }

        void Allocate()
        {
            Shader shader = Resources.Load<Shader>("AshenTalus");
            if (shader == null || !shader.isSupported)
                throw new InvalidOperationException("Ashen Front requires the AshenTalus URP shader.");
            _ground = new Material(shader) { name = "Glassworks · basalt and clinker" };
            _grain = new Texture2D(GrainSize, GrainSize, TextureFormat.RGBA32, true, true)
            {
                name = "Clinker microrelief",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear
            };
            new GravelJob { Pixels = _grain.GetPixelData<Color32>(0) }.Schedule(GrainSize * GrainSize, 128).Complete();
            _grain.Apply(true, true);
            _ground.SetTexture("_Grain", _grain);

            _field = new NativeArray<Column>(Width * Length, Allocator.Persistent);
            _layers = new NativeArray<byte>(256, Allocator.Persistent);
            _sharp = new NativeArray<byte>(256, Allocator.Persistent);
            _colors = new NativeArray<Color32>(256, Allocator.Persistent);
            _occlusion = new NativeArray<float>(new float[] { 0f, .05f, .22f, 1.75f }, Allocator.Persistent);
            for (int i = 0; i < Slots; i++) _scratch[i] = new ChunkSurface(Dim, Nodes);
            for (int i = 0; i < _chunks.Length; i++)
            {
                int x = (i / Rows) * Size - HalfX, z = (i % Rows) * Size - HalfZ;
                _chunks[i] = MakePart($"Voxer [{x}, {z}]", new Vector3(x, Bottom, z));
                if (x >= -Size * 2 && x < Size * 2 && z >= -Size * 3 && z < Size * 3) _chunks[i].MarkDynamic();
            }
            _horizon = MakePart("Ridge line", default);
            _debris = MakePart("Ironworks · wayside", default);
        }

        Mesh MakePart(string title, Vector3 origin)
        {
            var go = new GameObject(title);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = origin;
            var mesh = new Mesh { name = title };
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _ground;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return mesh;
        }

        void ScheduleChunk(int i)
        {
            int n = _inFlight;
            ChunkSurface s = _scratch[n];
            JobHandle handle = new ColumnJob
            {
                Field = _field, StartX = i / Rows * Size, StartZ = i % Rows * Size,
                Blocks = s.blocks, Fills = s.fills
            }.Schedule();
            // The same surface/colour/lighting stages as WorldGenerator.SmoothMeshPacks.
            // Local coordinates use [x, x+1], hence zero offset in all three axes.
            var job = new BuildSmoothChunkMeshJob
            {
                blocks = s.blocks, fills = s.fills, blockColors = _colors, aoCurve = _occlusion,
                blockLayers = _layers, sharpLayers = _sharp, fallbackLayer = 0,
                size = Size, step = 1, window = 1, blockNodes = true, pad = Pad, dim = Dim, margin = Margin,
                blockOffset = float3.zero, aoStrength = 1, globalAo = .93f, aoWide = .48f, aoContrast = 1.25f,
                density = s.density, vertices = s.vertices, normals = s.normals, colors = s.colors, indices = s.indices,
                renderVertices = s.renderVertices, renderNormals = s.renderNormals, renderColors = s.renderColors,
                renderLayers = s.renderLayers, renderIndices = s.renderIndices, renderBounds = s.renderBounds,
                waterVertices = s.waterVertices, waterNormals = s.waterNormals, waterIndices = s.waterIndices,
                vertexLayers = s.vertexLayers, vertexWeights = s.vertexWeights, vertexAo = s.vertexAo, openCache = s.openCache
            };
            for (int stage = BuildSmoothChunkMeshJob.STAGE_SURFACE; stage <= BuildSmoothChunkMeshJob.STAGE_RENDER; stage++)
            {
                job.stage = stage;
                handle = job.Schedule(handle);
            }
            _targets[n] = i;
            _pending[n] = handle;
            _inFlight++;
        }

        void CompleteMeshes(bool upload = true)
        {
            for (int i = 0; i < _inFlight; i++)
            {
                _pending[i].Complete();
                if (!upload) continue;
                Mesh mesh = _chunks[_targets[i]];
                mesh.Clear();
                _scratch[i].FillMesh(mesh);
            }
            _inFlight = 0;
        }

        void OnDestroy()
        {
            CompleteMeshes(upload: false);
            foreach (var scratch in _scratch) scratch?.Dispose();
            if (_field.IsCreated) _field.Dispose();
            if (_layers.IsCreated) _layers.Dispose();
            if (_sharp.IsCreated) _sharp.Dispose();
            if (_colors.IsCreated) _colors.Dispose();
            if (_occlusion.IsCreated) _occlusion.Dispose();
            foreach (Mesh mesh in _chunks) Release(mesh);
            Release(_horizon);
            Release(_debris);
            Release(_grain);
            Release(_ground);
        }

        static void Release(UnityEngine.Object resource)
        {
            if (!resource) return;
            if (Application.isPlaying) Destroy(resource);
            else DestroyImmediate(resource);
        }

        [BurstCompile]
        struct TerrainJob : IJobParallelFor
        {
            public float2 Offset;
            public ValleyBiome Biome;
            public float4 Bounds;
            [WriteOnly] public NativeArray<Column> Field;
            public void Execute(int i)
            {
                float2 p = new float2(i / Length - HalfX - Pad, i % Length - HalfZ - Pad) + .5f;
                float2 ap = math.abs(p);
                float2 q = p + Offset;
                float broad = noise.snoise(q * .094f);
                float rough = noise.snoise(q * .27f);
                float fleck = noise.snoise(q * .74f);
                float pad = 1f - math.smoothstep(26f, 28.5f, ap.y);
                float open = math.smoothstep(4f, 7f, math.cmax(ap)) * pad;
                float distance = math.max(ap.x - 13.5f, ap.y - 48.5f);
                bool city = Bounds.z > 0;
                if (city)
                {
                    // Move each ridge independently. The two-metre exterior strip
                    // supports the wall foundations. A wider cut clears the south road.
                    float2 side = math.max(Bounds.xy - p, p - Bounds.zw);
                    distance = math.cmax(side) - 2.5f;
                    if (p.y < Bounds.y)
                        distance = math.min(distance, math.max(math.abs(p.x - 2) - 4, Bounds.y - 17 - p.y));
                    open = 0;
                }
                float ridge = math.smoothstep(0f, 5f, distance + broad * 2.5f) * math.smoothstep(0, 1, distance);
                float height = open * (.073f * broad + .031f * rough);
                float cap = 4.3f + 3.4f * noise.snoise(q * new float2(.086f, .061f)) + .82f * rough;
                float shelf = math.floor(cap * .68f + .5f) / .68f;
                height += ridge * math.max(.4f, math.lerp(cap, shelf, .72f) + fleck * .42f);
                if (city)
                {
                    // Lower the rock shelf under both piers, keeping the fortifications
                    // and the entire 15 m convoy causeway at construction height.
                    float south = Bounds.y - p.y;
                    float across = math.min(p.x - math.max(-28, Bounds.x - 2) + broad,
                                            Bounds.z - 4 - p.x + broad * 2.15f + rough);
                    float basin = math.min(across, math.min(south - 2.3f, 58 - math.abs(p.y) + broad * 1.55f));
                    float road = math.max(math.abs(p.x - 2) - 3.1f, south - 16.8f);
                    float cut = math.smoothstep(0, 1.12f, math.min(basin, road));
                    // Coarse talus is now supplied by the rock groups in ValleyDetail.
                    // Keep foreground banks low enough to see the quay at a shallow angle.
                    height = math.lerp(height * (south > 0 ? .39f : .56f), -1.78f, cut);
                }
                // One broad low-profile skirt at the edge joins the static skyline.
                float edge = math.max(ap.x - 28f, ap.y - 60f);
                float skirt = city ? math.max(math.smoothstep(30, 31.8f, ap.x), math.smoothstep(60, 63, ap.y))
                                   : math.smoothstep(0, 3, edge);
                height = math.lerp(height, -1f, skirt);
                // Only surface IDs vary by biome. Keep pads, navigation, craters
                // and collision heights identical for any one seed.
                float mix = broad + .44f * rough + .25f * fleck;
                if (Biome == ValleyBiome.Quarry)
                    mix = .85f * broad + .27f * rough + .22f + .16f * height;
                else if (Biome == ValleyBiome.Sulphur)
                    mix = .9f - 1.75f * math.abs(broad + .4f * rough) + .29f * fleck;
                else if (Biome == ValleyBiome.Caldera)
                    mix = .76f * rough + .58f * broad + .23f * fleck - .19f;
                byte material = (byte)(mix > .69f ? 7 : mix > -.06f ? 1 : mix > -.7f ? 2 : 3);
                if (ridge > .15f)
                    material = (byte)(mix > .5f ? 6 : rough > -.2f ? 4 : 5);
                Field[i] = new Column { height = height, surface = material };
            }
        }

        [BurstCompile]
        struct ColumnJob : IJob
        {
            [ReadOnly] public NativeArray<Column> Field;
            public int StartX, StartZ;
            [WriteOnly] public NativeArray<byte> Blocks, Fills;
            public void Execute()
            {
                for (int x = 0; x < Dim; x++)
                for (int z = 0; z < Dim; z++)
                {
                    Column c = Field[(StartX + x) * Length + StartZ + z];
                    int k = (x * Dim + z) * Dim;
                    float top = c.height + Pad - Bottom;
                    for (int y = 0; y < Dim; y++)
                    {
                        float depth = top - y;
                        byte fill = (byte)math.round(math.saturate(depth) * 255f);
                        Fills[k + y] = fill;
                        Blocks[k + y] = fill == 0 ? (byte)0 : depth <= 1.5f ? c.surface : (byte)((y % 4) == 0 ? 6 : 5);
                    }
                }
            }
        }

        // Tileable relief generated once and mipmapped, so no procedural noise
        // loops or texture-array setup are needed in a mobile fragment shader.
        [BurstCompile]
        struct GravelJob : IJobParallelFor
        {
            [WriteOnly] public NativeArray<Color32> Pixels;
            public void Execute(int index)
            {
                float2 p = new float2(index % GrainSize, index / GrainSize) / GrainSize;
                float low = noise.pnoise(p * 5, new float2(5));
                float grain = noise.pnoise(p * 22, new float2(22));
                float dust = noise.pnoise(p * 86, new float2(86));
                float value = .5f + .17f * low + .26f * grain + .19f * dust;
                float seam = math.saturate(1f - math.abs(grain + .25f * low) * 18f);
                Pixels[index] = new Color32((byte)(math.saturate(value) * 255f),
                    (byte)(math.saturate(.5f + .56f * low) * 255f),
                    (byte)(seam * 255f), 255);
            }
        }
    }
}
