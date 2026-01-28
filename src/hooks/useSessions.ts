'use client';

import { useQuery } from '@tanstack/react-query';
import type { SessionsAPIResponse } from '@/types';

export function useSessions() {
  return useQuery<SessionsAPIResponse>({
    queryKey: ['sessions'],
    queryFn: async () => {
      const res = await fetch('/api/sessions');
      if (!res.ok) {
        throw new Error('Failed to fetch sessions');
      }
      return res.json();
    },
    refetchInterval: 30000, // Auto-refresh every 30 seconds
    staleTime: 10000, // Consider data fresh for 10 seconds
  });
}
