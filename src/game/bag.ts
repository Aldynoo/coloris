import { PIECE_TYPES, type PieceType } from './constants';

/** 7-bag randomizer */
export class Bag {
  private bag: PieceType[] = [];
  private rng: () => number;

  constructor(rng: () => number = Math.random) {
    this.rng = rng;
  }

  next(): PieceType {
    if (this.bag.length === 0) this.refill();
    return this.bag.pop()!;
  }

  peek(n = 1): PieceType[] {
    while (this.bag.length < n) this.refillFront();
    return this.bag.slice(-n).reverse();
  }

  preload(queue: PieceType[]): void {
    this.bag = [...queue].reverse();
  }

  private refill(): void {
    const next = [...PIECE_TYPES];
    for (let i = next.length - 1; i > 0; i--) {
      const j = Math.floor(this.rng() * (i + 1));
      [next[i], next[j]] = [next[j], next[i]];
    }
    this.bag = next;
  }

  private refillFront(): void {
    const next = [...PIECE_TYPES];
    for (let i = next.length - 1; i > 0; i--) {
      const j = Math.floor(this.rng() * (i + 1));
      [next[i], next[j]] = [next[j], next[i]];
    }
    this.bag = [...next, ...this.bag];
  }
}
