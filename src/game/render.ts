import { COLS, ROWS, HIDDEN_ROWS, COLOR_HEX, type ColorId } from './constants';
import { cellPositions, SHAPES, type ActivePiece } from './pieces';
import type { Game } from './game';
import type { ParticleSystem } from './particles';

export interface RenderFlash {
  cells: { r: number; c: number; color: ColorId }[];
  age: number;
  max: number;
}

export class Renderer {
  canvas: HTMLCanvasElement;
  ctx: CanvasRenderingContext2D;
  cell = 28;
  padX = 0;
  padY = 0;
  shake = 0;
  flashes: RenderFlash[] = [];

  constructor(canvas: HTMLCanvasElement) {
    this.canvas = canvas;
    this.ctx = canvas.getContext('2d')!;
  }

  resize(cssW: number, cssH: number): void {
    const dpr = Math.min(window.devicePixelRatio || 1, 2);
    this.canvas.width = Math.floor(cssW * dpr);
    this.canvas.height = Math.floor(cssH * dpr);
    this.canvas.style.width = `${cssW}px`;
    this.canvas.style.height = `${cssH}px`;
    this.ctx.setTransform(dpr, 0, 0, dpr, 0, 0);

    const maxCellW = (cssW - 8) / COLS;
    const maxCellH = (cssH - 8) / ROWS;
    this.cell = Math.floor(Math.min(maxCellW, maxCellH));
    this.padX = Math.floor((cssW - this.cell * COLS) / 2);
    this.padY = Math.floor((cssH - this.cell * ROWS) / 2);
  }

  triggerShake(amount = 6): void {
    this.shake = Math.max(this.shake, amount);
  }

  flashCells(cells: { r: number; c: number; color: ColorId }[]): void {
    this.flashes.push({ cells, age: 0, max: 220 });
  }

  private cellOrigin(r: number, c: number): { x: number; y: number } {
    const vr = r - HIDDEN_ROWS;
    return {
      x: this.padX + c * this.cell,
      y: this.padY + vr * this.cell,
    };
  }

  drawCell(
    r: number,
    c: number,
    color: ColorId,
    alpha = 1,
    opts: { ghost?: boolean; glow?: boolean } = {},
  ): void {
    if (r < HIDDEN_ROWS) return;
    const { x, y } = this.cellOrigin(r, c);
    const s = this.cell;
    const hex = COLOR_HEX[color];
    const ctx = this.ctx;
    ctx.save();
    ctx.globalAlpha = alpha;
    if (opts.ghost) {
      ctx.strokeStyle = hex;
      ctx.lineWidth = 2;
      ctx.globalAlpha = 0.35;
      ctx.strokeRect(x + 3, y + 3, s - 6, s - 6);
      ctx.globalAlpha = 0.12;
      ctx.fillStyle = hex;
      ctx.fillRect(x + 3, y + 3, s - 6, s - 6);
    } else {
      const g = ctx.createLinearGradient(x, y, x, y + s);
      g.addColorStop(0, hex);
      g.addColorStop(1, shade(hex, -28));
      ctx.fillStyle = g;
      roundRect(ctx, x + 1.5, y + 1.5, s - 3, s - 3, 4);
      ctx.fill();
      ctx.fillStyle = 'rgba(255,255,255,0.22)';
      roundRect(ctx, x + 3, y + 3, s - 6, s * 0.28, 3);
      ctx.fill();
      if (opts.glow) {
        ctx.shadowColor = hex;
        ctx.shadowBlur = 12;
        ctx.strokeStyle = hex;
        ctx.lineWidth = 1.5;
        roundRect(ctx, x + 1.5, y + 1.5, s - 3, s - 3, 4);
        ctx.stroke();
      }
    }
    ctx.restore();
  }

