'use client';

import { useSessions } from '@/hooks/useSessions';
import { StatsBar } from '@/components/sessions/StatsBar';
import { SessionCard } from '@/components/sessions/SessionCard';
import { Skeleton } from '@/components/ui/skeleton';
import { Button } from '@/components/ui/button';

export default function Home() {
  const { data, isLoading, error, refetch, isFetching } = useSessions();

  if (error) {
    return (
      <div className="container mx-auto p-6">
        <div className="text-center text-red-500">
          <p className="mb-4">Failed to load sessions</p>
          <p className="text-sm text-muted-foreground mb-4">
            {error instanceof Error ? error.message : 'Unknown error'}
          </p>
          <Button onClick={() => refetch()}>Retry</Button>
        </div>
      </div>
    );
  }

  return (
    <main className="container mx-auto p-6">
      <header className="flex justify-between items-center mb-6">
        <div>
          <h1 className="text-2xl font-bold">BZ2 Sessions</h1>
          <p className="text-sm text-muted-foreground">
            Battlezone 2: Combat Commander Multiplayer
          </p>
        </div>
        <div className="flex items-center gap-4">
          {data?.cached && (
            <span className="text-sm text-muted-foreground">
              Cached {data.cacheAge}s ago
            </span>
          )}
          <Button
            variant="outline"
            size="sm"
            onClick={() => refetch()}
            disabled={isFetching}
          >
            <RefreshIcon className={`h-4 w-4 mr-2 ${isFetching ? 'animate-spin' : ''}`} />
            Refresh
          </Button>
        </div>
      </header>

      {isLoading ? (
        <LoadingSkeleton />
      ) : data ? (
        <>
          <StatsBar
            totalSessions={data.stats.totalSessions}
            totalPlayers={data.stats.totalPlayers}
            inGame={data.stats.inGame}
            inLobby={data.stats.inLobby}
          />

          {data.sessions.length === 0 ? (
            <div className="text-center text-muted-foreground py-12">
              <p className="text-lg mb-2">No active sessions found</p>
              <p className="text-sm">Check back later for active games</p>
            </div>
          ) : (
            data.sessions.map((session) => (
              <SessionCard key={session.id} session={session} />
            ))
          )}

          <footer className="mt-8 text-center text-sm text-muted-foreground">
            <p>
              Last updated: {new Date(data.timestamp).toLocaleTimeString()}
              {' • '}
              Auto-refreshes every 30 seconds
            </p>
          </footer>
        </>
      ) : null}
    </main>
  );
}

function RefreshIcon({ className }: { className?: string }) {
  return (
    <svg
      className={className}
      fill="none"
      stroke="currentColor"
      viewBox="0 0 24 24"
    >
      <path
        strokeLinecap="round"
        strokeLinejoin="round"
        strokeWidth={2}
        d="M4 4v5h.582m15.356 2A8.001 8.001 0 004.582 9m0 0H9m11 11v-5h-.581m0 0a8.003 8.003 0 01-15.357-2m15.357 2H15"
      />
    </svg>
  );
}

function LoadingSkeleton() {
  return (
    <div className="space-y-4">
      <div className="grid grid-cols-2 md:grid-cols-4 gap-4">
        {[...Array(4)].map((_, i) => (
          <Skeleton key={i} className="h-20" />
        ))}
      </div>
      {[...Array(3)].map((_, i) => (
        <Skeleton key={i} className="h-32" />
      ))}
    </div>
  );
}
