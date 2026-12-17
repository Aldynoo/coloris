import type { ColorId, PieceType } from '../game/constants';
import type { CampaignObjective } from '../game/game';

export interface CampaignLevel {
  id: number;
  title: string;
  tier: number;
  clearLen: number;
  startLevel: number;
  objective: CampaignObjective;
  pieceQueue: PieceType[];
  board: (ColorId | null)[][] | null;
  colorPool: ColorId[];
  stars: { complete: boolean; score2: number; score3: number };
  hint: string;
}

export interface CampaignFile {
  version: number;
  levels: CampaignLevel[];
}
