import { NextResponse } from 'next/server';
import { cache, DEFAULT_TTLS } from '@/lib/cache';
import { getSteamPlayerSummaries } from '@/lib/steam';
import { getGOGPlayerSummaries } from '@/lib/gog';
import type { SessionsAPIResponse, EnrichedSession } from '@/types';

// Import bz2api.js (CommonJS module)
// eslint-disable-next-line @typescript-eslint/no-require-imports
const BZ2API = require('@/lib/bz2api.js');

// Type for the raw BZ2API result
interface BZ2APIResult {
  sessions: EnrichedSession[];
  timestamp: string;
  dataCache: {
    players: Record<string, { steamId?: string; gogId?: string }>;
  };
}

export async function GET(request: Request) {
  const { searchParams } = new URL(request.url);
  const enrichPlayers = searchParams.get('enrichPlayers') !== 'false';
  const enrichMaps = searchParams.get('enrichMaps') !== 'false';
  const enrichVsr = searchParams.get('enrichVsr') !== 'false';

  try {
    // Check cache
    const cacheKey = `sessions:${enrichMaps}:${enrichVsr}`;
    let result = cache.get<BZ2APIResult>(cacheKey);
    const fromCache = !!result;

    if (!result) {
      // Fetch fresh data from bz2api.js
      result = await BZ2API.fetchSessions({
        enrichMaps,
        enrichVsrMaps: enrichVsr,
      });
      cache.set(cacheKey, result, DEFAULT_TTLS.sessions);
    }

    // Enrich with player data (Steam/GOG avatars and names)
    if (enrichPlayers && result.sessions.length > 0) {
      await enrichPlayersWithPlatformData(result.sessions);
    }

    // Calculate stats
    const stats = {
      totalSessions: result.sessions.length,
      totalPlayers: result.sessions.reduce((sum, s) => sum + s.playerCount, 0),
      inGame: result.sessions.filter((s) => s.state === 'InGame').length,
      inLobby: result.sessions.filter((s) => s.state === 'PreGame').length,
    };

    const response: SessionsAPIResponse = {
      sessions: result.sessions,
      timestamp: result.timestamp,
      stats,
      cached: fromCache,
      cacheAge: fromCache ? cache.getAge(cacheKey) ?? undefined : undefined,
    };

    return NextResponse.json(response);
  } catch (error) {
    console.error('Sessions API error:', error);
    return NextResponse.json(
      { 
        error: 'Failed to fetch sessions', 
        code: 'FETCH_FAILED',
        details: error instanceof Error ? error.message : 'Unknown error'
      },
      { status: 500 }
    );
  }
}

/**
 * Enrich players with Steam/GOG profile data (avatars, display names)
 */
async function enrichPlayersWithPlatformData(sessions: EnrichedSession[]) {
  // Collect all unique player IDs
  const steamIds = new Set<string>();
  const gogIds = new Set<string>();

  for (const session of sessions) {
    for (const player of session.players) {
      if (player.steamId) steamIds.add(player.steamId);
      if (player.gogId) gogIds.add(player.gogId);
    }
  }

  // Fetch platform data in parallel
  const [steamData, gogData] = await Promise.all([
    getSteamPlayerSummaries([...steamIds]),
    getGOGPlayerSummaries([...gogIds]),
  ]);

  // Enrich players with fetched data
  for (const session of sessions) {
    for (const player of session.players) {
      if (player.steamId && steamData[player.steamId]) {
        const data = steamData[player.steamId];
        player.avatar = data.avatar;
        player.displayName = data.displayName;
        player.onlineStatus = data.onlineStatus;
        player.countryCode = data.countryCode;
        player.accountAge = data.accountAge;
      } else if (player.gogId && gogData[player.gogId]) {
        const data = gogData[player.gogId];
        player.avatar = data.avatar;
        player.displayName = data.displayName;
        player.accountAge = data.accountAge;
      }
    }
  }
}
