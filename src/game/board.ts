import { COLS, TOTAL_ROWS, type ColorId } from './constants';

export type Cell = ColorId | null;
export type Board = Cell[][];

export function createBoard(): Board {
  return Array.from({ length: TOTAL_ROWS }, () => Array<Cell>(COLS).fill(null));
}

export function cloneBoard(b: Board): Board {
  return b.map((row) => row.slice());
}

export function inBounds(r: number, c: number): boolean {
  return r >= 0 && r < TOTAL_ROWS && c >= 0 && c < COLS;
}

export function isEmpty(board: Board, r: number, c: number): boolean {
  return inBounds(r, c) && board[r][c] === null;
}

export function collides(
  board: Board,
  cells: { r: number; c: number }[],
): boolean {
  for (const { r, c } of cells) {
    if (c < 0 || c >= COLS || r >= TOTAL_ROWS) return true;
    if (r >= 0 && board[r][c] !== null) return true;
  }
  return false;
}

export function lockCells(
  board: Board,
  cells: { r: number; c: number; color: ColorId }[],
): void {
  for (const { r, c, color } of cells) {
    if (r >= 0 && r < TOTAL_ROWS && c >= 0 && c < COLS) {
      board[r][c] = color;
    }
  }
}

export function isToppedOut(board: Board, hiddenRows: number): boolean {
  for (let r = 0; r < hiddenRows; r++) {
    for (let c = 0; c < COLS; c++) {
      if (board[r][c] !== null) return true;
    }
  }
  return false;
}
