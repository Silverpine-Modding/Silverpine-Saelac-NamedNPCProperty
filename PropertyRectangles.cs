using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace NamedNPCProperty;

internal static class PropertyRectangles
{
    internal static IReadOnlyList<BoundsInt> Build(IEnumerable<Vector2Int> positions)
    {
        var remaining = new HashSet<Vector2Int>(positions);
        if (remaining.Count == 0) return Array.Empty<BoundsInt>();
        if (TryRectangle(remaining, remaining.Count, out var whole)) return new[] { whole };
        var result = new List<BoundsInt>();
        var connected = new List<Vector2Int>();
        foreach (var first in remaining.ToArray())
        {
            if (!remaining.Remove(first)) continue;
            connected.Clear();
            connected.Add(first);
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
            if (TryRectangle(connected, connected.Count, out var rectangle))
            {
                result.Add(rectangle);
                continue;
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

    // Unique cells fill their bounding box exactly iff its area equals their
    // count. This bypasses both sorts and the flood fill for rectangular plots.
    private static bool TryRectangle(IEnumerable<Vector2Int> cells, int count, out BoundsInt rectangle)
    {
        int left = int.MaxValue, bottom = int.MaxValue, right = int.MinValue, top = int.MinValue;
        rectangle = default;
        foreach (var cell in cells)
        {
            left = Math.Min(left, cell.x);
            bottom = Math.Min(bottom, cell.y);
            right = Math.Max(right, cell.x);
            top = Math.Max(top, cell.y);
            if ((long)right - left >= count || (long)top - bottom >= count) return false;
        }
        int width = right - left + 1, height = top - bottom + 1;
        if ((long)width * height != count) return false;
        rectangle = new BoundsInt(left, bottom, 0, width, height, 1);
        return true;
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
        var continuing = new Dictionary<(int start, int end), int>();
        if (transpose)
            for (int i = 0; i < cells.Length; i++) cells[i] = new Vector2Int(cells[i].y, cells[i].x);
        Array.Sort(cells, (a, b) => a.y != b.y ? a.y.CompareTo(b.y) : a.x.CompareTo(b.x));
        int previousRow = 0, cursor = 0;
        while (cursor < cells.Length)
        {
            int row = cells[cursor].y;
            if ((long)row != (long)previousRow + 1) active.Clear();
            continuing.Clear();
            while (cursor < cells.Length && cells[cursor].y == row)
            {
                int start = cells[cursor++].x, end = start;
                while (cursor < cells.Length && cells[cursor].y == row && (long)cells[cursor].x == (long)end + 1)
                    end = cells[cursor++].x;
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
                    rectangles.Add(new BoundsInt(start, row, 0, end - start + 1, 1, 1));
                }
                continuing.Add(span, index);
            }
            (active, continuing) = (continuing, active);
            previousRow = row;
        }
        if (transpose)
            for (int i = 0; i < rectangles.Count; i++)
            {
                var r = rectangles[i];
                rectangles[i] = new BoundsInt(r.yMin, r.xMin, 0, r.yMax - r.yMin, r.xMax - r.xMin, 1);
            }
        return rectangles;
    }
}
