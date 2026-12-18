namespace Coloris.Core;

public enum PlayStatus
{
    Playing,
    Resolving,
    Paused,
    Won,
    Lost,
}

public abstract record GameEvent;

public sealed record LockEvent(IReadOnlyList<PlacedCell> Cells) : GameEvent;

public sealed record ClearEvent(IReadOnlyList<PlacedCell> Cells, int Cascade, int Lines) : GameEvent;

public sealed record HardDropEvent : GameEvent;

public sealed record RotateEvent : GameEvent;

public sealed record MoveEvent : GameEvent;

public sealed record GameOverEvent : GameEvent;

public sealed record WinEvent : GameEvent;

public sealed class GameState
{
    public required ColorId?[][] Board { get; init; }
    public ActivePiece? Active { get; set; }
    public List<ActivePiece> Next { get; } = [];
    public int Score { get; set; }
    public int Level { get; set; }
    public int Lines { get; set; }
    public int CellsCleared { get; set; }
    public Dictionary<ColorId, int> ColorCleared { get; } = [];
    public int Drops { get; set; }
    public PlayStatus Status { get; set; }
    public int Combo { get; set; }
    public int GhostRow { get; set; }
    public int ObjectiveProgress { get; set; }
}

public sealed class GameConfig
{
    public required ModeId Mode { get; init; }
    public int? ClearLen { get; init; }
    public int? StartLevel { get; init; }
    public PieceType[]? PieceQueue { get; init; }
    public ColorId?[][]? InitialBoard { get; init; }
    public Objective? Objective { get; init; }
    public int? Seed { get; init; }
    public Action<GameEvent>? OnEvent { get; init; }
}

public sealed class ColorisGame
{
    private readonly Bag _bag;
    private readonly Func<double> _rng;
    private readonly Action<GameEvent> _emit;
    private double _dropAcc;
    private double _lockAcc;
    private bool _locking;
    private bool _softDropping;
    private int _pendingCascade;
    private double _resolveWait;

    public ModeId Mode { get; }
    public int ClearLen { get; }
    public Objective? Objective { get; }
    public GameState State { get; }

    public ColorisGame(GameConfig cfg)
    {
        Mode = cfg.Mode;
        ClearLen = cfg.ClearLen ?? Rules.ClearLen(cfg.Mode);
        Objective = cfg.Objective;
        _rng = cfg.Seed is { } seed ? Rules.Mulberry32((uint)seed) : Random.Shared.NextDouble;
        _bag = new Bag(_rng);
        _emit = cfg.OnEvent ?? (_ => { });

        if (cfg.PieceQueue is { Length: > 0 })
            _bag.Preload(cfg.PieceQueue);

        var board = Board.Create();
        if (cfg.InitialBoard is { } src)
        {
            for (var r = 0; r < src.Length && r < 20; r++)
            {
                for (var c = 0; c < Rules.Cols && c < src[r].Length; c++)
                    board[r + Rules.HiddenRows][c] = src[r][c];
            }
        }

        var startLevel = cfg.StartLevel ?? (cfg.Mode == ModeId.Nightmare ? 7 : 1);
        State = new GameState
        {
            Board = board,
            Level = startLevel,
            Status = PlayStatus.Playing,
        };

        RefillNext();
        Spawn();
    }

    public void SetSoftDrop(bool on) => _softDropping = on;

    public bool Move(int dx)
    {
        if (State.Status != PlayStatus.Playing || State.Active is null)
            return false;

        var next = State.Active.Clone();
        next.Col += dx;
        if (Board.Collides(State.Board, Shapes.CellPositions(next)))
            return false;

        State.Active = next;
        _locking = false;
        _lockAcc = 0;
        UpdateGhost();
        _emit(new MoveEvent());
        return true;
    }

    public bool Rotate(int dir)
    {
        if (State.Status != PlayStatus.Playing || State.Active is not { } piece || piece.Type == PieceType.O)
            return false;

        var from = piece.Rot;
        var to = (from + dir + 4) % 4;
        var key = $"{from}>{to}";
        var kicks = (piece.Type == PieceType.I ? Shapes.KicksI : Shapes.KicksJlstz).GetValueOrDefault(key) ?? [(0, 0)];

        foreach (var (kx, ky) in kicks)
        {
            var trial = piece.Clone();
            trial.Rot = to;
            trial.Col = piece.Col + kx;
            trial.Row = piece.Row - ky;
            if (Board.Collides(State.Board, Shapes.CellPositions(trial)))
                continue;

            State.Active = trial;
            _locking = false;
            _lockAcc = 0;
            UpdateGhost();
            _emit(new RotateEvent());
            return true;
        }

        return false;
    }

    public bool SoftDropStep()
    {
        if (State.Status != PlayStatus.Playing || State.Active is null)
            return false;

        var next = State.Active.Clone();
        next.Row++;
        if (!Board.Collides(State.Board, Shapes.CellPositions(next)))
        {
            State.Active = next;
            State.Score += Rules.SoftDropScore;
            _locking = false;
            _lockAcc = 0;
            UpdateGhost();
            return true;
        }

        _locking = true;
        return false;
    }

    public void HardDrop()
    {
        if (State.Status != PlayStatus.Playing || State.Active is null)
            return;

        var dist = 0;
        while (SoftDropStep())
            dist++;

        State.Score += dist * Rules.HardDropScore;
        _emit(new HardDropEvent());
        LockPiece();
    }

