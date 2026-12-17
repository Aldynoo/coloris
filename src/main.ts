import './style.css';
import { Game, type GameEvent } from './game/game';
import { InputController } from './game/input';
import { Renderer, drawMiniPiece } from './game/render';
import { ParticleSystem } from './game/particles';
import { sfx, setMuted, unlockAudio } from './game/audio';
import { loadSave, updateSave, type SaveData } from './game/storage';
import type { CampaignLevel } from './campaign/types';
import campaignData from './data/campaign-levels.json';

const levels = (campaignData as { levels: CampaignLevel[] }).levels;

type Screen = 'home' | 'play' | 'campaign' | 'howto';

const app = document.querySelector<HTMLDivElement>('#app')!;

let save: SaveData = loadSave();
setMuted(save.settings.mute);

let screen: Screen = 'home';
let game: Game | null = null;
let campaignLevel: CampaignLevel | null = null;
let raf = 0;
let lastTs = 0;
let overlayKind: 'none' | 'pause' | 'win' | 'lose' = 'none';

const input = new InputController();
const particles = new ParticleSystem();

let renderer: Renderer | null = null;
let canvas: HTMLCanvasElement | null = null;
let nextCanvas: HTMLCanvasElement | null = null;

function el<K extends keyof HTMLElementTagNameMap>(
  tag: K,
  cls?: string,
  html?: string,
): HTMLElementTagNameMap[K] {
  const n = document.createElement(tag);
  if (cls) n.className = cls;
  if (html != null) n.innerHTML = html;
  return n;
}

function renderApp(): void {
  cancelAnimationFrame(raf);
  input.detach();
  game = null;
  overlayKind = 'none';

  app.innerHTML = '';
  app.appendChild(el('div', 'atmosphere'));

  if (screen === 'home') mountHome();
  else if (screen === 'campaign') mountCampaign();
  else if (screen === 'howto') mountHowTo();
}

function mountHome(): void {
  const s = el('div', 'screen home');
  s.innerHTML = `
    <div class="brand-block">
      <h1 class="brand">Coloris</h1>
      <p class="tagline">Drop. Match colors on the long diagonals. Chase the cascade.</p>
    </div>
    <ul class="mode-list">
      <li><button class="mode-btn" data-mode="endless"><span class="label">Limitless</span><span class="desc">Endless · clear 7 · speed ramp</span></button></li>
      <li><button class="mode-btn nightmare" data-mode="nightmare"><span class="label">Nightmare</span><span class="desc">Clear 8 · band-2 chaos from the start</span></button></li>
      <li><button class="mode-btn campaign" data-mode="campaign"><span class="label">Campaign</span><span class="desc">200 levels · trivial → brutal</span></button></li>
    </ul>
    <div class="home-foot">
      <button class="ghost" id="howto-btn" style="padding:10px 14px;border-radius:12px;font-size:0.85rem">How to play</button>
      <div>Best ${Math.max(save.highEndless, save.highNightmare).toLocaleString()}</div>
      <button class="icon-btn" id="mute-btn" title="Mute">${save.settings.mute ? '🔇' : '🔊'}</button>
    </div>
  `;
  app.appendChild(s);

  s.querySelectorAll<HTMLButtonElement>('[data-mode]').forEach((btn) => {
    btn.addEventListener('click', () => {
      unlockAudio();
      sfx.tap();
      const mode = btn.dataset.mode!;
      if (mode === 'campaign') {
        screen = 'campaign';
        renderApp();
      } else {
        campaignLevel = null;
        startGame(mode as 'endless' | 'nightmare');
      }
    });
  });
  s.querySelector('#howto-btn')!.addEventListener('click', () => {
    sfx.tap();
    screen = 'howto';
    renderApp();
  });
  s.querySelector('#mute-btn')!.addEventListener('click', () => {
    save = updateSave({ settings: { mute: !save.settings.mute } });
    setMuted(save.settings.mute);
    renderApp();
  });
}

