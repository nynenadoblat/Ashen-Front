using UnityEngine;

namespace Ashen
{
    internal sealed partial class FieldView
    {
        // A seam belongs to the terrain, not to a building. Rebuild it only when the
        // occupied footprints change. Roads are deterministic for that same layout.
        readonly Prop[] outcrops = new Prop[72];
        readonly Vector2Int[] outcropSites = new Vector2Int[8];
        int outcropCount, outcropMask = -1;
        RectInt outcropArea;

        void DrawOutcrops(CampaignState city, CityRoads roads, CityDraft draft)
        {
            if (draft.Active) return;
            int mask = city.BuiltMask;
            var bounds = city.CityBounds;
            bool changed = outcropMask != mask || !bounds.Equals(outcropArea);
            for (int id = 0; id < outcropSites.Length; id++)
            {
                if ((mask & (1 << id)) == 0) continue;
                var point = city.CityPosition(id);
                changed |= outcropSites[id] != point;
                outcropSites[id] = point;
            }
            if (changed)
            {
                outcropMask = mask;
                outcropArea = bounds;
                LayOutcrops(roads);
            }
            for (int i = 0; i < outcropCount; i++)
            {
                ref readonly var stone = ref outcrops[i];
                var basePoint = stone.pos;
                basePoint.y = .17f;
                float size = stone.scale.x;
                Disc(basePoint, size * 1.86f, new Color32(66,37,29,131));
                Disc(basePoint + new Vector3(.21f,0,.16f) * size, size * 1.57f, shadow);
                batches[stone.index].Add(stone.pos, stone.rot, stone.scale, default);
            }
        }

        void LayOutcrops(CityRoads roads)
        {
            outcropCount = 0;
            // Long, broken basalt ridge along the west side of the original yard.
            // Keep the tall columns behind each crystal vein from the arrival view.
            void Rock(float x, float z, float size, float height, float yaw, bool crystal = false)
            {
                // Maximum horizontal radii measured from the two original meshes.
                float radius = size * (crystal ? 1.51f : 1.35f);
                if (outcropCount == outcrops.Length || !OutcropFits(roads,x,z,radius)) return;
                outcrops[outcropCount++] = new Prop
                {
                    index = crystal ? 30 : 28,
                    pos = Yard(x,z,.08f - height * .14f),
                    scale = new Vector3(size,height,size),
                    rot = Facing(yaw)
                };
            }

            Rock(-15.3f, 13.7f, 1.66f, 1.58f, 12);
            Rock(-12.1f, 15.1f, 1.56f, 1.27f, 153);
            Rock(-9.3f, 15.7f, 1.18f, 1.04f, 89);
            Rock(-7.6f, 15.2f, .72f, .54f, 221);
            Rock(-10.7f, 13.6f, .97f, 1.22f, 33, true);
            Rock(-14.3f, 10.9f, 1.92f, 1.88f, 207);
            Rock(-11.7f, 11.3f, 1.04f, .94f, 66);
            Rock(-15.8f, 8.3f, 1.33f, 1.32f, 255);
            Rock(-13.4f, 8.1f, 1.46f, 1.41f, 68);
            Rock(-11.25f, 8.75f, 1.01f, 1.19f, 148, true);
            Rock(-10.7f, 7.26f, .72f, .58f, 12);
            Rock(-12.1f, 6.2f, 1.14f, 1.02f, 23);
            Rock(-15.15f, 5.9f, 1.44f, .92f, 310);
            Rock(-13.8f, 4.1f, .93f, .86f, 102);
            Rock(-11.6f, 4.3f, .65f, .45f, 28);
            Rock(-14.3f, 2.9f, .49f, .38f, 256);

            // Lower spurs leave the centre clear. Each piece can disappear on its
            // own to make way for a new plot, without moving neighbouring rocks.
            void Spur(float x, float z, float scale, float yaw, bool crystal)
            {
                float a = yaw * Mathf.Deg2Rad;
                float dx = Mathf.Cos(a)*scale, dz = Mathf.Sin(a)*scale;
                Rock(x-dx*1.52f,z-dz*1.52f,1.03f*scale,1.1f*scale,yaw+77);
                Rock(x,z,.96f*scale,scale,yaw,crystal);
                Rock(x+dx*1.53f,z+dz*1.53f,.91f*scale,.62f*scale,yaw+163);
                Rock(x-dx*.7f-dz*1.37f,z-dz*.7f+dx*1.37f,.85f*scale,.58f*scale,yaw+31);
                Rock(x+dx*2.73f-dz*.48f,z+dz*2.73f+dx*.48f,.51f*scale,.39f*scale,yaw+240);
                Rock(x+dx*1.15f+dz*1.16f,z+dz*1.15f-dx*1.16f,.47f*scale,.33f*scale,yaw+192);
            }
            Spur(-13.65f,-2.43f,1.14f,197,true);
            Spur(14.88f,-2.55f,1.19f,254,true);
            Spur(12.31f,-12.15f,1.27f,319,true);
            Spur(14.91f,14.56f,.94f,145,false);

            // A wall can move several times in a single campaign.
            if (outcropArea.xMin < -19) Spur(outcropArea.xMin+4,4,1.21f,102,false);
            if (outcropArea.xMax > 19) Spur(outcropArea.xMax-4,-4,1.28f,258,true);
            if (outcropArea.yMax > 19)
            {
                Spur(-9,outcropArea.yMax-4,1.4f,14,true);
                Spur(13,outcropArea.yMax-5,1.2f,187,false);
            }
            if (outcropArea.yMin < -19)
            {
                Spur(14,outcropArea.yMin+4,1.16f,25,false);
                Spur(-14,outcropArea.yMin+5,1.28f,167,true);
            }
        }

        bool OutcropFits(CityRoads roads, float x, float z, float r)
        {
            float border = r + 1.05f;
            if (x < outcropArea.xMin+border || x > outcropArea.xMax-border ||
                z < outcropArea.yMin+border || z > outcropArea.yMax-border) return false;
            if (x > -3-r && x < 7+r && z < outcropArea.yMin+4+r) return false;
            if (x > -18.5f-r && x < -4-r && z > -15-r && z < -6.6f+r) return false;
            if (x > 3.45f-r && x < 10.55f+r && z > -8.25f-r && z < 1.4f+r) return false;
            for (int id = 0; id < outcropSites.Length; id++)
            {
                if ((outcropMask & (1 << id)) == 0) continue;
                var p = outcropSites[id];
                if (Mathf.Abs(x-p.x) < 4.24f+r && Mathf.Abs(z-p.y) < 4.24f+r) return false;
            }
            // Nodes and Parents are the endpoints of the rendered axis-aligned
            // streets, including the lane behind the three convoy bays.
            float setback = 3+r;
            for (int i = 0; i < roads.Nodes.Count; i++)
            {
                var a = roads.Nodes[i];
                var b = roads.Parents[i];
                float dx = x-Mathf.Clamp(x,Mathf.Min(a.x,b.x),Mathf.Max(a.x,b.x));
                float dz = z-Mathf.Clamp(z,Mathf.Min(a.y,b.y),Mathf.Max(a.y,b.y));
                if (dx*dx+dz*dz < setback*setback) return false;
            }
            return true;
        }
    }
}
