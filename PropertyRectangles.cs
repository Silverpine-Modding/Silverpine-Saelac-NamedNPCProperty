using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace NamedNPCProperty;

internal static class PropertyRectangles
{
    internal static IReadOnlyList<BoundsInt> Build(IEnumerable<Vector2Int> positions)
    {
        var cells = positions.Distinct().ToArray();
        var remaining = new HashSet<Vector2Int>(cells);
        var result = new List<BoundsInt>();
        foreach (var first in cells)
        {
            if (!remaining.Remove(first)) continue;
            var connected = new List<Vector2Int> { first };
            void Add(int x, int y)
            {
                var next = new Vector2Int(x, y);
                if (remaining.Remove(next)) connected.Add(next);
            }
            for (int i = 0; i < connected.Count; i++)
            {
                var p = connected[i];
                if (p.x > int.MinValue) Add(p.x - 1, p.y);
                if (p.x < int.MaxValue) Add(p.x + 1, p.y);
                if (p.y > int.MinValue) Add(p.x, p.y - 1);
                if (p.y < int.MaxValue) Add(p.x, p.y + 1);
            }
            var component = connected.ToArray();
            var horizontal = Sweep(component, false);
            var vertical = Sweep(component, true);
            // Choose independently for each building. Both partitions cover only
            // its input cells, without overlap. Prefer fewer labels, then a layout
            // concentrating more tiles in large boxes.
            result.AddRange(vertical.Count < horizontal.Count ||
                (vertical.Count == horizontal.Count && Compactness(vertical) > Compactness(horizontal))
                ? vertical : horizontal);
        }
        return result.OrderBy(r => r.yMin).ThenBy(r => r.xMin).ToArray();
    }

    private static long Compactness(IEnumerable<BoundsInt> rectangles) => rectangles.Sum(r =>
    {
        long area = (long)(r.xMax - r.xMin) * (r.yMax - r.yMin);
        return area * area;
    });

    private static List<BoundsInt> Sweep(Vector2Int[] cells, bool transpose)
    {
        var rectangles = new List<BoundsInt>();
        var active = new Dictionary<(int start, int end), int>();
        int previousRow = 0;
        foreach (var row in cells.GroupBy(p => transpose ? p.x : p.y).OrderBy(g => g.Key))
        {
            if ((long)row.Key != (long)previousRow + 1) active.Clear();
            var continuing = new Dictionary<(int start, int end), int>();
            var columns = row.Select(p => transpose ? p.y : p.x).OrderBy(x => x).ToArray();
            int start = columns[0], end = start;
            for (int i = 1; i <= columns.Length; i++)
            {
                if (i < columns.Length && (long)columns[i] == (long)end + 1) { end = columns[i]; continue; }
                var span = (start, end);
                if (active.TryGetValue(span, out int index))
                {
                    var old = rectangles[index];
                    rectangles[index] = new BoundsInt(old.xMin, old.yMin, 0,
                        old.xMax - old.xMin, old.yMax - old.yMin + 1, 1);
                }
                else
                {
                    index = rectangles.Count;
                    rectangles.Add(new BoundsInt(start, row.Key, 0, end - start + 1, 1, 1));
                }
                continuing.Add(span, index);
                if (i < columns.Length) start = end = columns[i];
            }
            active = continuing;
            previousRow = row.Key;
        }
        if (transpose)
            return rectangles.Select(r => new BoundsInt(r.yMin, r.xMin, 0,
                r.yMax - r.yMin, r.xMax - r.xMin, 1)).ToList();
        return rectangles;
    }
}
