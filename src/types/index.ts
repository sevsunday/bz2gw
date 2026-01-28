/**
 * TypeScript type definitions for BZ2 Session Viewer
 */

// Player types
export interface Player {
  name: string;
  rawId: string;
  steamId?: string;
  gogId?: string;
  platform: 'Steam' | 'GOG';
  profileUrl?: string;
  kills?: number;
  deaths?: number;
  score?: number;
  team?: 1 | 2;
  teamSlot?: number;
  isTeamLeader: boolean;
  isCommander: boolean;
  isHost: boolean;
  isHidden: boolean;
}

export interface EnrichedPlayer extends Player {
  avatar?: string;
  displayName?: string;
  onlineStatus?: number;
  countryCode?: string;
  accountAge?: number;
  ownsGame?: boolean;
}

// Mod types
export interface Mod {
  id: string;
  name?: string;
  workshopUrl?: string;
}

// NAT types
export interface NATInfo {
  id: number;
  name: string;
  canDirectConnect: boolean;
  isSymmetric: boolean;
}

// Session types
export interface Session {
  id: string;
  guid: string;
  name: string;
  version: string;
  state: 'PreGame' | 'InGame' | 'PostGame' | 'Unknown';
  stateDetail: string;
  gameType: 'DM' | 'STRAT' | 'ALL';
  gameTypeName: string;
  gameMode: string;
  gameModeName: string;
  isTeamGame: boolean;
  gameBalance: 'VSR' | null;
  mapFile: string;
  mapName?: string;
  mapDescription?: string;
  mapImageUrl?: string;
  teamNames?: {
    team1?: string;
    team2?: string;
  };
  vsrPools?: number;
  vsrLoose?: number;
  vsrAuthor?: string;
  vsrMapSize?: number;
  vsrBaseToBase?: number;
  players: Player[];
  playerCount: number;
  maxPlayers: number;
  commanders: string[];
  hiddenPlayers: string[];
  mods: Mod[];
  primaryMod: string;
  isStock: boolean;
  hasPassword: boolean;
  isLocked: boolean;
  motd?: string;
  nat: NATInfo;
  steamJoinUrl?: string;
  tps: number;
  maxPing: number;
  gameTimeMinutes: number;
  timeLimitMinutes?: number;
  killLimit?: number;
  respawn: 'One' | 'Race' | 'Any';
  vehicleOnly: boolean;
}

export interface EnrichedSession extends Omit<Session, 'players'> {
  players: EnrichedPlayer[];
}

// API Response types
export interface SessionsAPIResponse {
  sessions: EnrichedSession[];
  timestamp: string;
  stats: {
    totalSessions: number;
    totalPlayers: number;
    inGame: number;
    inLobby: number;
  };
  cached: boolean;
  cacheAge?: number;
}

export interface APIError {
  error: string;
  code: 'FETCH_FAILED' | 'RATE_LIMITED' | 'INVALID_REQUEST';
  details?: string;
}
