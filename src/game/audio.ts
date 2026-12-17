let ctx: AudioContext | null = null;
let muted = false;

function ac(): AudioContext {
  if (!ctx) ctx = new AudioContext();
  return ctx;
}

export function setMuted(m: boolean): void {
  muted = m;
}

export function unlockAudio(): void {
  try {
    const c = ac();
    if (c.state === 'suspended') void c.resume();
  } catch {
    /* ignore */
  }
}

function tone(
  freq: number,
  dur: number,
  type: OscillatorType = 'sine',
  gain = 0.08,
  when = 0,
): void {
  if (muted) return;
  try {
    const c = ac();
    const t0 = c.currentTime + when;
    const o = c.createOscillator();
    const g = c.createGain();
    o.type = type;
    o.frequency.value = freq;
    g.gain.setValueAtTime(gain, t0);
    g.gain.exponentialRampToValueAtTime(0.001, t0 + dur);
    o.connect(g);
    g.connect(c.destination);
    o.start(t0);
    o.stop(t0 + dur + 0.02);
  } catch {
    /* ignore */
  }
}

export const sfx = {
  move: () => tone(220, 0.03, 'square', 0.03),
  rotate: () => tone(330, 0.04, 'triangle', 0.05),
  lock: () => tone(140, 0.06, 'sine', 0.06),
  hardDrop: () => {
    tone(180, 0.05, 'square', 0.05);
    tone(90, 0.08, 'sine', 0.06, 0.03);
  },
  clear: (cascade: number) => {
    const base = 440 + cascade * 80;
    tone(base, 0.1, 'triangle', 0.09);
    tone(base * 1.25, 0.12, 'sine', 0.06, 0.04);
  },
  win: () => {
    [523, 659, 784, 1046].forEach((f, i) => tone(f, 0.15, 'triangle', 0.07, i * 0.08));
  },
  lose: () => {
    tone(200, 0.2, 'sawtooth', 0.05);
    tone(120, 0.3, 'sine', 0.06, 0.1);
  },
  tap: () => tone(480, 0.025, 'square', 0.03),
};
