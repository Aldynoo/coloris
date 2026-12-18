namespace Coloris.Core;

public static class Gravity
{
    public static bool ApplyColumn(ColorId?[][] board)
    {
        var moved = false;
        for (var c = 0; c < Rules.Cols; c++)
        {
            var stack = new List<ColorId>();
            for (var r = Rules.TotalRows - 1; r >= 0; r--)
            {
                if (board[r][c] is { } color)
                    stack.Add(color);
            }

            var index = 0;
            for (var r = Rules.TotalRows - 1; r >= 0; r--)
            {
                ColorId? next = index < stack.Count ? stack[index++] : null;
                if (board[r][c] == next)
                    continue;
                board[r][c] = next;
                moved = true;
            }
        }

        return moved;
    }
}