function mountHowTo(): void {
  const s = el('div', 'screen');
  s.innerHTML = `
    <div class="campaign-head">
      <button class="icon-btn" id="back">←</button>
      <h1>How to play</h1>
    </div>
    <div class="how-to">
      <p><strong>Coloris</strong> plays like Tetris — rotate, shift, soft &amp; hard drop — but you clear by stacking <em>the same color</em> in a straight line of <strong>7</strong> (or <strong>8</strong> in Nightmare).</p>
      <h2>Clears</h2>
      <p>Vertical and both diagonals count. Horizontals do <em>not</em>. Cleared cells vanish, then <strong>column gravity</strong> drops everything straight down. New lines can chain into cascades.</p>
      <h2>Controls</h2>
      <p>Touch pads below the board, or keyboard: ←→ move, ↑/X rotate, Z counter-rotate, ↓ soft drop, Space hard drop, P pause.</p>
      <h2>Ghost</h2>
      <p>The translucent outline shows where the piece will land.</p>
    </div>
  `;
  app.appendChild(s);
  s.querySelector('#back')!.addEventListener('click', () => {
    screen = 'home';
    renderApp();
  });
}

function mountCampaign(): void {
  const s = el('div', 'screen campaign');
  const head = el('div', 'campaign-head');
  head.innerHTML = `<button class="icon-btn" id="back">←</button><h1>Campaign</h1>`;
  const grid = el('div', 'level-grid');
  for (const lv of levels) {
    const locked = lv.id > save.campaignUnlocked;
    const stars = save.campaignStars[lv.id] ?? 0;
    const btn = el('button', 'level-cell') as HTMLButtonElement;
    btn.disabled = locked;
    btn.innerHTML = `${lv.id}<div class="stars">${'★'.repeat(stars)}${'☆'.repeat(3 - stars)}</div>`;
    btn.title = lv.title;
    if (!locked) {
      btn.addEventListener('click', () => {
        unlockAudio();
        sfx.tap();
        campaignLevel = lv;
        startGame('campaign', lv);
      });
    }
    grid.appendChild(btn);
  }
  s.append(head, grid);
  app.appendChild(s);
  head.querySelector('#back')!.addEventListener('click', () => {
    screen = 'home';
    renderApp();
  });
}

function startGame(mode: 'endless' | 'nightmare' | 'campaign', lv?: CampaignLevel): void {
  screen = 'play';
  campaignLevel = lv ?? null;

  app.innerHTML = '';
  app.appendChild(el('div', 'atmosphere'));

  const s = el('div', 'screen play');
  s.innerHTML = `
    <div class="hud">
      <div class="hud-left">
        <span class="hud-label">Score</span>
        <span class="hud-value" id="score">0</span>
      </div>
      <div class="hud-center">
        <button class="icon-btn" id="pause-btn" title="Pause">Ⅱ</button>
        <button class="icon-btn" id="home-btn" title="Menu">⌂</button>
      </div>
      <div class="hud-right">
        <span class="hud-label" id="level-label">Level</span>
        <span class="hud-value" id="level">1</span>
      </div>
    </div>
    <div class="play-stage">
      <div class="board-wrap"><canvas id="game-canvas"></canvas><div id="overlay-host"></div></div>
      <div class="side-rail">
        <div class="next-box">
          <div class="hud-label">Next</div>
          <canvas id="next-canvas" width="112" height="280"></canvas>
        </div>
        <div class="objective-chip" id="objective"></div>
      </div>
    </div>
    <div class="controls">
      <button class="ctrl" data-act="rotL">↺</button>
      <button class="ctrl" data-act="left">←</button>
      <button class="ctrl" data-act="right">→</button>
      <button class="ctrl" data-act="rotR">↻</button>
      <button class="ctrl wide" data-act="soft">↓</button>
      <button class="ctrl wide" data-act="hard">⬇</button>
    </div>
  `;
  app.appendChild(s);

  canvas = s.querySelector('#game-canvas');
  nextCanvas = s.querySelector('#next-canvas');
  renderer = new Renderer(canvas!);

  const resize = () => {
    const wrap = s.querySelector('.board-wrap') as HTMLElement;
    renderer!.resize(wrap.clientWidth, wrap.clientHeight);
  };
  resize();
  window.addEventListener('resize', resize);

  game = new Game({
    mode,
    clearLen: lv?.clearLen,
    startLevel: lv?.startLevel ?? (mode === 'nightmare' ? 7 : 1),
    pieceQueue: lv?.pieceQueue,
    initialBoard: lv?.board ?? undefined,
    objective: lv?.objective,
    seed: lv ? 1000 + lv.id : undefined,
    onEvent: handleEvent,
  });
  input.attach(game);

  const objEl = s.querySelector('#objective')!;
  if (lv) objEl.textContent = objectiveText(lv);
  else objEl.textContent = mode === 'nightmare' ? 'Clear 8' : 'Limitless';

  s.querySelector('#pause-btn')!.addEventListener('click', () => {
    if (!game) return;
    if (overlayKind === 'none' && game.state.status === 'playing') {
      game.pause();
      showOverlay('pause');
    } else if (overlayKind === 'pause') {
      hideOverlay();
      game.pause();
    }
  });
  s.querySelector('#home-btn')!.addEventListener('click', () => {
    screen = mode === 'campaign' ? 'campaign' : 'home';
    renderApp();
  });

  s.querySelectorAll<HTMLButtonElement>('.ctrl').forEach((btn) => {
    const act = btn.dataset.act!;
    const down = (e: Event) => {
      e.preventDefault();
      unlockAudio();
      input.press(act);
    };
    const up = (e: Event) => {
      e.preventDefault();
      input.release(act);
    };
    btn.addEventListener('pointerdown', down);
    btn.addEventListener('pointerup', up);
    btn.addEventListener('pointerleave', up);
    btn.addEventListener('pointercancel', up);
  });

  lastTs = performance.now();
  raf = requestAnimationFrame(loop);
}

