/**
 * In-memory cache utility for session and profile data
 */

interface CacheEntry<T> {
  data: T;
  expires: number;
}

class MemoryCache {
  private cache = new Map<string, CacheEntry<unknown>>();
  private createdAt = new Map<string, number>();

  /**
   * Get cached value if not expired
   */
  get<T>(key: string): T | null {
    const entry = this.cache.get(key);
    if (!entry || Date.now() > entry.expires) {
      this.cache.delete(key);
      this.createdAt.delete(key);
      return null;
    }
    return entry.data as T;
  }

  /**
   * Set cached value with TTL
   */
  set<T>(key: string, data: T, ttlMs: number): void {
    const now = Date.now();
    this.cache.set(key, {
      data,
      expires: now + ttlMs,
    });
    this.createdAt.set(key, now);
  }

  /**
   * Check if key exists and is not expired
   */
  has(key: string): boolean {
    return this.get(key) !== null;
  }

  /**
   * Get age of cached entry in seconds
   */
  getAge(key: string): number | null {
    const created = this.createdAt.get(key);
    if (!created) return null;
    return Math.floor((Date.now() - created) / 1000);
  }

  /**
   * Delete specific key
   */
  delete(key: string): void {
    this.cache.delete(key);
    this.createdAt.delete(key);
  }

  /**
   * Clear all cached data
   */
  clear(): void {
    this.cache.clear();
    this.createdAt.clear();
  }

  /**
   * Get number of cached entries
   */
  size(): number {
    return this.cache.size;
  }
}

// Singleton instance
export const cache = new MemoryCache();

// Default TTLs (in milliseconds)
export const DEFAULT_TTLS = {
  sessions: parseInt(process.env.SESSION_CACHE_TTL || '30000'),      // 30 seconds
  steam: parseInt(process.env.STEAM_CACHE_TTL || '300000'),          // 5 minutes
  gog: parseInt(process.env.GOG_CACHE_TTL || '900000'),              // 15 minutes
  maps: 3600000,                                                      // 1 hour
};
