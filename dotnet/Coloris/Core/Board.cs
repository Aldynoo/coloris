namespace Coloris.Core;

public readonly record struct PlacedCell(int R, int C, ColorId Color);

public static class Board
{
    public static ColorId?[][] Create()
    {
        var board = new ColorId?[Rules.TotalRows][];
        for (var r = 0; r < board.Length; r++)
            board[r] = new ColorId?[Rules.Cols];
        return board;
    }

    public static bool Collides(ColorId?[][] board, IReadOnlyList<PlacedCell> cells)
    {
        foreach (var cell in cells)
        {
            if (cell.C < 0 || cell.C >= Rules.Cols || cell.R >= Rules.TotalRows)
                return true;
            if (cell.R >= 0 && board[cell.R][cell.C] is not null)
                return true;
        }

        return false;
    }

    public static void LockCells(ColorId?[][] board, IReadOnlyList<PlacedCell> cells)
    {
        foreach (var cell in cells)
        {
            if (cell.R >= 0 && cell.R < Rules.TotalRows && cell.C >= 0 && cell.C < Rules.Cols)
                board[cell.R][cell.C] = cell.Color;
        }
    }

    public static bool IsToppedOut(ColorId?[][] board)
    {
        for (var r = 0; r < Rules.HiddenRows; r++)
        {
            for (var c = 0; c < Rules.Cols; c++)
            {
                if (board[r][c] is not null)
                    return true;
            }
        }

        return false;
    }
}
