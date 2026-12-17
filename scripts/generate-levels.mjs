/**
 * Generates 200 campaign level definitions into src/data/campaign-levels.json
 */
import { writeFileSync, mkdirSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const __dirname = dirname(fileURLToPath(import.meta.url));
const OUT = join(__dirname, '../src/data/campaign-levels.json');

const COLORS = ['teal', 'coral', 'amber', 'mint', 'sky'];
const PIECES = ['I', 'O', 'T', 'S', 'Z', 'J', 'L'];

function mulberry32(a) {
  return () => {
    let t = (a += 0x6d2b79f5);
    t = Math.imul(t ^ (t >>> 15), t | 1);
    t ^= t + Math.imul(t ^ (t >>> 7), t | 61);
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}

function pick(rng, arr) {
  return arr[Math.floor(rng() * arr.length)];
}

function emptyBoard() {
  return Array.from({ length: 20 }, () => Array(10).fill(null));
}

function sprinkleBoard(rng, density, colorPool, pattern = 'random') {
  const board = emptyBoard();
  const startRow = 12 - Math.floor(density * 4);
  for (let r = Math.max(8, startRow); r < 20; r++) {
    for (let c = 0; c < 10; c++) {
      if (rng() > density) continue;
      let color;
      if (pattern === 'columns') color = colorPool[c % colorPool.length];
      else if (pattern === 'diagonal') color = colorPool[(r + c) % colorPool.length];
      else if (pattern === 'bands') color = colorPool[Math.floor((r - startRow) / 2) % colorPool.length];
      else color = pick(rng, colorPool);
      board[r][c] = color;
    }
  }
  for (let i = 0; i < 8; i++) {
    const r = 12 + Math.floor(rng() * 8);
    const c = Math.floor(rng() * 10);
    board[r][c] = null;
  }
  return board;
}

function objectiveForTier(tier, rng, id) {
  if (tier <= 1) {
    const kinds = ['clear_lines', 'clear_cells', 'score'];
    const k = kinds[id % 3];
    if (k === 'clear_lines') return { type: 'clear_lines', count: 2 + (id % 3) };
    if (k === 'clear_cells') return { type: 'clear_cells', count: 14 + (id % 4) * 7 };
    return { type: 'score', target: 400 + id * 40 };
  }
  if (tier <= 3) {
    const kinds = ['clear_lines', 'survive_drops', 'score', 'clear_cells'];
    const k = pick(rng, kinds);
    if (k === 'clear_lines') return { type: 'clear_lines', count: 4 + (tier % 3) };
    if (k === 'survive_drops') return { type: 'survive_drops', count: 12 + tier * 2 };
    if (k === 'clear_cells') return { type: 'clear_cells', count: 28 + tier * 7 };
    return { type: 'score', target: 1200 + tier * 400 + id * 10 };
  }
  if (tier <= 6) {
    const kinds = ['clear_lines', 'survive_drops', 'clear_color', 'score'];
    const k = pick(rng, kinds);
    if (k === 'clear_lines') return { type: 'clear_lines', count: 6 + Math.floor(tier / 2) };
    if (k === 'survive_drops') return { type: 'survive_drops', count: 18 + tier * 3 };
    if (k === 'clear_color') return { type: 'clear_color', color: pick(rng, COLORS), count: 21 + tier * 4 };
    return { type: 'score', target: 2500 + tier * 600 };
  }
  const kinds = ['clear_lines', 'survive_drops', 'score', 'clear_cells'];
  const k = pick(rng, kinds);
  if (k === 'clear_lines') return { type: 'clear_lines', count: 10 + (id % 5) };
  if (k === 'survive_drops') return { type: 'survive_drops', count: 30 + (id % 20) };
  if (k === 'clear_cells') return { type: 'clear_cells', count: 70 + (id % 30) };
  return { type: 'score', target: 6000 + id * 25 };
}

function buildQueue(rng, len) {
  const q = [];
  for (let i = 0; i < len; i++) q.push(pick(rng, PIECES));
  return q;
}

function titleFor(id, objective) {
  const verbs = {
    clear_lines: ['Streak', 'Cascade', 'Ribbon', 'Needle'],
    survive_drops: ['Endurance', 'Hold Fast', 'Pressure', 'Storm'],
    score: ['High Tide', 'Spark', 'Bloom', 'Charge'],
    clear_cells: ['Sweep', 'Purge', 'Wash', 'Erase'],
    clear_color: ['Hue Hunt', 'Tint', 'Focus', 'Monochrome'],
  };
  const list = verbs[objective.type] || ['Challenge'];
  return `${list[id % list.length]} ${id}`;
}

const levels = [];
for (let id = 1; id <= 200; id++) {
  const tier = Math.floor((id - 1) / 20);
  const rng = mulberry32(0xc01071 ^ (id * 9973));
  const colorCount = Math.min(5, 2 + Math.floor(tier / 2));
  const colorPool = COLORS.slice(0, colorCount);
  const patterns = ['random', 'columns', 'diagonal', 'bands'];
  const pattern = patterns[Math.min(patterns.length - 1, Math.floor(tier / 3))];
  const density = 0.15 + tier * 0.055 + (id % 5) * 0.01;
  const objective = objectiveForTier(tier, rng, id);
  const hasBoard = id > 3 && (tier >= 1 || rng() < 0.5);
  const clearLen = tier >= 8 ? 8 : 7;
  const startLevel = 1 + Math.min(12, Math.floor(tier * 1.4));
  const queueLen =
    objective.type === 'survive_drops'
      ? objective.count + 2
      : 20 + tier * 4 + (id % 7);

  levels.push({
    id,
    title: titleFor(id, objective),
    tier,
    clearLen,
    startLevel,
    objective,
    pieceQueue: buildQueue(rng, queueLen),
    board: hasBoard ? sprinkleBoard(rng, Math.min(0.72, density), colorPool, pattern) : null,
    colorPool,
    stars: {
      complete: true,
      score2: 800 + id * 35 + tier * 200,
      score3: 1600 + id * 70 + tier * 450,
    },
    hint:
      tier === 0
        ? 'Match 7 of one color vertically or diagonally.'
        : tier < 4
          ? 'Cascades pay off — set up chains.'
          : tier < 7
            ? 'Boards are stacked against you. Dig carefully.'
            : 'Nightmare clears (8). Every cell counts.',
  });
}

mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, JSON.stringify({ version: 1, levels }, null, 0));
console.log(`Wrote ${levels.length} levels → ${OUT}`);
