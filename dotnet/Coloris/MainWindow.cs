using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Coloris.Core;
using Coloris.Views;

namespace Coloris;

public sealed class MainWindow : Window
{
    private enum Screen
    {
        Home,
        Play,
        Campaign,
        HowTo,
    }

    private enum OverlayKind
    {
        None,
        Pause,
        Win,
        Lose,
    }

    private static readonly IBrush Foam = Brush(0xE8, 0xF7, 0xF4);
    private static readonly IBrush Muted = Brush(0x8A, 0xA8, 0xB0);
    private static readonly IBrush Amber = Brush(0xF5, 0xC5, 0x42);
    private static readonly IBrush Coral = Brush(0xFF, 0x6B, 0x4A);
    private static readonly IBrush Line = Brush(0x29, 0x7D, 0xC8, 0xD2);
    private static readonly IBrush InkButton = Brush(0x99, 0x0C, 0x1A, 0x26);

    private readonly InputController _input = new();
    private readonly DispatcherTimer _timer;
    private readonly Stopwatch _clock = new();

    private SaveData _save;
    private Screen _screen = Screen.Home;
    private OverlayKind _overlay = OverlayKind.None;
    private ColorisGame? _game;
    private CampaignLevel? _campaignLevel;
    private BoardView? _board;
    private NextView? _next;
    private TextBlock? _scoreText;
    private TextBlock? _levelText;
    private TextBlock? _levelLabel;
    private TextBlock? _objectiveText;
    private Panel? _overlayHost;
    private long _lastMs;

    public MainWindow()
    {
        Title = "Coloris";
        Width = 460;
        Height = 880;
        MinWidth = 360;
        MinHeight = 640;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(0.2, 1, RelativeUnit.Relative),
            GradientStops =
            {
                new GradientStop(Color.Parse("#071018"), 0),
                new GradientStop(Color.Parse("#0A1622"), 0.45),
                new GradientStop(Color.Parse("#08141C"), 1),
            },
        };
        Foreground = Foam;
        FontFamily = new FontFamily("Inter, Segoe UI");
        Focusable = true;

        _save = SaveStore.Load();
        Sfx.SetMuted(_save.Settings.Mute);

        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
        _timer.Tick += (_, _) => Frame();

        AddHandler(KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);
        AddHandler(KeyUpEvent, OnKeyUp, RoutingStrategies.Tunnel);
        ShowHome();
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        Sfx.Unlock();
        if (e.Key == Key.P)
        {
            e.Handled = true;
            TogglePause();
            return;
        }

        if (_screen != Screen.Play)
            return;

