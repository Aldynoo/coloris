import {
  CLEAR_LEN,
  COLS,
  HIDDEN_ROWS,
  LOCK_DELAY_MS,
  SCORE,
  dropIntervalMs,
  levelFromLines,
  type ModeId,
  type ColorId,
  type PieceType,
} from './constants';
import { Bag } from './bag';
import {
  createBoard,
  collides,
  lockCells,
  isToppedOut,
  type Board,
} from './board';
import { findClears, applyClears } from './clear';
import { applyColumnGravity } from './gravity';
import {
  createPiece,
  cellPositions,
  SHAPES,
  KICKS_I,
  KICKS_JLSTZ,
  type ActivePiece,
} from './pieces';

export interface GameConfig {
  mode: ModeId;
  clearLen?: number;
  startLevel?: number;
  pieceQueue?: PieceType[];
  initialBoard?: (ColorId | null)[][];
  objective?: CampaignObjective;
  seed?: number;
  onEvent?: (e: GameEvent) => void;
}

export type CampaignObjective =
  | { type: 'clear_lines'; count: number }
  | { type: 'survive_drops'; count: number }
  | { type: 'score'; target: number }
  | { type: 'clear_cells'; count: number }
  | { type: 'clear_color'; color: ColorId; count: number };

export type GameEvent =
  | { type: 'lock'; cells: { r: number; c: number; color: ColorId }[] }
  | { type: 'clear'; cells: { r: number; c: number; color: ColorId }[]; cascade: number; lines: number }
  | { type: 'hardDrop' }
  | { type: 'rotate' }
  | { type: 'move' }
  | { type: 'gameOver' }
  | { type: 'win' }
  | { type: 'spawn'; piece: ActivePiece };

export interface GameState {
  board: Board;
  active: ActivePiece | null;
  next: ActivePiece[];
  score: number;
  level: number;
  lines: number;
  cellsCleared: number;
  colorCleared: Partial<Record<ColorId, number>>;
  drops: number;
  status: 'playing' | 'resolving' | 'paused' | 'won' | 'lost';
  combo: number;
  ghostRow: number;
  objectiveProgress: number;
}

