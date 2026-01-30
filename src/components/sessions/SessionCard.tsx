'use client';

import { Badge } from '@/components/ui/badge';
import { Button } from '@/components/ui/button';
import { Avatar, AvatarImage, AvatarFallback } from '@/components/ui/avatar';
import type { EnrichedSession } from '@/types';

interface SessionCardProps {
  session: EnrichedSession;
  index: number;
}

export function SessionCard({ session, index }: SessionCardProps) {
  const stateClass = {
    PreGame: 'badge-pregame',
    InGame: 'badge-ingame',
    PostGame: 'badge-postgame',
    Unknown: 'bg-muted text-muted-foreground',
  }[session.state];

  const stateLabel = {
    PreGame: 'Lobby',
    InGame: 'In-Game',
    PostGame: 'Ended',
    Unknown: 'Unknown',
  }[session.state];

  return (
    <div className="session-card overflow-hidden h-full flex flex-col">
      {/* Header Row */}
      <div className="flex items-center justify-between p-3 border-b border-border">
        <div className="flex items-center gap-2">
          <span className="text-xs text-muted-foreground font-mono">#{index + 1}</span>
          <Badge className={`${stateClass} text-[11px] font-medium px-2 py-0.5`}>
            {stateLabel}
          </Badge>
          <span className="text-xs text-muted-foreground">
            {session.playerCount}/{session.maxPlayers}
          </span>
        </div>
        <div className="flex items-center gap-1.5">
          {session.steamJoinUrl && (
            <Button
              size="sm"
              className="h-7 px-3 text-xs font-medium bg-emerald-600 hover:bg-emerald-700 text-white"
              onClick={() => window.open(session.steamJoinUrl, '_blank')}
            >
              Join
            </Button>
          )}
          <CopyButton text={session.name} />
        </div>
      </div>

      {/* Content */}
      <div className="p-3 flex-1 flex flex-col">
        {/* Map + Info */}
        <div className="flex gap-3">
          {/* Map thumbnail */}
          <div className="w-16 h-16 rounded-md overflow-hidden bg-muted flex-shrink-0">
            {session.mapImageUrl ? (
              <img
                src={session.mapImageUrl}
                alt={session.mapName || session.mapFile}
                className="w-full h-full object-cover"
              />
            ) : (
              <div className="w-full h-full flex items-center justify-center text-muted-foreground text-[10px]">
                No Map
              </div>
            )}
          </div>

          {/* Session details */}
          <div className="flex-1 min-w-0 text-sm space-y-0.5">
            <div className="font-medium truncate">{session.mapName || session.mapFile}</div>
            <div className="text-muted-foreground text-xs">{formatGameTime(session.gameTimeMinutes, session.state)}</div>
            <div className="text-muted-foreground text-xs truncate">{session.name}</div>
          </div>
        </div>

        {/* MOTD */}
        {session.motd && (
          <div className="mt-2 px-2 py-1.5 rounded bg-blue-500/10 border border-blue-500/20 text-blue-600 dark:text-blue-400 text-xs">
            {session.motd}
          </div>
        )}

        {/* Players */}
        <div className="mt-3 flex-1 min-h-[72px]">
          {session.isTeamGame ? (
            <TeamPlayers session={session} />
          ) : (
            <FFAPlayers session={session} />
          )}
        </div>
      </div>

      {/* Footer */}
      <div className="px-3 py-2 border-t border-border flex items-center justify-between text-[11px] text-muted-foreground">
        <span className="font-mono">{session.version}</span>
        <div className="flex items-center gap-2">
          {session.gameBalance === 'VSR' && (
            <Badge variant="outline" className="text-blue-600 dark:text-blue-400 border-blue-500/30 text-[10px] px-1.5 py-0">
              VSR
            </Badge>
          )}
          {!session.isStock && session.mods[0]?.name && (
            <span className="truncate max-w-20">{session.mods[0].name}</span>
          )}
        </div>
        <span>{session.nat.name}</span>
      </div>
    </div>
  );
}