function objectiveText(lv: CampaignLevel): string {
  const o = lv.objective;
  switch (o.type) {
    case 'clear_lines':
      return `Clear ${o.count} lines`;
    case 'survive_drops':
      return `Survive ${o.count} drops`;
    case 'score':
      return `Score ${o.target}`;
    case 'clear_cells':
      return `Clear ${o.count} cells`;
    case 'clear_color':
      return `Clear ${o.count} ${o.color}`;
  }
}

function handleEvent(e: GameEvent): void {
  if (!renderer || !game) return;
  switch (e.type) {
    case 'move':
      sfx.move();
      break;
    case 'rotate':
      sfx.rotate();
      break;
    case 'lock':
      sfx.lock();
      break;
    case 'hardDrop':
      sfx.hardDrop();
      renderer.triggerShake(5);
      break;
    case 'clear':
      sfx.clear(e.cascade);
      renderer.flashCells(e.cells);
      renderer.triggerShake(4 + e.cascade * 2);
      for (const c of e.cells) {
        const p = renderer.cellCenter(c.r, c.c);
        particles.burst(p.x, p.y, c.color, 6);
      }
      break;
    case 'gameOver':
      sfx.lose();
      persistScores();
      showOverlay('lose');
      break;
    case 'win':
      sfx.win();
      persistCampaignWin();
      showOverlay('win');
      break;
  }
}

function persistScores(): void {
  if (!game) return;
  if (game.mode === 'endless' && game.state.score > save.highEndless) {
    save = updateSave({ highEndless: game.state.score });
  }
  if (game.mode === 'nightmare' && game.state.score > save.highNightmare) {
    save = updateSave({ highNightmare: game.state.score });
  }
}

function persistCampaignWin(): void {
  if (!game || !campaignLevel) return;
  const id = campaignLevel.id;
  let stars = 1;
  if (game.state.score >= campaignLevel.stars.score2) stars = 2;
  if (game.state.score >= campaignLevel.stars.score3) stars = 3;
  const prev = save.campaignStars[id] ?? 0;
  const campaignStars = { ...save.campaignStars, [id]: Math.max(prev, stars) };
  const campaignUnlocked = Math.max(save.campaignUnlocked, Math.min(200, id + 1));
  save = updateSave({ campaignStars, campaignUnlocked });
}