        _input.OnKeyDown(e.Key);
        e.Handled = true;
    }

    private void OnKeyUp(object? sender, KeyEventArgs e)
    {
        if (_screen != Screen.Play)
            return;

        _input.OnKeyUp(e.Key);
        e.Handled = true;
    }

    private void ShowHome()
    {
        LeavePlay();
        _screen = Screen.Home;
        var best = Math.Max(_save.HighEndless, _save.HighNightmare);

        var brand = new StackPanel { Margin = new Thickness(8, 48, 8, 0) };
        brand.Children.Add(new TextBlock
        {
            Text = "Coloris",
            FontSize = 72,
            FontWeight = FontWeight.ExtraBold,
            LetterSpacing = -2,
            Foreground = new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
                EndPoint = new RelativePoint(1, 0, RelativeUnit.Relative),
                GradientStops =
                {
                    new GradientStop(Color.Parse("#E8F7F4"), 0.1),
                    new GradientStop(Color.Parse("#2DD4BF"), 0.45),
                    new GradientStop(Color.Parse("#FF6B4A"), 0.78),
                    new GradientStop(Color.Parse("#F5C542"), 1),
                },
            },
        });
        brand.Children.Add(new TextBlock
        {
            Text = "Drop. Match colors on the long diagonals. Chase the cascade.",
            Foreground = Muted,
            FontSize = 18,
            TextWrapping = TextWrapping.Wrap,
            MaxWidth = 280,
            Margin = new Thickness(0, 12, 0, 0),
        });

        var modes = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(4, 0, 4, 8) };
        modes.Children.Add(ModeButton("Limitless", "Endless · clear 7 · speed ramp", Foam, () => StartGame(ModeId.Endless)));
        modes.Children.Add(ModeButton("Nightmare", "Clear 8 · band-2 chaos from the start", Coral, () => StartGame(ModeId.Nightmare)));
        modes.Children.Add(ModeButton("Campaign", "200 levels · trivial → brutal", Amber, ShowCampaign));

        var foot = new Grid { Margin = new Thickness(4, 12, 4, 8) };
        foot.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
        foot.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        foot.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
        var how = GhostButton("How to play");
        how.Click += (_, _) =>
        {
            Sfx.Tap();
            ShowHowTo();
        };
        var bestText = new TextBlock
        {
            Text = $"Best {best:N0}",
            Foreground = Muted,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        var mute = IconButton(_save.Settings.Mute ? "🔇" : "🔊");
        mute.Click += (_, _) =>
        {
            _save.Settings.Mute = !_save.Settings.Mute;
            Sfx.SetMuted(_save.Settings.Mute);
            SaveStore.Update(_save, _ => { });
            ShowHome();
        };
        Grid.SetColumn(bestText, 1);
        Grid.SetColumn(mute, 2);
        foot.Children.Add(how);
        foot.Children.Add(bestText);
        foot.Children.Add(mute);

        var page = new Grid { Margin = new Thickness(16, 8) };
        page.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        page.RowDefinitions.Add(new RowDefinition(GridLength.Star));
        page.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        Grid.SetRow(modes, 1);
        Grid.SetRow(foot, 2);
        page.Children.Add(brand);
        page.Children.Add(modes);
        page.Children.Add(foot);
        Content = Frame(page);
    }

    private void ShowHowTo()
    {
        LeavePlay();
        _screen = Screen.HowTo;
        var page = new StackPanel { Margin = new Thickness(20, 16), Spacing = 10 };
        page.Children.Add(Header("How to play", ShowHome));
        page.Children.Add(Body("Coloris plays like Tetris — rotate, shift, soft and hard drop — but you clear by stacking the same color in a straight line of 7 (or 8 in Nightmare)."));
        page.Children.Add(Heading("Clears"));
        page.Children.Add(Body("Vertical and both diagonals count. Horizontals do not. Cleared cells vanish, then column gravity drops everything straight down. New lines can chain into cascades."));
        page.Children.Add(Heading("Controls"));
        page.Children.Add(Body("Touch pads below the board, or keyboard: left and right move, up or X rotate, Z counter-rotate, down soft drop, Space hard drop, P pause."));
        page.Children.Add(Heading("Ghost"));
        page.Children.Add(Body("The translucent outline shows where the piece will land."));
        Content = Frame(new ScrollViewer { Content = page });
    }

    private void ShowCampaign()
    {
        LeavePlay();
        _screen = Screen.Campaign;
        var grid = new Grid { Margin = new Thickness(0, 8, 0, 16) };
        for (var c = 0; c < 5; c++)
            grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));

        var levels = CampaignCatalog.Levels;
        var rows = (int)Math.Ceiling(levels.Count / 5.0);
        for (var r = 0; r < rows; r++)
            grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));

        for (var i = 0; i < levels.Count; i++)
        {
            var level = levels[i];
            var locked = level.Id > _save.CampaignUnlocked;
            var stars = _save.CampaignStars.GetValueOrDefault(level.Id);
            var button = new Button
            {
                Margin = new Thickness(4),
                MinHeight = 72,
                Background = InkButton,
                BorderBrush = Line,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Foreground = Foam,
                IsEnabled = !locked,
                Opacity = locked ? 0.35 : 1,
                HorizontalContentAlignment = HorizontalAlignment.Center,
                VerticalContentAlignment = VerticalAlignment.Center,
                Content = new StackPanel
                {
                    Spacing = 4,
                    Children =
                    {
                        new TextBlock
                        {
                            Text = level.Id.ToString(),
                            FontWeight = FontWeight.Bold,
                            FontSize = 16,
                            HorizontalAlignment = HorizontalAlignment.Center,
                        },
                        new TextBlock
                        {
                            Text = new string('★', stars) + new string('☆', 3 - stars),
                            Foreground = Amber,
                            FontSize = 10,
                            HorizontalAlignment = HorizontalAlignment.Center,
                        },
                    },
                },
            };
            ToolTip.SetTip(button, $"{level.Title} — {level.Hint}");
            if (!locked)
            {
                button.Click += (_, _) =>
                {
                    Sfx.Unlock();
                    Sfx.Tap();
                    StartGame(ModeId.Campaign, level);
                };
            }

            Grid.SetColumn(button, i % 5);
            Grid.SetRow(button, i / 5);
            grid.Children.Add(button);
        }

        var page = new DockPanel { Margin = new Thickness(16, 12) };
        var head = Header("Campaign", ShowHome);
        DockPanel.SetDock(head, Dock.Top);
        page.Children.Add(head);
        page.Children.Add(new ScrollViewer { Content = grid });
        Content = Frame(page);
    }

    private void StartGame(ModeId mode, CampaignLevel? level = null)
    {
        _screen = Screen.Play;
        _overlay = OverlayKind.None;
        _campaignLevel = level;
        _input.Detach();

        _board = new BoardView();
        _next = new NextView { Width = 56, Height = 150 };
        _scoreText = HudValue("0");
        _levelText = HudValue(level is null ? "1" : level.Id.ToString());
        _levelLabel = HudLabel(level is null ? "Level" : "Stage");
        _objectiveText = new TextBlock
        {
            Foreground = Amber,
            FontSize = 12,
            TextAlignment = TextAlignment.Center,
            TextWrapping = TextWrapping.Wrap,
            Width = 72,
            Text = level is null
                ? mode == ModeId.Nightmare ? "Clear 8" : "Limitless"
                : CampaignCatalog.Describe(level.Objective),
        };

        var pause = IconButton("Ⅱ");
        pause.Click += (_, _) => TogglePause();
        var home = IconButton("⌂");
        home.Click += (_, _) =>
        {
            if (_campaignLevel is not null)
                ShowCampaign();
            else
                ShowHome();
        };

        var hud = new Grid { Margin = new Thickness(4, 0, 4, 8) };
        hud.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        hud.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
        hud.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        var left = new StackPanel();
        left.Children.Add(HudLabel("Score"));
        left.Children.Add(_scoreText);
        var center = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        center.Children.Add(pause);
        center.Children.Add(home);
        var right = new StackPanel { HorizontalAlignment = HorizontalAlignment.Right };
        right.Children.Add(_levelLabel);
        right.Children.Add(_levelText);
        Grid.SetColumn(center, 1);
        Grid.SetColumn(right, 2);
        hud.Children.Add(left);
        hud.Children.Add(center);
        hud.Children.Add(right);

        _overlayHost = new Panel();
        var boardHost = new Grid();
        boardHost.Children.Add(_board);
        boardHost.Children.Add(_overlayHost);

        var side = new StackPanel { Spacing = 10, Width = 80, Margin = new Thickness(8, 4, 0, 0) };
        var nextBox = new Border
        {
            Background = Brush(0xB3, 0x08, 0x14, 0x1E),
            BorderBrush = Line,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(4, 6, 4, 8),
            Child = new StackPanel
            {
                Children =
                {
                    new TextBlock
                    {
                        Text = "NEXT",
                        FontSize = 10,
                        LetterSpacing = 1.4,
                        Foreground = Muted,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        Margin = new Thickness(0, 0, 0, 4),
                    },
                    _next,
                },
            },
        };
        side.Children.Add(nextBox);
        side.Children.Add(_objectiveText);

        var stage = new Grid();
        stage.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        stage.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
        Grid.SetColumn(side, 1);
        stage.Children.Add(boardHost);
        stage.Children.Add(side);

        var controls = new Grid { Margin = new Thickness(0, 8, 0, 0), ColumnSpacing = 8, RowSpacing = 8 };
        for (var c = 0; c < 4; c++)
            controls.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        controls.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        controls.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        AddPad(controls, "↺", "rotL", 0, 0);
        AddPad(controls, "←", "left", 0, 1);
        AddPad(controls, "→", "right", 0, 2);
        AddPad(controls, "↻", "rotR", 0, 3);
        AddPad(controls, "↓", "soft", 1, 0, 2);
        AddPad(controls, "⬇", "hard", 1, 2, 2);

        var page = new Grid { Margin = new Thickness(12, 10) };
        page.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        page.RowDefinitions.Add(new RowDefinition(GridLength.Star));
        page.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        Grid.SetRow(stage, 1);
        Grid.SetRow(controls, 2);
        page.Children.Add(hud);
        page.Children.Add(stage);
        page.Children.Add(controls);

        _game = new ColorisGame(new GameConfig
        {
            Mode = mode,
            ClearLen = level?.ClearLen,
            StartLevel = level?.StartLevel ?? (mode == ModeId.Nightmare ? 7 : 1),
            PieceQueue = level?.PieceQueue,
            InitialBoard = level?.Board,
            Objective = level?.Objective,
            Seed = level is null ? null : 1000 + level.Id,
            OnEvent = HandleEvent,
        });
        _board.Game = _game;
        _next.Game = _game;
        _input.Attach(_game);
        Content = Frame(page);
        _lastMs = 0;
        _clock.Restart();
        _timer.Start();
        Focus();
    }

    private void HandleEvent(GameEvent gameEvent)
    {
        if (_board is null || _game is null)
            return;

        switch (gameEvent)
        {
            case MoveEvent:
                Sfx.Move();
                break;
            case RotateEvent:
                Sfx.Rotate();
                break;
            case LockEvent:
                Sfx.Lock();
                break;
            case HardDropEvent:
                Sfx.HardDrop();
                _board.TriggerShake(5);
                break;
            case ClearEvent clear:
                Sfx.Clear(clear.Cascade);
                _board.FlashCells(clear.Cells);
                _board.TriggerShake(4 + clear.Cascade * 2);
                foreach (var cell in clear.Cells)
                {
                    var point = _board.CellCenter(cell.R, cell.C);
                    _board.Particles.Burst(point.X, point.Y, cell.Color, 6);
                }
                break;
            case GameOverEvent:
                Sfx.Lose();
                PersistScores();
                ShowOverlay(OverlayKind.Lose);
                break;
            case WinEvent:
                Sfx.Win();
                PersistCampaignWin();
                ShowOverlay(OverlayKind.Win);
                break;
        }
    }

    private void Frame()
    {
        if (_game is null || _board is null || _next is null)
            return;

        var now = _clock.ElapsedMilliseconds;
        var dt = Math.Min(50, now - _lastMs);
        _lastMs = now;

        _input.Update(dt);
        if (_overlay == OverlayKind.None)
            _game.Tick(dt);

        _board.Particles.Update(dt);
        _board.Advance(dt);
        _board.InvalidateVisual();
        _next.InvalidateVisual();
        DrawHud();
    }

    private void DrawHud()
    {
        if (_game is null || _scoreText is null || _levelText is null)
            return;

        _scoreText.Text = _game.State.Score.ToString("N0");
        if (_campaignLevel is { } level)
        {
            _levelText.Text = level.Id.ToString();
            if (_levelLabel is not null)
                _levelLabel.Text = "STAGE";
            if (_objectiveText is not null)
                _objectiveText.Text = $"{CampaignCatalog.Describe(level.Objective)} · {Progress(level)}";
        }
        else
        {
            _levelText.Text = _game.State.Level.ToString();
            if (_levelLabel is not null)
                _levelLabel.Text = "LEVEL";
        }
    }

    private string Progress(CampaignLevel level)
    {
        if (_game is null)
            return "";

        int progress;
        int target;
        switch (level.Objective)
        {
            case ClearLines lines:
                progress = _game.State.ObjectiveProgress;
                target = lines.Count;
                break;
            case SurviveDrops drops:
                progress = _game.State.Drops;
                target = drops.Count;
                break;
            case ScoreTarget score:
                progress = _game.State.Score;
                target = score.Target;
                break;
            case ClearCells cells:
                progress = _game.State.CellsCleared;
                target = cells.Count;
                break;
            case ClearColor color:
                progress = _game.State.ColorCleared.GetValueOrDefault(color.Color);
                target = color.Count;
                break;
            default:
                return "";
        }

        return $"{Math.Min(progress, target)}/{target}";
    }

    private void TogglePause()
    {
        if (_game is null || _screen != Screen.Play)
            return;

        if (_overlay == OverlayKind.None && _game.State.Status == PlayStatus.Playing)
        {
            _game.Pause();
            ShowOverlay(OverlayKind.Pause);
        }
        else if (_overlay == OverlayKind.Pause)
        {
            HideOverlay();
            _game.Pause();
        }
    }

    private void ShowOverlay(OverlayKind kind)
    {
        if (_overlayHost is null || _game is null)
            return;

        _overlay = kind;
        _overlayHost.Children.Clear();
        var title = kind switch
        {
            OverlayKind.Pause => "Paused",
            OverlayKind.Win => "Cleared!",
            _ => "Topped out",
        };
        var detail = $"Score {_game.State.Score:N0}";
        if (_campaignLevel is not null)
            detail += $" · {_campaignLevel.Title}";

        var buttons = new StackPanel { Spacing = 8 };
        if (kind == OverlayKind.Pause)
            buttons.Children.Add(PrimaryButton("Resume", () =>
            {
                HideOverlay();
                _game?.Pause();
            }));
        else
            buttons.Children.Add(PrimaryButton("Again", () =>
            {
                if (_campaignLevel is { } level)
                    StartGame(ModeId.Campaign, level);
                else
                    StartGame(_game!.Mode);
            }));

        buttons.Children.Add(GhostButton(_campaignLevel is null ? "Menu" : "Levels", () =>
        {
            if (_campaignLevel is not null)
                ShowCampaign();
            else
                ShowHome();
        }));

        if (kind == OverlayKind.Win && _campaignLevel is { Id: < 200 })
        {
            buttons.Children.Add(GhostButton("Next level", () =>
            {
                var next = CampaignCatalog.Levels.FirstOrDefault(level => level.Id == _campaignLevel.Id + 1);
                if (next is not null)
                    StartGame(ModeId.Campaign, next);
            }));
        }

        var card = new StackPanel
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Spacing = 8,
            MaxWidth = 280,
            Children =
            {
                new TextBlock
                {
                    Text = title,
                    FontSize = 36,
                    FontWeight = FontWeight.Bold,
                    HorizontalAlignment = HorizontalAlignment.Center,
                },
                new TextBlock
                {
                    Text = detail,
                    Foreground = Muted,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    TextWrapping = TextWrapping.Wrap,
                    TextAlignment = TextAlignment.Center,
                    Margin = new Thickness(0, 0, 0, 8),
                },
                buttons,
            },
        };

        _overlayHost.Children.Add(new Border
        {
            Background = Brush(0xB8, 0x04, 0x0A, 0x10),
            Child = card,
        });
    }

    private void HideOverlay()
    {
        _overlay = OverlayKind.None;
        _overlayHost?.Children.Clear();
    }

    private void PersistScores()
    {
        if (_game is null)
            return;

        if (_game.Mode == ModeId.Endless && _game.State.Score > _save.HighEndless)
        {
            _save.HighEndless = _game.State.Score;
            SaveStore.Update(_save, _ => { });
        }

        if (_game.Mode == ModeId.Nightmare && _game.State.Score > _save.HighNightmare)
        {
            _save.HighNightmare = _game.State.Score;
            SaveStore.Update(_save, _ => { });
        }
    }

    private void PersistCampaignWin()
    {
        if (_game is null || _campaignLevel is null)
            return;

        var stars = 1;
        if (_game.State.Score >= _campaignLevel.Stars.Score2)
            stars = 2;
        if (_game.State.Score >= _campaignLevel.Stars.Score3)
            stars = 3;

        var prev = _save.CampaignStars.GetValueOrDefault(_campaignLevel.Id);
        _save.CampaignStars[_campaignLevel.Id] = Math.Max(prev, stars);
        _save.CampaignUnlocked = Math.Max(_save.CampaignUnlocked, Math.Min(200, _campaignLevel.Id + 1));
        SaveStore.Update(_save, _ => { });
    }

    private void LeavePlay()
    {
        _timer.Stop();
        _input.Detach();
        _game = null;
        _board = null;
        _next = null;
        _overlayHost = null;
        _overlay = OverlayKind.None;
        _campaignLevel = null;
    }

    private void AddPad(Grid grid, string label, string action, int row, int col, int span = 1)
    {
        var button = new Button
        {
            Content = label,
            MinHeight = 54,
            Margin = new Thickness(0),
            FontSize = 20,
            FontWeight = FontWeight.Bold,
            Background = new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
                EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
                GradientStops =
                {
                    new GradientStop(Color.Parse("#E61C303C"), 0),
                    new GradientStop(Color.Parse("#D90C1822"), 1),
                },
            },
            BorderBrush = Line,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(14),
            Foreground = Foam,
            Focusable = false,
        };
        button.PointerPressed += (_, e) =>
        {
            if (!e.GetCurrentPoint(button).Properties.IsLeftButtonPressed)
                return;
            e.Pointer.Capture(button);
            e.Handled = true;
            Sfx.Unlock();
            _input.Press(action);
        };
        button.PointerReleased += (_, e) =>
        {
            if (Equals(e.Pointer.Captured, button))
                e.Pointer.Capture(null);
            _input.Release(action);
        };
        button.PointerCaptureLost += (_, _) => _input.Release(action);
        Grid.SetRow(button, row);
        Grid.SetColumn(button, col);
        Grid.SetColumnSpan(button, span);
        grid.Children.Add(button);
    }

    private static Control Frame(Control child) => new Border
    {
        MaxWidth = 520,
        HorizontalAlignment = HorizontalAlignment.Stretch,
        Child = child,
    };

    private static Control Header(string title, Action back)
    {
        var row = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 12,
            Margin = new Thickness(0, 4, 0, 8),
        };
        var button = IconButton("←");
        button.Click += (_, _) => back();
        row.Children.Add(button);
        row.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 28,
            FontWeight = FontWeight.Bold,
            VerticalAlignment = VerticalAlignment.Center,
        });
        return row;
    }

    private static Button ModeButton(string title, string desc, IBrush titleBrush, Action onClick)
    {
        var button = new Button
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Left,
            Background = new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
                EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative),
                GradientStops =
                {
                    new GradientStop(Color.Parse("#BF142834"), 0),
                    new GradientStop(Color.Parse("#8C0A1620"), 1),
                },
            },
            BorderBrush = Line,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(16),
            Padding = new Thickness(18, 14),
            Margin = new Thickness(0, 0, 0, 10),
            Content = new StackPanel
            {
                Children =
                {
                    new TextBlock { Text = title, FontSize = 22, FontWeight = FontWeight.Bold, Foreground = titleBrush },
                    new TextBlock { Text = desc, FontSize = 14, Foreground = Muted, Margin = new Thickness(0, 4, 0, 0) },
                },
            },
        };
        button.PointerEntered += (_, _) => button.BorderBrush = Brush(0x73, 0x2D, 0xD4, 0xBF);
        button.PointerExited += (_, _) => button.BorderBrush = Line;
        button.Click += (_, _) =>
        {
            Sfx.Unlock();
            Sfx.Tap();
            onClick();
        };
        return button;
    }

    private static Button IconButton(string text) => new()
    {
        Content = text,
        Width = 42,
        Height = 42,
        Padding = new Thickness(0),
        FontSize = 16,
        Background = InkButton,
        Foreground = Foam,
        BorderBrush = Line,
        BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(12),
        HorizontalContentAlignment = HorizontalAlignment.Center,
        VerticalContentAlignment = VerticalAlignment.Center,
    };

    private static Button GhostButton(string text, Action? onClick = null)
    {
        var button = new Button
        {
            Content = text,
            Background = Brushes.Transparent,
            Foreground = Foam,
            BorderBrush = Line,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(14),
            Padding = new Thickness(16, 12),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            FontWeight = FontWeight.Bold,
        };
        if (onClick is not null)
            button.Click += (_, _) => onClick();
        return button;
    }

    private static Button PrimaryButton(string text, Action onClick)
    {
        var button = new Button
        {
            Content = text,
            Foreground = Brush(0x04, 0x20, 0x18),
            Background = new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
                EndPoint = new RelativePoint(1, 0, RelativeUnit.Relative),
                GradientStops =
                {
                    new GradientStop(Color.Parse("#2DD4BF"), 0),
                    new GradientStop(Color.Parse("#1FA896"), 1),
                },
            },
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(14),
            Padding = new Thickness(16, 12),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            FontWeight = FontWeight.Bold,
        };
        button.Click += (_, _) => onClick();
        return button;
    }

    private static TextBlock HudLabel(string text) => new()
    {
        Text = text.ToUpperInvariant(),
        FontSize = 10,
        LetterSpacing = 1.4,
        Foreground = Muted,
    };

    private static TextBlock HudValue(string text) => new()
    {
        Text = text,
        FontSize = 22,
        FontWeight = FontWeight.Bold,
    };

    private static TextBlock Heading(string text) => new()
    {
        Text = text,
        FontSize = 20,
        FontWeight = FontWeight.Bold,
        Margin = new Thickness(0, 8, 0, 0),
    };

    private static TextBlock Body(string text) => new()
    {
        Text = text,
        Foreground = Muted,
        FontSize = 15,
        TextWrapping = TextWrapping.Wrap,
        MaxWidth = 460,
    };

    private static SolidColorBrush Brush(byte r, byte g, byte b) => new(Color.FromRgb(r, g, b));

    private static SolidColorBrush Brush(byte a, byte r, byte g, byte b) => new(Color.FromArgb(a, r, g, b));
}
