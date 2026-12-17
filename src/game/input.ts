import { DAS_MS, ARR_MS } from './constants';
import type { Game } from './game';

export class InputController {
  private game: Game | null = null;
  private held = new Map<string, { das: number; arr: number; fired: boolean }>();

  attach(game: Game): void {
    this.game = game;
  }

  detach(): void {
    this.game = null;
    this.held.clear();
  }

  onKeyDown(e: KeyboardEvent): void {
    if (!this.game) return;
    const k = e.key;
    if (['ArrowLeft', 'ArrowRight', 'ArrowDown', 'ArrowUp', ' ', 'z', 'Z', 'x', 'X', 'c', 'C', 'p', 'P'].includes(k)) {
      e.preventDefault();
    }
    if (k === 'p' || k === 'P') return;
    if (k === 'ArrowLeft') this.startHold('left');
    else if (k === 'ArrowRight') this.startHold('right');
    else if (k === 'ArrowDown') this.game.setSoftDrop(true);
    else if (k === 'ArrowUp' || k === 'x' || k === 'X') this.game.rotate(1);
    else if (k === 'z' || k === 'Z') this.game.rotate(-1);
    else if (k === ' ') this.game.hardDrop();
  }

  onKeyUp(e: KeyboardEvent): void {
    if (!this.game) return;
    if (e.key === 'ArrowLeft') this.endHold('left');
    if (e.key === 'ArrowRight') this.endHold('right');
    if (e.key === 'ArrowDown') this.game.setSoftDrop(false);
  }

  press(action: string): void {
    if (!this.game) return;
    switch (action) {
      case 'left':
        this.startHold('left');
        break;
      case 'right':
        this.startHold('right');
        break;
      case 'soft':
        this.game.setSoftDrop(true);
        break;
      case 'hard':
        this.game.hardDrop();
        break;
      case 'rotL':
        this.game.rotate(-1);
        break;
      case 'rotR':
        this.game.rotate(1);
        break;
      case 'pause':
        this.game.pause();
        break;
    }
  }

  release(action: string): void {
    if (!this.game) return;
    if (action === 'left') this.endHold('left');
    if (action === 'right') this.endHold('right');
    if (action === 'soft') this.game.setSoftDrop(false);
  }

  private startHold(dir: 'left' | 'right'): void {
    if (this.held.has(dir)) return;
    this.game?.move(dir === 'left' ? -1 : 1);
    this.held.set(dir, { das: 0, arr: 0, fired: true });
  }

  private endHold(dir: string): void {
    this.held.delete(dir);
  }

  update(dt: number): void {
    if (!this.game) return;
    for (const [dir, st] of this.held) {
      st.das += dt;
      if (st.das < DAS_MS) continue;
      st.arr += dt;
      if (st.arr >= ARR_MS) {
        st.arr = 0;
        this.game.move(dir === 'left' ? -1 : 1);
      }
    }
  }
}
