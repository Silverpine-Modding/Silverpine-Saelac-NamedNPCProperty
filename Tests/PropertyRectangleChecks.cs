using NamedNPCProperty;
using UnityEngine;

internal static class PropertyRectangleChecks
{
    internal static void Run(Action<bool, string> check)
    {
        void Shape(string name, int count, params string[] rows)
        {
            var cells = rows.SelectMany((row, y) => row.Select((c, x) => (c, x, y)))
                .Where(p => p.c == '#').Select(p => new Vector2Int(p.x, p.y)).ToArray();
            var boxes = PropertyRectangles.Build(cells);
            check(boxes.Count == count && CoversExactly(cells, boxes), name);
        }
        Shape("empty property creates no boxes", 0);
        Shape("filled property becomes one rectangle", 1, "######", "######", "######", "######");
        Shape("stepped house like the screenshot becomes two large rectangles", 2,
            "#######...", "#######...", "#######...", "##########", "##########", "##########", "##########", "##########");
        Shape("vertical compaction keeps a tall body and its side wing in two boxes", 2, "##....", "######", "##....");
        Shape("horizontal compaction keeps a wide body and its upper wing in two boxes", 2, "######", "######", "..#...", "..#...");
        Shape("courtyard stays unowned inside four surrounding rectangles", 4, "#####", "#...#", "#...#", "#...#", "#####");
        Shape("diagonal contact does not claim the empty corners", 2, "#.", ".#");
        Shape("staircase preserves its exact outline", 3, "###", "##.", "#..");
        Shape("separate islands do not acquire a connecting strip", 2, "##...##", "##...##");
        Shape("disconnected buildings choose their own compact orientation", 4,
            "##.......######", "######...######", "##.........#...", "...........#...");

        var duplicateCells = new[] { new Vector2Int(-2, -3), new Vector2Int(-1, -3), new Vector2Int(-2, -3) };
        check(PropertyRectangles.Build(duplicateCells).Count == 1 && CoversExactly(duplicateCells, PropertyRectangles.Build(duplicateCells)),
            "negative coordinates and duplicate input tiles are compacted safely");
        var farCells = new[] { new Vector2Int(-1000000, -1000000), new Vector2Int(1000000, 1000000) };
        check(PropertyRectangles.Build(farCells).Count == 2 && CoversExactly(farCells, PropertyRectangles.Build(farCells)),
            "distant properties require no filled grid between buildings");
        var large = Enumerable.Range(0, 100).SelectMany(y => Enumerable.Range(0, 100).Select(x => new Vector2Int(x - 50, y - 50))).ToArray();
        check(PropertyRectangles.Build(large).Count == 1 && CoversExactly(large, PropertyRectangles.Build(large)),
            "ten thousand connected tiles compact into one exact box");

        bool exhaustive = true;
        for (int mask = 0; mask < 512; mask++)
        {
            var cells = Enumerable.Range(0, 9).Where(i => (mask & (1 << i)) != 0).Select(i => new Vector2Int(i % 3, i / 3)).ToArray();
            exhaustive &= CoversExactly(cells, PropertyRectangles.Build(cells));
        }
        check(exhaustive, "all 512 three-by-three tile arrangements preserve exact coverage without overlaps");
        var random = new System.Random(54815);
        bool irregular = true, deterministic = true;
        for (int sample = 0; sample < 150; sample++)
        {
            var cells = Enumerable.Range(0, 144).Where(_ => random.NextDouble() < .65).Select(i => new Vector2Int(i % 12 - 6, i / 12 - 6)).ToArray();
            var boxes = PropertyRectangles.Build(cells);
            irregular &= CoversExactly(cells, boxes);
            deterministic &= boxes.Select(Key).SequenceEqual(PropertyRectangles.Build(cells.OrderBy(_ => random.Next())).Select(Key));
        }
        check(irregular, "150 irregular properties with holes retain exact coverage");
        check(deterministic, "rectangle layout is stable across different tile registration orders");
    }

    private static (int, int, int, int) Key(BoundsInt r) => (r.xMin, r.yMin, r.xMax, r.yMax);

    private static bool CoversExactly(IEnumerable<Vector2Int> positions, IReadOnlyList<BoundsInt> boxes)
    {
        var expected = positions.ToHashSet();
        var actual = new HashSet<Vector2Int>();
        foreach (var box in boxes)
        {
            if (box.xMax <= box.xMin || box.yMax <= box.yMin) return false;
            for (int y = box.yMin; y < box.yMax; y++)
                for (int x = box.xMin; x < box.xMax; x++)
                    if (!actual.Add(new Vector2Int(x, y))) return false;
        }
        return expected.SetEquals(actual);
    }
}
