/**
 * Steam Web API client for player enrichment
 */

import { cache, DEFAULT_TTLS } from './cache';

const STEAM_API_KEY = process.env.STEAM_API_KEY;

export interface SteamPlayerSummary {
  avatar: string;
  displayName: string;
  onlineStatus: number;
  countryCode?: string;
  accountAge?: number;
}

interface SteamAPIPlayer {
  steamid: string;
  personaname: string;
  avatarfull: string;
  personastate: number;
  loccountrycode?: string;
  timecreated?: number;
}

interface SteamAPIResponse {
  response?: {
    players?: SteamAPIPlayer[];
  };
}

/**
 * Fetch Steam player summaries for multiple Steam IDs
 * Uses batching (max 100 per request) and caching
 */
export async function getSteamPlayerSummaries(
  steamIds: string[]
): Promise<Record<string, SteamPlayerSummary>> {
  if (!STEAM_API_KEY || steamIds.length === 0) {
    return {};
  }

  const results: Record<string, SteamPlayerSummary> = {};
  const uncachedIds: string[] = [];

  // Check cache first for each ID
  for (const steamId of steamIds) {
    const cacheKey = `steam:${steamId}`;
    const cached = cache.get<SteamPlayerSummary>(cacheKey);
    if (cached) {
      results[steamId] = cached;
    } else {
      uncachedIds.push(steamId);
    }
  }

  // If all IDs were cached, return early
  if (uncachedIds.length === 0) {
    return results;
  }

  // Steam API allows max 100 IDs per request
  const batches: string[][] = [];
  for (let i = 0; i < uncachedIds.length; i += 100) {
    batches.push(uncachedIds.slice(i, i + 100));
  }

  for (const batch of batches) {
    try {
      const url = `https://api.steampowered.com/ISteamUser/GetPlayerSummaries/v2/?key=${STEAM_API_KEY}&steamids=${batch.join(',')}`;
      const response = await fetch(url);

      if (!response.ok) {
        console.error(`Steam API error: ${response.status}`);
        continue;
      }

      const data: SteamAPIResponse = await response.json();

      for (const player of data.response?.players || []) {
        const summary: SteamPlayerSummary = {
          avatar: player.avatarfull,
          displayName: player.personaname,
          onlineStatus: player.personastate,
          countryCode: player.loccountrycode,
          accountAge: player.timecreated,
        };

        results[player.steamid] = summary;

        // Cache individual player
        cache.set(`steam:${player.steamid}`, summary, DEFAULT_TTLS.steam);
      }
    } catch (error) {
      console.error('Steam API fetch error:', error);
    }
  }

  return results;
}

/**
 * Check if a Steam user owns Battlezone 2
 * BZ2 App ID: 624970
 */
export async function checkBZ2Ownership(steamId: string): Promise<boolean> {
  if (!STEAM_API_KEY) return false;

  const BZ2_APP_ID = 624970;
  const cacheKey = `steam:owns:${steamId}`;

  // Check cache
  const cached = cache.get<boolean>(cacheKey);
  if (cached !== null) {
    return cached;
  }

  try {
    const url = `https://api.steampowered.com/IPlayerService/GetOwnedGames/v1/?key=${STEAM_API_KEY}&steamid=${steamId}&appids_filter[0]=${BZ2_APP_ID}`;
    const response = await fetch(url);

    if (!response.ok) {
      return false;
    }

    const data = await response.json();
    const owns = (data.response?.games?.length || 0) > 0;

    // Cache result
    cache.set(cacheKey, owns, DEFAULT_TTLS.steam);

    return owns;
  } catch {
    return false;
  }
}
