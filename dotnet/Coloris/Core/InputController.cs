using Avalonia.Input;

namespace Coloris.Core;

public sealed class InputController
{
    private struct HoldState
    {
        public double Das;
        public double Arr;
    }

    private ColorisGame? _game;
    private readonly Dictionary<string, HoldState> _held = [];

    public void Attach(ColorisGame game) => _game = game;

    public void Detach()
    {
        _game = null;
        _held.Clear();
    }

    public void OnKeyDown(Key key)
    {
        if (_game is null)
            return;

        switch (key)
        {
            case Key.Left:
                StartHold("left");
                break;
            case Key.Right:
                StartHold("right");
                break;
            case Key.Down:
                _game.SetSoftDrop(true);
                break;
            case Key.Up:
            case Key.X:
                _game.Rotate(1);
                break;
            case Key.Z:
                _game.Rotate(-1);
                break;
            case Key.Space:
                _game.HardDrop();
                break;
        }
    }

    public void OnKeyUp(Key key)
    {
        if (_game is null)
            return;

        switch (key)
        {
            case Key.Left:
                EndHold("left");
                break;
            case Key.Right:
                EndHold("right");
                break;
            case Key.Down:
                _game.SetSoftDrop(false);
                break;
        }
    }

    public void Press(string action)
    {
        if (_game is null)
            return;

        switch (action)
        {
            case "left":
                StartHold("left");
                break;
            case "right":
                StartHold("right");
                break;
            case "soft":
                _game.SetSoftDrop(true);
                break;
            case "hard":
                _game.HardDrop();
                break;
            case "rotL":
                _game.Rotate(-1);
                break;
            case "rotR":
                _game.Rotate(1);
                break;
        }
    }

    public void Release(string action)
    {
        if (_game is null)
            return;

        if (action is "left" or "right")
            EndHold(action);
        else if (action == "soft")
            _game.SetSoftDrop(false);
    }

    public void Update(double dt)
    {
        if (_game is null)
            return;

        foreach (var dir in _held.Keys.ToArray())
        {
            var state = _held[dir];
            state.Das += dt;
            if (state.Das >= Rules.DasMs)
            {
                state.Arr += dt;
                if (state.Arr >= Rules.ArrMs)
                {
                    state.Arr = 0;
                    _game.Move(dir == "left" ? -1 : 1);
                }
            }

            _held[dir] = state;
        }
    }

    private void StartHold(string dir)
    {
        if (_held.ContainsKey(dir))
            return;

        _game?.Move(dir == "left" ? -1 : 1);
        _held[dir] = default;
    }

    private void EndHold(string dir) => _held.Remove(dir);
}