  draw(game: Game, particles: ParticleSystem, dt: number): void {
    const ctx = this.ctx;
    const w = this.canvas.clientWidth;
    const h = this.canvas.clientHeight;

    let ox = 0;
    let oy = 0;
    if (this.shake > 0.2) {
      ox = (Math.random() - 0.5) * this.shake;
      oy = (Math.random() - 0.5) * this.shake;
      this.shake *= 0.85;
    } else this.shake = 0;

    ctx.clearRect(0, 0, w, h);
    ctx.save();
    ctx.translate(ox, oy);

    const wellX = this.padX;
    const wellY = this.padY;
    const wellW = COLS * this.cell;
    const wellH = ROWS * this.cell;
    const bg = ctx.createLinearGradient(wellX, wellY, wellX, wellY + wellH);
    bg.addColorStop(0, 'rgba(8, 22, 34, 0.92)');
    bg.addColorStop(1, 'rgba(4, 12, 20, 0.96)');
    ctx.fillStyle = bg;
    roundRect(ctx, wellX - 2, wellY - 2, wellW + 4, wellH + 4, 10);
    ctx.fill();

    ctx.strokeStyle = 'rgba(125, 200, 210, 0.06)';
    ctx.lineWidth = 1;
    for (let c = 1; c < COLS; c++) {
      const x = wellX + c * this.cell;
      ctx.beginPath();
      ctx.moveTo(x, wellY);
      ctx.lineTo(x, wellY + wellH);
      ctx.stroke();
    }
    for (let r = 1; r < ROWS; r++) {
      const y = wellY + r * this.cell;
      ctx.beginPath();
      ctx.moveTo(wellX, y);
      ctx.lineTo(wellX + wellW, y);
      ctx.stroke();
    }

    const board = game.state.board;
    for (let r = HIDDEN_ROWS; r < board.length; r++) {
      for (let c = 0; c < COLS; c++) {
        const cell = board[r][c];
        if (cell) this.drawCell(r, c, cell);
      }
    }

    const active = game.state.active;
    if (active && (game.state.status === 'playing' || game.state.status === 'paused')) {
      const ghost = { ...active, row: game.state.ghostRow };
      for (const cell of cellPositions(ghost)) {
        this.drawCell(cell.r, cell.c, cell.color, 1, { ghost: true });
      }
      for (const cell of cellPositions(active)) {
        this.drawCell(cell.r, cell.c, cell.color, 1, { glow: true });
      }
    }

    const nextFlashes: RenderFlash[] = [];
    for (const f of this.flashes) {
      f.age += dt;
      const t = f.age / f.max;
      if (t >= 1) continue;
      for (const cell of f.cells) {
        if (cell.r < HIDDEN_ROWS) continue;
        const { x, y } = this.cellOrigin(cell.r, cell.c);
        ctx.save();
        ctx.globalAlpha = (1 - t) * 0.9;
        ctx.fillStyle = '#fff';
        roundRect(ctx, x, y, this.cell, this.cell, 4);
        ctx.fill();
        ctx.restore();
      }
      nextFlashes.push(f);
    }
    this.flashes = nextFlashes;

    particles.draw(ctx);
    ctx.restore();

    ctx.strokeStyle = 'rgba(45, 212, 191, 0.28)';
    ctx.lineWidth = 2;
    roundRect(ctx, wellX - 2, wellY - 2, wellW + 4, wellH + 4, 10);
    ctx.stroke();
  }

  cellCenter(r: number, c: number): { x: number; y: number } {
    const { x, y } = this.cellOrigin(r, c);
    return { x: x + this.cell / 2, y: y + this.cell / 2 };
  }
}

export function drawMiniPiece(
  ctx: CanvasRenderingContext2D,
  piece: ActivePiece,
  cx: number,
  cy: number,
  cell: number,
): void {
  const shape = SHAPES[piece.type][0];
  let minR = 99,
    maxR = -99,
    minC = 99,
    maxC = -99;
  for (const [r, c] of shape) {
    minR = Math.min(minR, r);
    maxR = Math.max(maxR, r);
    minC = Math.min(minC, c);
    maxC = Math.max(maxC, c);
  }
  const w = (maxC - minC + 1) * cell;
  const h = (maxR - minR + 1) * cell;
  const ox = cx - w / 2;
  const oy = cy - h / 2;
  shape.forEach(([r, c], i) => {
    const color = piece.colors[i];
    const x = ox + (c - minC) * cell;
    const y = oy + (r - minR) * cell;
    const hex = COLOR_HEX[color];
    ctx.fillStyle = hex;
    roundRect(ctx, x + 1, y + 1, cell - 2, cell - 2, 3);
    ctx.fill();
  });
}

function roundRect(
  ctx: CanvasRenderingContext2D,
  x: number,
  y: number,
  w: number,
  h: number,
  r: number,
): void {
  const rr = Math.min(r, w / 2, h / 2);
  ctx.beginPath();
  ctx.moveTo(x + rr, y);
  ctx.arcTo(x + w, y, x + w, y + h, rr);
  ctx.arcTo(x + w, y + h, x, y + h, rr);
  ctx.arcTo(x, y + h, x, y, rr);
  ctx.arcTo(x, y, x + w, y, rr);
  ctx.closePath();
}

function shade(hex: string, amt: number): string {
  const n = parseInt(hex.slice(1), 16);
  const r = Math.max(0, Math.min(255, ((n >> 16) & 255) + amt));
  const g = Math.max(0, Math.min(255, ((n >> 8) & 255) + amt));
  const b = Math.max(0, Math.min(255, (n & 255) + amt));
  return `rgb(${r},${g},${b})`;
}