    public void Tick(double dt)
    {
        if (State.Status == PlayStatus.Resolving)
        {
            ContinueResolve(dt);
            return;
        }

        if (State.Status != PlayStatus.Playing || State.Active is null)
            return;

        var interval = _softDropping
            ? Math.Min(50, Rules.DropIntervalMs(State.Level) / 16.0)
            : Rules.DropIntervalMs(State.Level);

        _dropAcc += dt;
        while (_dropAcc >= interval)
        {
            _dropAcc -= interval;
            if (!SoftDropStep())
                break;
        }

        if (_locking)
        {
            _lockAcc += dt;
            if (_lockAcc >= Rules.LockDelayMs)
                LockPiece();
        }
        else if (State.Active is { } active)
        {
            var next = active.Clone();
            next.Row++;
            if (Board.Collides(State.Board, Shapes.CellPositions(next)))
                _locking = true;
        }
    }

    public void Pause()
    {
        if (State.Status == PlayStatus.Playing)
            State.Status = PlayStatus.Paused;
        else if (State.Status == PlayStatus.Paused)
            State.Status = PlayStatus.Playing;
    }

    private void RefillNext()
    {
        while (State.Next.Count < 3)
        {
            var type = _bag.Next();
            State.Next.Add(Shapes.Create(type, State.Level, Mode, _rng));
        }
    }

    private void Spawn()
    {
        RefillNext();
        var piece = State.Next[0];
        State.Next.RemoveAt(0);
        piece.Row = 0;
        piece.Col = piece.Type == PieceType.O ? 4 : 3;
        piece.Rot = 0;
        State.Active = piece;
        _locking = false;
        _lockAcc = 0;
        _dropAcc = 0;
        UpdateGhost();

        if (Board.Collides(State.Board, Shapes.CellPositions(piece)))
        {
            State.Status = PlayStatus.Lost;
            _emit(new GameOverEvent());
            return;
        }
    }

    private void UpdateGhost()
    {
        if (State.Active is null)
        {
            State.GhostRow = 0;
            return;
        }

        var ghost = State.Active.Clone();
        while (true)
        {
            var next = ghost.Clone();
            next.Row++;
            if (Board.Collides(State.Board, Shapes.CellPositions(next)))
                break;
            ghost = next;
        }

        State.GhostRow = ghost.Row;
    }

    private void LockPiece()
    {
        if (State.Active is not { } piece)
            return;

        var cells = Shapes.CellPositions(piece);
        Board.LockCells(State.Board, cells);
        _emit(new LockEvent(cells));
        State.Active = null;
        State.Drops++;
        State.Status = PlayStatus.Resolving;
        ResolveClears(0);
    }

    private void ResolveClears(int cascade)
    {
        var found = Clears.Find(State.Board, ClearLen);
        if (found.Cells.Count == 0)
        {
            State.Combo = cascade > 0 ? State.Combo : 0;
            if (Board.IsToppedOut(State.Board))
            {
                State.Status = PlayStatus.Lost;
                _emit(new GameOverEvent());
                return;
            }

            CheckObjective();
            if (State.Status == PlayStatus.Won)
                return;

            State.Status = PlayStatus.Playing;
            Spawn();
            return;
        }

        var removed = Clears.Apply(State.Board, found.Cells);
        var points = (int)Math.Round(
            Rules.ClearBase * found.Lines * Math.Pow(Rules.CascadeMult, cascade) * (1 + removed.Count * 0.05)
            + removed.Count * Rules.CellBonus,
            MidpointRounding.AwayFromZero);

        State.Score += points;
        State.Lines += found.Lines;
        State.CellsCleared += removed.Count;
        foreach (var cell in removed)
            State.ColorCleared[cell.Color] = State.ColorCleared.GetValueOrDefault(cell.Color) + 1;

        State.Combo = cascade + 1;
        if (Mode != ModeId.Campaign || Objective is null)
            State.Level = Math.Max(State.Level, Rules.LevelFromLines(State.Lines));

        _emit(new ClearEvent(removed, cascade, found.Lines));
        Gravity.ApplyColumn(State.Board);
        _pendingCascade = cascade + 1;
    }

    private void ContinueResolve(double dt)
    {
        if (State.Status != PlayStatus.Resolving)
            return;

        _resolveWait += dt;
        if (_resolveWait < 140)
            return;

        _resolveWait = 0;
        ResolveClears(_pendingCascade);
    }

    private void CheckObjective()
    {
        if (Objective is null)
            return;

        int progress;
        bool done;
        switch (Objective)
        {
            case ClearLines lines:
                progress = State.Lines;
                done = progress >= lines.Count;
                break;
            case SurviveDrops drops:
                progress = State.Drops;
                done = progress >= drops.Count;
                break;
            case ScoreTarget score:
                progress = State.Score;
                done = progress >= score.Target;
                break;
            case ClearCells cells:
                progress = State.CellsCleared;
                done = progress >= cells.Count;
                break;
            case ClearColor color:
                progress = State.ColorCleared.GetValueOrDefault(color.Color);
                done = progress >= color.Count;
                break;
            default:
                return;
        }

        State.ObjectiveProgress = progress;
        if (!done)
            return;

        State.Status = PlayStatus.Won;
        _emit(new WinEvent());
    }
}