function TeamPlayers({ session }: { session: EnrichedSession }) {
  const team1 = session.players.filter(p => p.team === 1);
  const team2 = session.players.filter(p => p.team === 2);
  const team1Name = session.teamNames?.team1 || 'Team 1';
  const team2Name = session.teamNames?.team2 || 'Team 2';
  const isMPI = session.gameMode === 'MPI';

  return (
    <div className="grid grid-cols-2 gap-3">
      <TeamColumn name={team1Name} players={team1} teamNum={1} />
      <TeamColumn 
        name={team2Name} 
        players={isMPI ? [] : team2} 
        teamNum={2} 
        isAI={isMPI} 
      />
    </div>
  );
}

function TeamColumn({ 
  name, 
  players, 
  teamNum,
  isAI 
}: { 
  name: string; 
  players: EnrichedSession['players']; 
  teamNum: 1 | 2;
  isAI?: boolean;
}) {
  return (
    <div>
      <div className={`text-[11px] font-medium mb-1 ${teamNum === 1 ? 'team-1' : 'team-2'}`}>
        {name}
      </div>
      <div className="space-y-1">
        {isAI ? (
          <div className="text-xs text-cyan-600 dark:text-cyan-400 flex items-center gap-1">
            <span className="text-[10px]">🤖</span>
            <span>Computer</span>
          </div>
        ) : players.length > 0 ? (
          players.map((player, i) => (
            <PlayerRow key={i} player={player} />
          ))
        ) : (
          <div className="text-xs text-muted-foreground italic">Empty</div>
        )}
      </div>
    </div>
  );
}

function FFAPlayers({ session }: { session: EnrichedSession }) {
  return (
    <div className="space-y-1">
      {session.players.map((player, i) => (
        <PlayerRow key={i} player={player} showHost />
      ))}
    </div>
  );
}

function PlayerRow({ 
  player, 
  showHost 
}: { 
  player: EnrichedSession['players'][0]; 
  showHost?: boolean;
}) {
  return (
    <div className="flex items-center gap-1.5 text-xs">
      <Avatar className="h-4 w-4">
        <AvatarImage src={player.avatar} alt={player.name} />
        <AvatarFallback className="text-[8px] bg-muted">
          {player.platform === 'Steam' ? 'S' : 'G'}
        </AvatarFallback>
      </Avatar>
      <span className={`truncate ${player.isCommander ? 'text-purple-600 dark:text-purple-400' : ''}`}>
        {player.isCommander && <span className="mr-0.5">⌘</span>}
        {player.displayName || player.name}
      </span>
      {showHost && player.isHost && (
        <span className="text-[9px] text-muted-foreground">(host)</span>
      )}
    </div>
  );
}

function CopyButton({ text }: { text: string }) {
  const handleCopy = () => {
    navigator.clipboard.writeText(text);
  };

  return (
    <Button
      size="sm"
      variant="ghost"
      className="h-7 w-7 p-0"
      onClick={handleCopy}
      title="Copy session name"
    >
      <svg className="h-3.5 w-3.5" fill="none" stroke="currentColor" viewBox="0 0 24 24">
        <path strokeLinecap="round" strokeLinejoin="round" strokeWidth={1.5} d="M8 16H6a2 2 0 01-2-2V6a2 2 0 012-2h8a2 2 0 012 2v2m-6 12h8a2 2 0 002-2v-8a2 2 0 00-2-2h-8a2 2 0 00-2 2v8a2 2 0 002 2z" />
      </svg>
    </Button>
  );
}

function formatGameTime(minutes: number | null, state: string): string {
  if (minutes == null) return '—';
  if (minutes >= 255) return '4h+';
  if (minutes >= 60) {
    const h = Math.floor(minutes / 60);
    const m = minutes % 60;
    return `${h}h ${m}m`;
  }
  return `${minutes}m`;
}
