const KEY = 'coloris.v1';

export interface SaveData {
  highEndless: number;
  highNightmare: number;
  campaignUnlocked: number;
  campaignStars: Record<number, number>;
  settings: { mute: boolean };
}

const DEFAULT: SaveData = {
  highEndless: 0,
  highNightmare: 0,
  campaignUnlocked: 1,
  campaignStars: {},
  settings: { mute: false },
};

export function loadSave(): SaveData {
  try {
    const raw = localStorage.getItem(KEY);
    if (!raw) return structuredClone(DEFAULT);
    return { ...structuredClone(DEFAULT), ...JSON.parse(raw) };
  } catch {
    return structuredClone(DEFAULT);
  }
}

export function writeSave(data: SaveData): void {
  localStorage.setItem(KEY, JSON.stringify(data));
}

export function updateSave(patch: Partial<SaveData>): SaveData {
  const cur = loadSave();
  const next = { ...cur, ...patch, settings: { ...cur.settings, ...(patch.settings ?? {}) } };
  writeSave(next);
  return next;
}
