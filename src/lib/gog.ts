/**
 * GOG Galaxy API client for player enrichment
 * No API key required - public endpoint
 */

import { cache, DEFAULT_TTLS } from './cache';

export interface GOGPlayerSummary {
  avatar: string;
  displayName: string;
  accountAge: number;
}

interface GOGUserInfo {
  id: string;
  username: string;
  userSince: number;
  avatars?: {
    small?: string;
    small2x?: string;
    medium?: string;
    medium2x?: string;
    large?: string;
    large2x?: string;
  };
}

/**
 * Fetch GOG player summaries for multiple GOG IDs
 * GOG doesn't support batch requests, so we fetch individually with rate limiting
 */
export async function getGOGPlayerSummaries(
  gogIds: string[]
): Promise<Record<string, GOGPlayerSummary>> {
  if (gogIds.length === 0) {
    return {};
  }

  const results: Record<string, GOGPlayerSummary> = {};
  const uncachedIds: string[] = [];

  // Check cache first
  for (const gogId of gogIds) {
    const cacheKey = `gog:${gogId}`;
    const cached = cache.get<GOGPlayerSummary>(cacheKey);
    if (cached) {
      results[gogId] = cached;
    } else {
      uncachedIds.push(gogId);
    }
  }

  // If all IDs were cached, return early
  if (uncachedIds.length === 0) {
    return results;
  }

  // Fetch uncached IDs with rate limiting (5 concurrent)
  const BATCH_SIZE = 5;

  for (let i = 0; i < uncachedIds.length; i += BATCH_SIZE) {
    const batch = uncachedIds.slice(i, i + BATCH_SIZE);

    const fetchPromises = batch.map(async (gogId) => {
      try {
        const url = `https://embed.gog.com/users/info/${gogId}`;
        const response = await fetch(url);

        if (!response.ok) {
          console.error(`GOG API error for ${gogId}: ${response.status}`);
          return;
        }

        const data: GOGUserInfo = await response.json();

        const summary: GOGPlayerSummary = {
          avatar: data.avatars?.medium || data.avatars?.small || '',
          displayName: data.username,
          accountAge: data.userSince,
        };

        results[gogId] = summary;

        // Cache individual player
        cache.set(`gog:${gogId}`, summary, DEFAULT_TTLS.gog);
      } catch (error) {
        console.error(`GOG API fetch error for ${gogId}:`, error);
      }
    });

    await Promise.all(fetchPromises);
  }

  return results;
}
