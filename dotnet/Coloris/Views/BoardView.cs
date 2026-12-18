using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Coloris.Core;

namespace Coloris.Views;

public sealed class BoardView : Control
{
    private readonly List<Flash> _flashes = [];
    private double _shake;
    private double _cell = 1;
    private double _padX;
    private double _padY;

    public ColorisGame? Game { get; set; }
    public ParticleSystem Particles { get; } = new();

    public void TriggerShake(double amount) => _shake = Math.Max(_shake, amount);

    public void FlashCells(IReadOnlyList<PlacedCell> cells) =>
        _flashes.Add(new Flash { Cells = cells, Max = 220 });

    public void Advance(double dt)
    {
        if (_shake > 0.2)
            _shake *= 0.85;
        else
            _shake = 0;

        for (var i = _flashes.Count - 1; i >= 0; i--)
        {
            _flashes[i].Age += dt;
            if (_flashes[i].Age >= _flashes[i].Max)
                _flashes.RemoveAt(i);
        }
    }

    public Point CellCenter(int r, int c)
    {
        var origin = CellOrigin(r, c);
        return new Point(origin.X + _cell / 2, origin.Y + _cell / 2);
    }

    public override void Render(DrawingContext context)
    {
        var game = Game;
        if (game is null)
            return;

        MeasureWell();
        var ox = 0.0;
        var oy = 0.0;
        if (_shake > 0.2)
        {
            ox = (Random.Shared.NextDouble() - 0.5) * _shake;
            oy = (Random.Shared.NextDouble() - 0.5) * _shake;
        }

        var well = new Rect(_padX - 2, _padY - 2, Rules.Cols * _cell + 4, Rules.Rows * _cell + 4);
        using (context.PushTransform(Matrix.CreateTranslation(ox, oy)))
        {
            RoundDraw.FillRound(context, WellBrush, well, 10);
            DrawGrid(context);

            var board = game.State.Board;
            for (var r = Rules.HiddenRows; r < board.Length; r++)
            {
                for (var c = 0; c < Rules.Cols; c++)
                {
                    if (board[r][c] is { } color)
                        DrawCell(context, r, c, color, ghost: false, glow: false);
                }
            }

            if (game.State.Active is { } active &&
                game.State.Status is PlayStatus.Playing or PlayStatus.Paused)
            {
                var ghost = active.Clone();
                ghost.Row = game.State.GhostRow;
                foreach (var cell in Shapes.CellPositions(ghost))
                    DrawCell(context, cell.R, cell.C, cell.Color, ghost: true, glow: false);
                foreach (var cell in Shapes.CellPositions(active))
                    DrawCell(context, cell.R, cell.C, cell.Color, ghost: false, glow: true);
            }

            foreach (var flash in _flashes)
            {
                var t = flash.Age / flash.Max;
                if (t >= 1)
                    continue;
                using (context.PushOpacity((1 - t) * 0.9))
                {
                    foreach (var cell in flash.Cells)
                    {
                        if (cell.R < Rules.HiddenRows)
                            continue;
                        var origin = CellOrigin(cell.R, cell.C);
                        RoundDraw.FillRound(context, Brushes.White, new Rect(origin, new Size(_cell, _cell)), 4);
                    }
                }
            }

            foreach (var particle in Particles.Particles)
            {
                var fade = 1 - particle.Life / particle.Max;
                var color = CellArt.WithAlpha(CellArt.Of(particle.Color), (byte)Math.Clamp(fade * 255, 0, 255));
                var radius = particle.Size * fade;
                context.DrawEllipse(new SolidColorBrush(color), null, new Point(particle.X, particle.Y), radius, radius);
            }
        }

        RoundDraw.StrokeRound(context, WellPen, well, 10);
    }

    private void MeasureWell()
    {
        var maxCellW = (Bounds.Width - 8) / Rules.Cols;
        var maxCellH = (Bounds.Height - 8) / Rules.Rows;
        _cell = Math.Max(1, Math.Floor(Math.Min(maxCellW, maxCellH)));
        _padX = Math.Floor((Bounds.Width - _cell * Rules.Cols) / 2);
        _padY = Math.Floor((Bounds.Height - _cell * Rules.Rows) / 2);
    }

    private Point CellOrigin(int r, int c)
    {
        var visibleRow = r - Rules.HiddenRows;
        return new Point(_padX + c * _cell, _padY + visibleRow * _cell);
    }

    private void DrawGrid(DrawingContext context)
    {
        var wellX = _padX;
        var wellY = _padY;
        var wellW = Rules.Cols * _cell;
        var wellH = Rules.Rows * _cell;
        for (var c = 1; c < Rules.Cols; c++)
        {
            var x = wellX + c * _cell;
            context.DrawLine(GridPen, new Point(x, wellY), new Point(x, wellY + wellH));
        }

        for (var r = 1; r < Rules.Rows; r++)
        {
            var y = wellY + r * _cell;
            context.DrawLine(GridPen, new Point(wellX, y), new Point(wellX + wellW, y));
        }
    }

