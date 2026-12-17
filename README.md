# Coloris

Phone-first Tetris-like color puzzle. Clear **same-color** vertical or diagonal lines (not horizontal). Cascades use column gravity.

## Run locally

```bash
npm install
npm run dev
```

Open http://127.0.0.1:5173/

```bash
npm run build    # production build
npm run gen:levels   # regenerate 200 campaign levels
```

## Modes

- **Limitless** — endless, clear length 7, color-count bands by level
- **Nightmare** — clear length 8, starts at band 2
- **Campaign** — 200 generated levels with objectives

## Controls

Touch pads under the board, or keyboard:

| Key | Action |
|-----|--------|
| ← → | Move |
| ↑ / X | Rotate |
| Z | Counter-rotate |
| ↓ | Soft drop |
| Space | Hard drop |
| P | Pause |

## Clear rules

Same color contiguous runs of length ≥ 7 (or 8 in Nightmare) along vertical or either diagonal. Horizontals do not clear. After clears, **column gravity** drops cells straight down; new lines can cascade.
