'use client';

import { useSessions } from '@/hooks/useSessions';
import { SessionCard } from '@/components/sessions/SessionCard';
import { ThemeToggle } from '@/components/theme-toggle';
import { Skeleton } from '@/components/ui/skeleton';
import { Button } from '@/components/ui/button';

export default function Home() {
  const { data, isLoading, error, refetch, isFetching } = useSessions();

  return (
    <div className="min-h-screen">
      {/* Header */}
      <header className="sticky top-0 z-50 bg-background/95 backdrop-blur supports-[backdrop-filter]:bg-background/80 border-b border-border">
        <div className="container mx-auto px-4 h-14 flex items-center justify-between">
          {/* Left: Logo & Stats */}
          <div className="flex items-center gap-4">
            <div className="flex items-center gap-2">
              <div className="status-dot status-dot-live" />
              <span className="font-semibold">BZ2 Sessions</span>
            </div>
            
            {data && (
              <div className="hidden sm:flex items-center gap-3 text-sm text-muted-foreground">
                <span>{data.stats.totalPlayers} players</span>
                <span className="text-emerald-600 dark:text-emerald-400">{data.stats.inGame} in-game</span>
                <span>{data.stats.totalSessions} games</span>
              </div>
            )}
          </div>

          {/* Right: Actions */}
          <div className="flex items-center gap-2">
            <Button
              variant="ghost"
              size="sm"
              onClick={() => refetch()}
              disabled={isFetching}
              className="h-8 px-3 text-sm"
            >
              <RefreshIcon className={`h-4 w-4 mr-1.5 ${isFetching ? 'animate-spin' : ''}`} />
              Refresh
            </Button>
            <ThemeToggle />
          </div>
        </div>
      </header>

      {/* Main Content */}
      <main className="container mx-auto px-4 py-6">
        {error ? (
          <ErrorState error={error} onRetry={refetch} />
        ) : isLoading ? (
          <LoadingSkeleton />
        ) : data ? (
          <>
            {data.sessions.length === 0 ? (
              <EmptyState />
            ) : (
              <div className="grid grid-cols-1 md:grid-cols-2 xl:grid-cols-3 gap-4 items-stretch">
                {data.sessions.map((session, index) => (
                  <SessionCard key={session.id} session={session} index={index} />
                ))}
              </div>
            )}

            {/* Footer */}
            <footer className="mt-8 text-center text-xs text-muted-foreground">
              Last updated {new Date(data.timestamp).toLocaleTimeString()}
              {data.cached && ` · Cached ${data.cacheAge}s ago`}
              {' · '}Auto-refreshes every 30s
            </footer>
          </>
        ) : null}
      </main>
    </div>
  );
}

function RefreshIcon({ className }: { className?: string }) {
  return (
    <svg className={className} fill="none" stroke="currentColor" viewBox="0 0 24 24">
      <path
        strokeLinecap="round"
        strokeLinejoin="round"
        strokeWidth={2}
        d="M4 4v5h.582m15.356 2A8.001 8.001 0 004.582 9m0 0H9m11 11v-5h-.581m0 0a8.003 8.003 0 01-15.357-2m15.357 2H15"
      />
    </svg>
  );
}

function ErrorState({ error, onRetry }: { error: Error; onRetry: () => void }) {
  return (
    <div className="flex flex-col items-center justify-center py-20">
      <div className="text-center max-w-md">
        <div className="text-4xl mb-4">⚠️</div>
        <h2 className="text-lg font-medium mb-2">Failed to load sessions</h2>
        <p className="text-sm text-muted-foreground mb-4">
          {error.message || 'An unexpected error occurred'}
        </p>
        <Button onClick={onRetry} variant="outline">
          Try Again
        </Button>
      </div>
    </div>
  );
}

function EmptyState() {
  return (
    <div className="flex flex-col items-center justify-center py-20">
      <div className="text-center max-w-md">
        <div className="text-4xl mb-4">🎮</div>
        <h2 className="text-lg font-medium mb-2">No active sessions</h2>
        <p className="text-sm text-muted-foreground">
          There are currently no Battlezone 2 multiplayer games running. Check back later!
        </p>
      </div>
    </div>
  );
}

function LoadingSkeleton() {
  return (
    <div className="grid grid-cols-1 md:grid-cols-2 xl:grid-cols-3 gap-4 items-stretch">
      {[...Array(6)].map((_, i) => (
        <div key={i} className="session-card p-3 space-y-3 h-full min-h-[240px]">
          <div className="flex items-center gap-2">
            <Skeleton className="h-5 w-14" />
            <Skeleton className="h-5 w-10" />
          </div>
          <div className="flex gap-3">
            <Skeleton className="w-16 h-16 rounded-md" />
            <div className="flex-1 space-y-2">
              <Skeleton className="h-4 w-full" />
              <Skeleton className="h-3 w-2/3" />
              <Skeleton className="h-3 w-1/2" />
            </div>
          </div>
          <div className="space-y-1">
            <Skeleton className="h-3 w-20" />
            <Skeleton className="h-3 w-28" />
          </div>
        </div>
      ))}
    </div>
  );
}
