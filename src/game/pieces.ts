import {
  COLORS,
  COLOR_HEX,
  type ColorId,
  type PieceType,
  PIECE_TYPES,
  colorCountWeights,
  type ModeId,
} from './constants';

/** 4 rotation states, each a list of [r,c] offsets in a 4x4 local box */
export const SHAPES: Record<PieceType, number[][][]> = {
  I: [
    [[1, 0], [1, 1], [1, 2], [1, 3]],
    [[0, 2], [1, 2], [2, 2], [3, 2]],
    [[2, 0], [2, 1], [2, 2], [2, 3]],
    [[0, 1], [1, 1], [2, 1], [3, 1]],
  ],
  O: [
    [[0, 1], [0, 2], [1, 1], [1, 2]],
    [[0, 1], [0, 2], [1, 1], [1, 2]],
    [[0, 1], [0, 2], [1, 1], [1, 2]],
    [[0, 1], [0, 2], [1, 1], [1, 2]],
  ],
  T: [
    [[0, 1], [1, 0], [1, 1], [1, 2]],
    [[0, 1], [1, 1], [1, 2], [2, 1]],
    [[1, 0], [1, 1], [1, 2], [2, 1]],
    [[0, 1], [1, 0], [1, 1], [2, 1]],
  ],
  S: [
    [[0, 1], [0, 2], [1, 0], [1, 1]],
    [[0, 1], [1, 1], [1, 2], [2, 2]],
    [[1, 1], [1, 2], [2, 0], [2, 1]],
    [[0, 0], [1, 0], [1, 1], [2, 1]],
  ],
  Z: [
    [[0, 0], [0, 1], [1, 1], [1, 2]],
    [[0, 2], [1, 1], [1, 2], [2, 1]],
    [[1, 0], [1, 1], [2, 1], [2, 2]],
    [[0, 1], [1, 0], [1, 1], [2, 0]],
  ],
  J: [
    [[0, 0], [1, 0], [1, 1], [1, 2]],
    [[0, 1], [0, 2], [1, 1], [2, 1]],
    [[1, 0], [1, 1], [1, 2], [2, 2]],
    [[0, 1], [1, 1], [2, 0], [2, 1]],
  ],
  L: [
    [[0, 2], [1, 0], [1, 1], [1, 2]],
    [[0, 1], [1, 1], [2, 1], [2, 2]],
    [[1, 0], [1, 1], [1, 2], [2, 0]],
    [[0, 0], [0, 1], [1, 1], [2, 1]],
  ],
};

export const KICKS_JLSTZ: Record<string, [number, number][]> = {
  '0>1': [[0, 0], [-1, 0], [-1, 1], [0, -2], [-1, -2]],
  '1>0': [[0, 0], [1, 0], [1, -1], [0, 2], [1, 2]],
  '1>2': [[0, 0], [1, 0], [1, -1], [0, 2], [1, 2]],
  '2>1': [[0, 0], [-1, 0], [-1, 1], [0, -2], [-1, -2]],
  '2>3': [[0, 0], [1, 0], [1, 1], [0, -2], [1, -2]],
  '3>2': [[0, 0], [-1, 0], [-1, -1], [0, 2], [-1, 2]],
  '3>0': [[0, 0], [-1, 0], [-1, -1], [0, 2], [-1, 2]],
  '0>3': [[0, 0], [1, 0], [1, 1], [0, -2], [1, -2]],
};

export const KICKS_I: Record<string, [number, number][]> = {
  '0>1': [[0, 0], [-2, 0], [1, 0], [-2, -1], [1, 2]],
  '1>0': [[0, 0], [2, 0], [-1, 0], [2, 1], [-1, -2]],
  '1>2': [[0, 0], [-1, 0], [2, 0], [-1, 2], [2, -1]],
  '2>1': [[0, 0], [1, 0], [-2, 0], [1, -2], [-2, 1]],
  '2>3': [[0, 0], [2, 0], [-1, 0], [2, 1], [-1, -2]],
  '3>2': [[0, 0], [-2, 0], [1, 0], [-2, -1], [1, 2]],
  '3>0': [[0, 0], [1, 0], [-2, 0], [1, -2], [-2, 1]],
  '0>3': [[0, 0], [-1, 0], [2, 0], [-1, 2], [2, -1]],
};

export interface ActivePiece {
  type: PieceType;
  rot: number;
  row: number;
  col: number;
  colors: ColorId[];
}

export function cellPositions(p: ActivePiece): { r: number; c: number; color: ColorId }[] {
  const shape = SHAPES[p.type][p.rot];
  return shape.map(([dr, dc], i) => ({
    r: p.row + dr,
    c: p.col + dc,
    color: p.colors[i],
  }));
}

function pickWeighted(weights: [number, number, number], rng: () => number): 1 | 2 | 3 {
  const total = weights[0] + weights[1] + weights[2];
  let roll = rng() * total;
  if (roll < weights[0]) return 1;
  roll -= weights[0];
  if (roll < weights[1]) return 2;
  return 3;
}

function pickColors(count: 1 | 2 | 3, rng: () => number): ColorId[] {
  const pool = [...COLORS];
  for (let i = pool.length - 1; i > 0; i--) {
    const j = Math.floor(rng() * (i + 1));
    [pool[i], pool[j]] = [pool[j], pool[i]];
  }
  return pool.slice(0, count);
}

function paintCells(count: 1 | 2 | 3, palette: ColorId[], rng: () => number): ColorId[] {
  if (count === 1) return [palette[0], palette[0], palette[0], palette[0]];
  if (count === 2) {
    const threeOne = rng() < 0.35;
    if (threeOne) {
      const major = rng() < 0.5 ? 0 : 1;
      return [0, 1, 2, 3].map((i) => (i === 3 ? palette[1 - major] : palette[major]));
    }
    return [palette[0], palette[0], palette[1], palette[1]];
  }
  const order = [0, 1, 2, 3];
  for (let i = order.length - 1; i > 0; i--) {
    const j = Math.floor(rng() * (i + 1));
    [order[i], order[j]] = [order[j], order[i]];
  }
  const out: ColorId[] = [palette[0], palette[0], palette[0], palette[0]];
  out[order[0]] = palette[0];
  out[order[1]] = palette[0];
  out[order[2]] = palette[1];
  out[order[3]] = palette[2];
  return out;
}

export function createPiece(
  type: PieceType,
  level: number,
  mode: ModeId,
  rng: () => number = Math.random,
  forcedColors?: ColorId[],
): ActivePiece {
  const count = forcedColors
    ? (Math.min(3, Math.max(1, new Set(forcedColors).size)) as 1 | 2 | 3)
    : pickWeighted(colorCountWeights(level, mode), rng);
  const palette = forcedColors?.length
    ? ([...new Set(forcedColors)] as ColorId[])
    : pickColors(count, rng);
  const colors = forcedColors?.length === 4 ? forcedColors : paintCells(count, palette, rng);

  return {
    type,
    rot: 0,
    row: 0,
    col: type === 'O' ? 4 : 3,
    colors,
  };
}

export function randomType(rng: () => number = Math.random): PieceType {
  return PIECE_TYPES[Math.floor(rng() * PIECE_TYPES.length)];
}

export { COLOR_HEX };
