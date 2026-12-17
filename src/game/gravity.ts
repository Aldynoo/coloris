import { COLS, TOTAL_ROWS } from './constants';
import type { Board } from './board';

/**
 * Column gravity: after clears, each column's remaining cells fall
 * straight down independently (no sideways slide). Cascades with clear rechecks.
 */
export function applyColumnGravity(board: Board): boolean {
  let moved = false;
  for (let c = 0; c < COLS; c++) {
    const stack: (typeof board)[0][0][] = [];
    for (let r = TOTAL_ROWS - 1; r >= 0; r--) {
      if (board[r][c] !== null) stack.push(board[r][c]);
    }
    for (let r = TOTAL_ROWS - 1; r >= 0; r--) {
      const next = stack.length ? stack.shift()! : null;
      if (board[r][c] !== next) {
        board[r][c] = next;
        moved = true;
      }
    }
  }
  return moved;
}
