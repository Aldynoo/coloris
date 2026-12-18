namespace Coloris.Core;

public readonly record struct ClearResult(HashSet<(int R, int C)> Cells, int Lines);

public static class Clears
{
    private static readonly (int Dr, int Dc)[] Dirs = [(1, 0), (1, 1), (1, -1)];

    public static ClearResult Find(ColorId?[][] board, int minLen)
    {
        var marked = new HashSet<(int R, int C)>();
        var lineCount = 0;

        for (var r = 0; r < Rules.TotalRows; r++)
        {
            for (var c = 0; c < Rules.Cols; c++)
            {
                var color = board[r][c];
                if (color is null)
                    continue;

                foreach (var (dr, dc) in Dirs)
                {
                    var pr = r - dr;
                    var pc = c - dc;
                    if (pr >= 0 && pr < Rules.TotalRows && pc >= 0 && pc < Rules.Cols && board[pr][pc] == color)
                        continue;

                    var run = new List<(int R, int C)>();
                    var rr = r;
                    var cc = c;
                    while (rr >= 0 && rr < Rules.TotalRows && cc >= 0 && cc < Rules.Cols && board[rr][cc] == color)
                    {
                        run.Add((rr, cc));
                        rr += dr;
                        cc += dc;
                    }

                    if (run.Count < minLen)
                        continue;

                    lineCount++;
                    foreach (var cell in run)
                        marked.Add(cell);
                }
            }
        }

        return new ClearResult(marked, lineCount);
    }

    public static List<PlacedCell> Apply(ColorId?[][] board, HashSet<(int R, int C)> cells)
    {
        var removed = new List<PlacedCell>(cells.Count);
        foreach (var (r, c) in cells)
        {
            if (board[r][c] is not { } color)
                continue;
            removed.Add(new PlacedCell(r, c, color));
            board[r][c] = null;
        }

        return removed;
    }
}
