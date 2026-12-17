export const COLS = 10;
export const ROWS = 20;
export const HIDDEN_ROWS = 2;
export const TOTAL_ROWS = ROWS + HIDDEN_ROWS;

/** Palette — teal / coral / amber / mint / sky (avoid purple-AI look) */
export const COLORS = ['teal', 'coral', 'amber', 'mint', 'sky'] as const;
export type ColorId = (typeof COLORS)[number];

export const COLOR_HEX: Record<ColorId, string> = {
  teal: '#2DD4BF',
  coral: '#FF6B4A',
  amber: '#F5C542',
  mint: '#7CFFB2',
  sky: '#5BB8FF',
};

export type PieceType = 'I' | 'O' | 'T' | 'S' | 'Z' | 'J' | 'L';

export const PIECE_TYPES: PieceType[] = ['I', 'O', 'T', 'S', 'Z', 'J', 'L'];

/** Clear lengths by mode */
export const CLEAR_LEN = {
  endless: 7,
  nightmare: 8,
  campaign: 7,
} as const;

export type ModeId = 'endless' | 'nightmare' | 'campaign';

/** Level → drop interval (ms). Soft-cap after 20. */
export function dropIntervalMs(level: number): number {
  const L = Math.max(1, Math.min(level, 20));
  return Math.round(800 * Math.pow(0.88, L - 1));
}

/** Endless / Nightmare color-count distribution by level band */
export function colorCountWeights(level: number, mode: ModeId): [number, number, number] {
  if (mode === 'nightmare') {
    if (level <= 6) return [15, 70, 15];
    return [0, 50, 50];
  }
  if (level <= 6) return [75, 25, 0];
  if (level <= 12) return [15, 70, 15];
  return [0, 50, 50];
}

export function levelFromLines(linesCleared: number): number {
  return Math.floor(linesCleared / 8) + 1;
}

export const SCORE = {
  softDrop: 1,
  hardDrop: 2,
  clearBase: 100,
  cascadeMult: 1.5,
  cellBonus: 12,
} as const;

export const LOCK_DELAY_MS = 500;
export const DAS_MS = 160;
export const ARR_MS = 40;
