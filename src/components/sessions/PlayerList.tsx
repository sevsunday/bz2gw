'use client';

import type { EnrichedSession, EnrichedPlayer } from '@/types';
import { PlayerRow } from './PlayerRow';

interface PlayerListProps {
  session: EnrichedSession;
}

export function PlayerList({ session }: PlayerListProps) {
  const hasStats = session.players.some((p) => p.kills != null);

  // Team games: two-column layout
  if (session.isTeamGame) {
    const team1 = session.players
      .filter((p) => p.team === 1)
      .sort((a, b) => (b.isCommander ? 1 : 0) - (a.isCommander ? 1 : 0));

    const team2 = session.players
      .filter((p) => p.team === 2)
      .sort((a, b) => (b.isCommander ? 1 : 0) - (a.isCommander ? 1 : 0));

    const team1Name = session.teamNames?.team1 || 'Team 1';
    const team2Name = session.teamNames?.team2 || 'Team 2';

    return (
      <div className="grid grid-cols-1 md:grid-cols-2 gap-4">
        <TeamColumn
          name={team1Name}
          players={team1}
          hasStats={hasStats}
          isMPI={false}
        />
        <TeamColumn
          name={team2Name}
          players={session.gameMode === 'MPI' ? [] : team2}
          hasStats={hasStats}
          isMPI={session.gameMode === 'MPI'}
        />
      </div>
    );
  }

  // DM: single column
  return (
    <div className="bg-muted/50 rounded overflow-hidden">
      {session.players.map((player, i) => (
        <PlayerRow key={i} player={player} showStats={hasStats} showTeam />
      ))}
    </div>
  );
}

function TeamColumn({
  name,
  players,
  hasStats,
  isMPI,
}: {
  name: string;
  players: EnrichedPlayer[];
  hasStats: boolean;
  isMPI: boolean;
}) {
  return (
    <div>
      <div className="text-xs font-semibold uppercase text-muted-foreground mb-2">
        {name}
      </div>
      <div className="bg-muted/50 rounded overflow-hidden">
        {isMPI ? (
          <div className="p-2 text-sm text-cyan-500 italic">🤖 Computer</div>
        ) : players.length > 0 ? (
          players.map((player, i) => (
            <PlayerRow key={i} player={player} showStats={hasStats} />
          ))
        ) : (
          <div className="p-2 text-sm text-muted-foreground italic">No players</div>
        )}
      </div>
    </div>
  );
}
