using System;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    // Map plane is (east, north). The web game uses (8192 + east, -north).
    [Serializable]
    public sealed partial class Valley
    {
        public int version, originX, halfX, halfZ, cell, dayLength, tripShare, poolLimit, budget, pass;
        public int hallDaily, plazaPrice, plazaDaily, cafePrice, cafeDaily, capacity;
        public Vector2 hall;
        public Route[] routes;
        public Tariff[] tariffs;
        public int[] prizes;
        public float[] road;
        public Vector2[] houses;
        [NonSerialized] float[] terrain;

        public static Valley Read()
        {
            var map = JsonUtility.FromJson<Valley>(Resources.Load<TextAsset>("Glemmtal").text);
            var bytes = Resources.Load<TextAsset>("Relief").bytes;
            map.terrain = new float[(2 * map.halfX / map.cell + 1) * (2 * map.halfZ / map.cell + 1)];
            if (bytes.Length != map.terrain.Length * sizeof(float)) throw new FormatException("Invalid relief");
            Buffer.BlockCopy(bytes, 0, map.terrain, 0, bytes.Length);
            foreach (var route in map.routes)
            {
                route.pins=Array.ConvertAll(route.controls,p=>p.Point);
                route.Measure(map);
            }
            return map;
        }

        // Match valley.js relief(), including which diagonal each cell uses.
        public float Height(Vector2 point)
        {
            int stride = 2 * halfX / cell + 1;
            float x = Clamp((point.x + halfX) / cell, 0, stride - 1.001f);
            float z = Clamp((halfZ - point.y) / cell, 0, terrain.Length / stride - 1.001f);
            int i = (int)x + stride * (int)z;
            float a = x - (int)x, b = z - (int)z;
            return terrain[i] * (1 - Max(a,b)) + terrain[i + (a > b ? 1 : stride)] * Abs(a-b)
                + terrain[i + stride + 1] * Min(a,b);
        }

        public Vector3 Ground(Vector2 p, float up = 0) => new(p.x, Height(p) + up, p.y);
        public static Vector3 Flat(Vector2 p) => new(p.x, 0, p.y);
        public static Vector2 Right(Vector2 p) => new(p.y, -p.x);
    }

    [Serializable]
    public sealed class Tariff { public string name; public float chance, factor; public int price, mood; }

    [Serializable]
    public sealed partial class Route
    {
        public string name, town, piste, grade, type;
        public Vector2 bottom, top, plaza, cafe;
        public Vector2[] line;
        public int seats, liftDaily, liftPrice, cost, daily, count;
        public float span, speed, width, distance, drop, radius, length, turn, spacing, stop;
        public float[] masts;
        public Vector2 Uphill => (top - bottom) / span;

        public Vector2 Centre(float metres)
        {
            float u = Clamp01(metres / distance) * (line.Length - 1);
            int i = Min((int)u, line.Length - 2);
            return Vector2.Lerp(line[i], line[i + 1], u - i);
        }

        public Vector2 Direction(float d) => (Centre(d + 2) - Centre(d - 2)).normalized;
        public Vector2 Point(float d, float side) => Centre(d) + Valley.Right(Direction(d)) * side;

        // Both the moving carriers and passengers use this rope position (lift-loop.js).
        public Vector3 Rope(float d, out Vector2 direction)
        {
            if(Carpet) { direction=Uphill; return SurfaceFoot(0,d); }
            if(SurfaceLift) d+=LoadOffset+TowLead;
            d = Repeat(d, length);
            bool outbound = d < length * .5f;
            if (!outbound) d -= length * .5f;
            Vector2 along = outbound ? Uphill : -Uphill, right = -Valley.Right(along);
            if (d >= span)
            {
                float part=(d-span)/turn;
                float slow=(turn/(PI*radius)-1)*part*(1-part);
                float t=PI*(part+slow*(1-2*part)/(1+4*slow));
                direction = along * Cos(t) - right * Sin(t);
                Vector2 end = outbound ? top : bottom;
                return Valley.Flat(end + (right * Cos(t) + along * Sin(t)) * radius)
                    + Vector3.up * (outbound ? masts[^1] : masts[0]);
            }
            direction = along;
            float u = outbound ? d / span : 1 - d / span;
            return Valley.Flat(Vector2.Lerp(bottom,top,u)+right*radius)+Vector3.up*(SurfaceLift?TowRopeHeight(u*span):RopeHeight(u));
        }
    }
}