function showOverlay(kind: 'pause' | 'win' | 'lose'): void {
  overlayKind = kind;
  const host = document.querySelector('#overlay-host');
  if (!host || !game) return;
  const title = kind === 'pause' ? 'Paused' : kind === 'win' ? 'Cleared!' : 'Topped out';
  const score = game.state.score.toLocaleString();
  host.innerHTML = `
    <div class="overlay">
      <div class="overlay-card">
        <h2>${title}</h2>
        <p>Score ${score}${campaignLevel ? ` · ${campaignLevel.title}` : ''}</p>
        <div class="btn-row">
          ${
            kind === 'pause'
              ? `<button class="primary" id="ov-resume">Resume</button>`
              : `<button class="primary" id="ov-retry">Again</button>`
          }
          <button class="ghost" id="ov-menu">${campaignLevel ? 'Levels' : 'Menu'}</button>
          ${
            kind === 'win' && campaignLevel && campaignLevel.id < 200
              ? `<button class="ghost" id="ov-next">Next level</button>`
              : ''
          }
        </div>
      </div>
    </div>
  `;
  host.querySelector('#ov-resume')?.addEventListener('click', () => {
    hideOverlay();
    game?.pause();
  });
  host.querySelector('#ov-retry')?.addEventListener('click', () => {
    if (campaignLevel) startGame('campaign', campaignLevel);
    else startGame(game!.mode as 'endless' | 'nightmare');
  });
  host.querySelector('#ov-menu')?.addEventListener('click', () => {
    screen = campaignLevel ? 'campaign' : 'home';
    renderApp();
  });
  host.querySelector('#ov-next')?.addEventListener('click', () => {
    const next = levels.find((l) => l.id === campaignLevel!.id + 1);
    if (next) {
      campaignLevel = next;
      startGame('campaign', next);
    }
  });
}

function hideOverlay(): void {
  overlayKind = 'none';
  const host = document.querySelector('#overlay-host');
  if (host) host.innerHTML = '';
}

function loop(ts: number): void {
  const dt = Math.min(50, ts - lastTs);
  lastTs = ts;

  if (game && renderer && canvas) {
    input.update(dt);
    if (overlayKind === 'none') game.tick(dt);
    particles.update(dt);
    renderer.draw(game, particles, dt);
    drawHud();
    drawNext();
  }

  raf = requestAnimationFrame(loop);
}

function drawHud(): void {
  if (!game) return;
  const score = document.querySelector('#score');
  const level = document.querySelector('#level');
  const levelLabel = document.querySelector('#level-label');
  if (score) score.textContent = game.state.score.toLocaleString();
  if (level) {
    if (campaignLevel) {
      level.textContent = String(campaignLevel.id);
      if (levelLabel) levelLabel.textContent = 'Stage';
    } else {
      level.textContent = String(game.state.level);
      if (levelLabel) levelLabel.textContent = 'Level';
    }
  }
  const obj = document.querySelector('#objective');
  if (obj && campaignLevel) {
    const o = campaignLevel.objective;
    let prog = game.state.objectiveProgress;
    let target = 0;
    if (o.type === 'clear_lines') target = o.count;
    else if (o.type === 'survive_drops') {
      prog = game.state.drops;
      target = o.count;
    } else if (o.type === 'score') {
      prog = game.state.score;
      target = o.target;
    } else if (o.type === 'clear_cells') {
      prog = game.state.cellsCleared;
      target = o.count;
    } else if (o.type === 'clear_color') {
      prog = game.state.colorCleared[o.color] ?? 0;
      target = o.count;
    }
    obj.textContent = `${objectiveText(campaignLevel)} · ${Math.min(prog, target)}/${target}`;
  }
}

function drawNext(): void {
  if (!game || !nextCanvas) return;
  const ctx = nextCanvas.getContext('2d')!;
  const dpr = Math.min(devicePixelRatio || 1, 2);
  const w = 56;
  const h = 140;
  nextCanvas.width = w * dpr;
  nextCanvas.height = h * dpr;
  nextCanvas.style.width = `${w}px`;
  nextCanvas.style.height = `${h}px`;
  ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
  ctx.clearRect(0, 0, w, h);
  game.state.next.slice(0, 3).forEach((p, i) => {
    drawMiniPiece(ctx, p, w / 2, 22 + i * 46, 10);
  });
}

window.addEventListener('keydown', (e) => {
  unlockAudio();
  if (e.key === 'p' || e.key === 'P') {
    e.preventDefault();
    if (!game) return;
    if (overlayKind === 'none' && game.state.status === 'playing') {
      game.pause();
      showOverlay('pause');
    } else if (overlayKind === 'pause') {
      hideOverlay();
      game.pause();
    }
    return;
  }
  input.onKeyDown(e);
});
window.addEventListener('keyup', (e) => input.onKeyUp(e));

renderApp();