    private void DrawCell(DrawingContext context, int r, int c, ColorId color, bool ghost, bool glow)
    {
        if (r < Rules.HiddenRows)
            return;

        var origin = CellOrigin(r, c);
        var hex = CellArt.Of(color);
        var rect = new Rect(origin.X + 1.5, origin.Y + 1.5, _cell - 3, _cell - 3);
        if (ghost)
        {
            var inset = new Rect(origin.X + 3, origin.Y + 3, _cell - 6, _cell - 6);
            RoundDraw.FillRound(context, new SolidColorBrush(CellArt.WithAlpha(hex, 31)), inset, 4);
            RoundDraw.StrokeRound(context, new Pen(new SolidColorBrush(CellArt.WithAlpha(hex, 89)), 2), inset, 4);
            return;
        }

        var brush = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(rect.TopLeft, RelativeUnit.Absolute),
            EndPoint = new RelativePoint(rect.BottomLeft, RelativeUnit.Absolute),
            GradientStops =
            {
                new GradientStop(hex, 0),
                new GradientStop(CellArt.Shade(hex, -28), 1),
            },
        };
        RoundDraw.FillRound(context, brush, rect, 4);
        var shine = new Rect(origin.X + 3, origin.Y + 3, _cell - 6, Math.Max(1, _cell * 0.28));
        RoundDraw.FillRound(context, ShineBrush, shine, 3);
        if (glow)
            RoundDraw.StrokeRound(context, new Pen(new SolidColorBrush(hex), 1.5), rect, 4);
    }

    private static readonly IBrush WellBrush = new LinearGradientBrush
    {
        StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
        EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
        GradientStops =
        {
            new GradientStop(Color.Parse("#EB081622"), 0),
            new GradientStop(Color.Parse("#F5040C14"), 1),
        },
    };

    private static readonly IPen WellPen = new Pen(new SolidColorBrush(Color.Parse("#472DD4BF")), 2);
    private static readonly IPen GridPen = new Pen(new SolidColorBrush(Color.Parse("#0F7DC8D2")), 1);
    private static readonly IBrush ShineBrush = new SolidColorBrush(Color.Parse("#38FFFFFF"));

    private sealed class Flash
    {
        public required IReadOnlyList<PlacedCell> Cells { get; init; }
        public double Age { get; set; }
        public double Max { get; init; }
    }
}

public sealed class NextView : Control
{
    public ColorisGame? Game { get; set; }

    public override void Render(DrawingContext context)
    {
        if (Game is null)
            return;

        var pieces = Game.State.Next;
        var count = Math.Min(3, pieces.Count);
        for (var i = 0; i < count; i++)
            CellArt.DrawMini(context, pieces[i], Bounds.Width / 2, 22 + i * 46, 10);
    }
}

file static class RoundDraw
{
    public static void FillRound(DrawingContext context, IBrush brush, Rect rect, double radius) =>
        context.DrawRectangle(brush, null, new RoundedRect(rect, radius));

    public static void StrokeRound(DrawingContext context, IPen pen, Rect rect, double radius) =>
        context.DrawRectangle(null, pen, new RoundedRect(rect, radius));
}

public static class CellArt
{
    public static Color Of(ColorId color) => color switch
    {
        ColorId.Teal => Color.Parse("#2DD4BF"),
        ColorId.Coral => Color.Parse("#FF6B4A"),
        ColorId.Amber => Color.Parse("#F5C542"),
        ColorId.Mint => Color.Parse("#7CFFB2"),
        ColorId.Sky => Color.Parse("#5BB8FF"),
        _ => Colors.White,
    };

    public static Color Shade(Color color, int amount)
    {
        static byte Clamp(byte value, int delta) => (byte)Math.Clamp(value + delta, 0, 255);
        return Color.FromRgb(Clamp(color.R, amount), Clamp(color.G, amount), Clamp(color.B, amount));
    }

    public static Color WithAlpha(Color color, byte alpha) => Color.FromArgb(alpha, color.R, color.G, color.B);

    public static void DrawMini(DrawingContext context, ActivePiece piece, double cx, double cy, double cell)
    {
        var shape = Shapes.Of(piece.Type, 0);
        var minR = 99;
        var maxR = -99;
        var minC = 99;
        var maxC = -99;
        foreach (var offset in shape)
        {
            minR = Math.Min(minR, offset.R);
            maxR = Math.Max(maxR, offset.R);
            minC = Math.Min(minC, offset.C);
            maxC = Math.Max(maxC, offset.C);
        }

        var w = (maxC - minC + 1) * cell;
        var h = (maxR - minR + 1) * cell;
        var ox = cx - w / 2;
        var oy = cy - h / 2;
        for (var i = 0; i < shape.Length; i++)
        {
            var x = ox + (shape[i].C - minC) * cell;
            var y = oy + (shape[i].R - minR) * cell;
            RoundDraw.FillRound(
                context,
                new SolidColorBrush(Of(piece.Colors[i])),
                new Rect(x + 1, y + 1, cell - 2, cell - 2),
                3);
        }
    }
}
