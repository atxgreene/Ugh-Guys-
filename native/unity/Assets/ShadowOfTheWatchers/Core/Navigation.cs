using System;
using System.Collections.Generic;

namespace Watchers.Core
{
    // One simulation unit is one Unity metre. Cells are 2m; structures occupy
    // their browser footprint. Paths are invalidated when construction changes it.
    public sealed class Navigation
    {
        public const int Size = 64;
        public const float Cell = 2, WorldSize = Size * Cell;
        readonly bool[] blocked = new bool[Size * Size];
        public int Revision { get; private set; }

        static readonly int[] Dx =
        {
            1,
            -1,
            0,
            0,
            1,
            1,
            -1,
            -1
        };
        static readonly int[] Dz =
        {
            0,
            0,
            1,
            -1,
            1,
            -1,
            1,
            -1
        };
        public static int Index(Point p)
        {
            return Clamp((int)(p.z / Cell), 0, Size - 1) * Size + Clamp((int)(p.x / Cell), 0, Size - 1);
        }

        static int Clamp(int v, int lo, int hi)
        {
            return Math.Max(lo, Math.Min(hi, v));
        }

        public static Point Center(int id)
        {
            return new Point((id % Size + .5f) * Cell, (id / Size + .5f) * Cell);
        }

        public bool IsOpen(int x, int z)
        {
            return x >= 1 && z >= 1 && x < Size - 1 && z < Size - 1 && !blocked[z * Size + x];
        }

        public bool IsOpen(Point p)
        {
            return IsOpen((int)(p.x / Cell), (int)(p.z / Cell));
        }

        public Point Snap(Point p, int size)
        {
            return new Point((float)Math.Round(p.x / Cell - size * .5f) * Cell + size, (float)Math.Round(p.z / Cell - size * .5f) * Cell + size);
        }

        public void Rebuild(IEnumerable<Actor> actors, Catalog data)
        {
            Array.Clear(blocked, 0, blocked.Length);
            foreach (var a in actors)
                if (a.Alive && data.Get(a.key).building)
                {
                    int size = data.Get(a.key).size;
                    int x0 = (int)Math.Round(a.pos.x / Cell - size * .5f), z0 = (int)Math.Round(a.pos.z / Cell - size * .5f);
                    for (int z = z0; z < z0 + size; z++)
                        for (int x = x0; x < x0 + size; x++)
                            if (x >= 0 && z >= 0 && x < Size && z < Size)
                                blocked[z * Size + x] = true;
                }

            Revision++;
        }

        public bool Fits(Point p, int size)
        {
            int x0 = (int)Math.Round(p.x / Cell - size * .5f), z0 = (int)Math.Round(p.z / Cell - size * .5f);
            // Leave a walkable cell between buildings, including map boundaries.
            for (int z = z0 - 1; z < z0 + size + 1; z++)
                for (int x = x0 - 1; x < x0 + size + 1; x++)
                    if (!IsOpen(x, z))
                        return false;
            return true;
        }

        public Point NearestOpen(Point p)
        {
            int i = Index(p), x = i % Size, z = i / Size;
            if (IsOpen(x, z))
                return Center(i);
            for (int r = 1; r < Size; r++)
                for (int dz = -r; dz <= r; dz++)
                    for (int dx = -r; dx <= r; dx++)
                    {
                        if (Math.Abs(dx) != r && Math.Abs(dz) != r)
                            continue;
                        if (IsOpen(x + dx, z + dz))
                            return Center((z + dz) * Size + x + dx);
                    }

            return new Point(3, 3);
        }

        public List<Point> FindPath(Point start, Point destination)
        {
            int source = Index(NearestOpen(start)), target = Index(NearestOpen(destination));
            var result = new List<Point>();
            if (source == target)
            {
                result.Add(Center(target));
                return result;
            }

            var costs = new float[Size * Size];
            var previous = new int[costs.Length];
            var closed = new bool[costs.Length];
            for (int i = 0; i < costs.Length; i++)
            {
                costs[i] = float.MaxValue;
                previous[i] = -1;
            }

            var heap = new MinHeap();
            costs[source] = 0;
            heap.Push(source, 0);
            while (heap.Count > 0)
            {
                int current = heap.Pop();
                if (closed[current])
                    continue;
                if (current == target)
                {
                    for (int i = target; i != source; i = previous[i])
                        result.Add(Center(i));
                    result.Reverse();
                    return result;
                }

                closed[current] = true;
                int x = current % Size, z = current / Size;
                for (int k = 0; k < 8; k++)
                {
                    int nx = x + Dx[k], nz = z + Dz[k];
                    if (!IsOpen(nx, nz))
                        continue;
                    if (k >= 4 && (!IsOpen(x, nz) || !IsOpen(nx, z)))
                        continue;
                    int n = nz * Size + nx;
                    float cost = costs[current] + (k < 4 ? 1 : 1.414214f);
                    if (closed[n] || cost >= costs[n])
                        continue;
                    costs[n] = cost;
                    previous[n] = current;
                    float h = (float)Math.Sqrt((nx - target % Size) * (nx - target % Size) + (nz - target / Size) * (nz - target / Size));
                    heap.Push(n, cost + h);
                }
            }

            return result;
        }

        sealed class MinHeap
        {
            struct Item
            {
                public int id;
                public float score;
                public Item(int id, float score)
                {
                    this.id = id;
                    this.score = score;
                }
            }

            readonly List<Item> items = new List<Item>();
            public int Count
            {
                get
                {
                    return items.Count;
                }
            }

            public void Push(int id, float score)
            {
                var item = new Item(id, score);
                items.Add(item);
                int i = items.Count - 1;
                while (i > 0)
                {
                    int p = (i - 1) / 2;
                    if (items[p].score <= score)
                        break;
                    items[i] = items[p];
                    i = p;
                }

                items[i] = item;
            }

            public int Pop()
            {
                int id = items[0].id;
                var item = items[items.Count - 1];
                items.RemoveAt(items.Count - 1);
                if (items.Count == 0)
                    return id;
                int i = 0;
                while (i * 2 + 1 < items.Count)
                {
                    int c = i * 2 + 1;
                    if (c + 1 < items.Count && items[c + 1].score < items[c].score)
                        c++;
                    if (items[c].score >= item.score)
                        break;
                    items[i] = items[c];
                    i = c;
                }

                items[i] = item;
                return id;
            }
        }
    }
}
