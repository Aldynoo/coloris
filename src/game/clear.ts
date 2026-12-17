import { COLS, TOTAL_ROWS, type ColorId } from './constants';
import type { Board } from './board';

export interface ClearResult {
  cells: Set<string>;
  lines: number;
  colors: ColorId[];
}

function key(r: number, c: number): string {
  return `${r},${c}`;
}

/**
 * Same-color straight runs of length >= minLen along:
 *   vertical ↓, diagonal ↘, diagonal ↙
 * Horizontal excluded.
 */
export function findClears(board: Board, minLen: number): ClearResult {
  const marked = new Set<string>();
  const colorsHit = new Set<ColorId>();
  let lineCount = 0;

  const dirs: [number, number][] = [
    [1, 0],
    [1, 1],
    [1, -1],
  ];

  for (let r = 0; r < TOTAL_ROWS; r++) {
    for (let c = 0; c < COLS; c++) {
      const color = board[r][c];
      if (!color) continue;

      for (const [dr, dc] of dirs) {
        const pr = r - dr;
        const pc = c - dc;
        if (
          pr >= 0 &&
          pr < TOTAL_ROWS &&
          pc >= 0 &&
          pc < COLS &&
          board[pr][pc] === color
        ) {
          continue;
        }

        const run: [number, number][] = [];
        let rr = r;
        let cc = c;
        while (
          rr >= 0 &&
          rr < TOTAL_ROWS &&
          cc >= 0 &&
          cc < COLS &&
          board[rr][cc] === color
        ) {
          run.push([rr, cc]);
          rr += dr;
          cc += dc;
        }

        if (run.length >= minLen) {
          lineCount += 1;
          colorsHit.add(color);
          for (const [cr, cc2] of run) marked.add(key(cr, cc2));
        }
      }
    }
  }

  return { cells: marked, lines: lineCount, colors: [...colorsHit] };
}

export function applyClears(board: Board, cells: Set<string>): { r: number; c: number; color: ColorId }[] {
  const removed: { r: number; c: number; color: ColorId }[] = [];
  for (const k of cells) {
    const [rs, cs] = k.split(',');
    const r = Number(rs);
    const c = Number(cs);
    const color = board[r][c];
    if (color) {
      removed.push({ r, c, color });
      board[r][c] = null;
    }
  }
  return removed;
}