function mulberry32(a: number): () => number {
  return () => {
    let t = (a += 0x6d2b79f5);
    t = Math.imul(t ^ (t >>> 15), t | 1);
    t ^= t + Math.imul(t ^ (t >>> 7), t | 61);
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}

export class Game {
  readonly mode: ModeId;
  readonly clearLen: number;
  readonly objective?: CampaignObjective;
  private bag: Bag;
  private rng: () => number;
  private emit: (e: GameEvent) => void;
  private dropAcc = 0;
  private lockAcc = 0;
  private locking = false;
  private softDropping = false;
  private _pendingCascade = 0;
  private _resolveWait = 0;
  state: GameState;

  constructor(cfg: GameConfig) {
    this.mode = cfg.mode;
    this.clearLen = cfg.clearLen ?? CLEAR_LEN[cfg.mode] ?? 7;
    this.objective = cfg.objective;
    this.rng = cfg.seed != null ? mulberry32(cfg.seed) : Math.random;
    this.bag = new Bag(this.rng);
    this.emit = cfg.onEvent ?? (() => {});

    if (cfg.pieceQueue?.length) this.bag.preload(cfg.pieceQueue);

    const board = createBoard();
    if (cfg.initialBoard) {
      const src = cfg.initialBoard;
      const offset = HIDDEN_ROWS;
      for (let r = 0; r < src.length && r < 20; r++) {
        for (let c = 0; c < COLS; c++) {
          board[r + offset][c] = src[r][c] ?? null;
        }
      }
    }

    const startLevel = cfg.startLevel ?? (cfg.mode === 'nightmare' ? 7 : 1);

    this.state = {
      board,
      active: null,
      next: [],
      score: 0,
      level: startLevel,
      lines: 0,
      cellsCleared: 0,
      colorCleared: {},
      drops: 0,
      status: 'playing',
      combo: 0,
      ghostRow: 0,
      objectiveProgress: 0,
    };

    this.refillNext();
    this.spawn();
  }

  private refillNext(): void {
    while (this.state.next.length < 3) {
      const type = this.bag.next();
      this.state.next.push(createPiece(type, this.state.level, this.mode, this.rng));
    }
  }

  private spawn(): void {
    this.refillNext();
    const piece = this.state.next.shift()!;
    piece.row = 0;
    piece.col = piece.type === 'O' ? 4 : 3;
    piece.rot = 0;
    this.state.active = piece;
    this.locking = false;
    this.lockAcc = 0;
    this.dropAcc = 0;
    this.updateGhost();

    if (collides(this.state.board, cellPositions(piece))) {
      this.state.status = 'lost';
      this.emit({ type: 'gameOver' });
      return;
    }
    this.emit({ type: 'spawn', piece });
  }

  private updateGhost(): void {
    const p = this.state.active;
    if (!p) {
      this.state.ghostRow = 0;
      return;
    }
    let ghost = { ...p };
    while (true) {
      const next = { ...ghost, row: ghost.row + 1 };
      if (collides(this.state.board, cellPositions(next))) break;
      ghost = next;
    }
    this.state.ghostRow = ghost.row;
  }

  setSoftDrop(on: boolean): void {
    this.softDropping = on;
  }

  move(dx: number): boolean {
    if (this.state.status !== 'playing' || !this.state.active) return false;
    const next = { ...this.state.active, col: this.state.active.col + dx };
    if (collides(this.state.board, cellPositions(next))) return false;
    this.state.active = next;
    this.locking = false;
    this.lockAcc = 0;
    this.updateGhost();
    this.emit({ type: 'move' });
    return true;
  }

  rotate(dir: 1 | -1): boolean {
    if (this.state.status !== 'playing' || !this.state.active) return false;
    const p = this.state.active;
    if (p.type === 'O') return false;
    const from = p.rot;
    const to = (from + dir + 4) % 4;
    const key = `${from}>${to}`;
    const kicks = (p.type === 'I' ? KICKS_I : KICKS_JLSTZ)[key] ?? [[0, 0]];

    for (const [kx, ky] of kicks) {
      const trial: ActivePiece = {
        ...p,
        rot: to,
        col: p.col + kx,
        row: p.row - ky,
      };
      if (!collides(this.state.board, cellPositions(trial))) {
        this.state.active = trial;
        this.locking = false;
        this.lockAcc = 0;
        this.updateGhost();
        this.emit({ type: 'rotate' });
        return true;
      }
    }
    return false;
  }

  softDropStep(): boolean {
    if (this.state.status !== 'playing' || !this.state.active) return false;
    const next = { ...this.state.active, row: this.state.active.row + 1 };
    if (!collides(this.state.board, cellPositions(next))) {
      this.state.active = next;
      this.state.score += SCORE.softDrop;
      this.locking = false;
      this.lockAcc = 0;
      this.updateGhost();
      return true;
    }
    this.locking = true;
    return false;
  }

  hardDrop(): void {
    if (this.state.status !== 'playing' || !this.state.active) return;
    let dist = 0;
    while (this.softDropStep()) dist++;
    this.state.score += dist * SCORE.hardDrop;
    this.emit({ type: 'hardDrop' });
    this.lockPiece();
  }

  private lockPiece(): void {
    const p = this.state.active;
    if (!p) return;
    const cells = cellPositions(p);
    lockCells(this.state.board, cells);
    this.emit({ type: 'lock', cells });
    this.state.active = null;
    this.state.drops += 1;
    this.state.status = 'resolving';
    this.resolveClears(0);
  }

  private resolveClears(cascade: number): void {
    const found = findClears(this.state.board, this.clearLen);
    if (found.cells.size === 0) {
      this.state.combo = cascade > 0 ? this.state.combo : 0;
      if (isToppedOut(this.state.board, HIDDEN_ROWS)) {
        this.state.status = 'lost';
        this.emit({ type: 'gameOver' });
        return;
      }
      this.checkObjective();
      if (this.state.status === 'won') return;
      this.state.status = 'playing';
      this.spawn();
      return;
    }

    const removed = applyClears(this.state.board, found.cells);
    const points = Math.round(
      SCORE.clearBase *
        found.lines *
        Math.pow(SCORE.cascadeMult, cascade) *
        (1 + removed.length * 0.05) +
        removed.length * SCORE.cellBonus,
    );
    this.state.score += points;
    this.state.lines += found.lines;
    this.state.cellsCleared += removed.length;
    for (const cell of removed) {
      this.state.colorCleared[cell.color] = (this.state.colorCleared[cell.color] ?? 0) + 1;
    }
    this.state.combo = cascade + 1;
    if (this.mode !== 'campaign' || !this.objective) {
      this.state.level = Math.max(this.state.level, levelFromLines(this.state.lines));
    }

    this.emit({ type: 'clear', cells: removed, cascade, lines: found.lines });
    applyColumnGravity(this.state.board);
    this._pendingCascade = cascade + 1;
  }

  continueResolve(dt: number): void {
    if (this.state.status !== 'resolving') return;
    this._resolveWait += dt;
    if (this._resolveWait < 140) return;
    this._resolveWait = 0;
    this.resolveClears(this._pendingCascade);
  }

  private checkObjective(): void {
    if (!this.objective) return;
    const o = this.objective;
    let progress = 0;
    let done = false;
    switch (o.type) {
      case 'clear_lines':
        progress = this.state.lines;
        done = progress >= o.count;
        break;
      case 'survive_drops':
        progress = this.state.drops;
        done = progress >= o.count;
        break;
      case 'score':
        progress = this.state.score;
        done = progress >= o.target;
        break;
      case 'clear_cells':
        progress = this.state.cellsCleared;
        done = progress >= o.count;
        break;
      case 'clear_color':
        progress = this.state.colorCleared[o.color] ?? 0;
        done = progress >= o.count;
        break;
    }
    this.state.objectiveProgress = progress;
    if (done) {
      this.state.status = 'won';
      this.emit({ type: 'win' });
    }
  }

  tick(dt: number): void {
    if (this.state.status === 'resolving') {
      this.continueResolve(dt);
      return;
    }
    if (this.state.status !== 'playing' || !this.state.active) return;

    const interval = this.softDropping
      ? Math.min(50, dropIntervalMs(this.state.level) / 16)
      : dropIntervalMs(this.state.level);

    this.dropAcc += dt;
    while (this.dropAcc >= interval) {
      this.dropAcc -= interval;
      const moved = this.softDropStep();
      if (!moved) break;
    }

    if (this.locking) {
      this.lockAcc += dt;
      if (this.lockAcc >= LOCK_DELAY_MS) {
        this.lockPiece();
      }
    } else {
      const next = { ...this.state.active!, row: this.state.active!.row + 1 };
      if (collides(this.state.board, cellPositions(next))) {
        this.locking = true;
      }
    }
  }

  pause(): void {
    if (this.state.status === 'playing') this.state.status = 'paused';
    else if (this.state.status === 'paused') this.state.status = 'playing';
  }

  getDropInterval(): number {
    return dropIntervalMs(this.state.level);
  }
}

export { SHAPES, cellPositions };
