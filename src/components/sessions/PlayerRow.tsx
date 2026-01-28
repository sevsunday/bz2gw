'use client';

import { Avatar, AvatarImage, AvatarFallback } from '@/components/ui/avatar';
import { Badge } from '@/components/ui/badge';
import { Button } from '@/components/ui/button';
import {
  Tooltip,
  TooltipContent,
  TooltipTrigger,
  TooltipProvider,
} from '@/components/ui/tooltip';
import type { EnrichedPlayer } from '@/types';

interface PlayerRowProps {
  player: EnrichedPlayer;
  showStats?: boolean;
  showTeam?: boolean;
}

export function PlayerRow({ player, showStats, showTeam }: PlayerRowProps) {
  return (
    <div className="flex items-center gap-2 p-2 border-b last:border-b-0 border-border/50">
      {/* Avatar */}
      <Avatar className="h-8 w-8">
        <AvatarImage src={player.avatar} alt={player.name} />
        <AvatarFallback className="text-xs">
          {player.platform === 'Steam' ? '🎮' : '🟣'}
        </AvatarFallback>
      </Avatar>

      {/* Name + badges */}
      <div className="flex-1 min-w-0">
        <div className="flex items-center gap-1 flex-wrap">
          <TooltipProvider>
            <Tooltip>
              <TooltipTrigger asChild>
                <span className="font-medium text-green-500 truncate cursor-default">
                  {player.displayName || player.name}
                </span>
              </TooltipTrigger>
              {player.displayName && player.displayName !== player.name && (
                <TooltipContent>In-game: {player.name}</TooltipContent>
              )}
            </Tooltip>
          </TooltipProvider>

          <PlayerBadges player={player} />
        </div>
      </div>

      {/* Profile link */}
      {player.profileUrl && (
        <Button
          size="sm"
          variant="ghost"
          className="h-6 w-6 p-0"
          onClick={() => window.open(player.profileUrl, '_blank')}
        >
          👤
        </Button>
      )}

      {/* Stats */}
      {showStats && (
        <div className="flex gap-2 text-xs font-mono">
          <span className="text-green-500 w-6 text-right">{player.kills ?? '-'}</span>
          <span className="text-red-500 w-6 text-right">{player.deaths ?? '-'}</span>
          <span className="text-blue-500 w-6 text-right">{player.score ?? '-'}</span>
        </div>
      )}

      {/* Team badge (for DM) */}
      {showTeam && player.team && (
        <Badge variant="outline" className="text-xs">
          T{player.team}
        </Badge>
      )}
    </div>
  );
}

function PlayerBadges({ player }: { player: EnrichedPlayer }) {
  return (
    <>
      {player.isHost && (
        <Badge variant="default" className="text-xs h-5 bg-blue-500">
          HOST
        </Badge>
      )}
      {player.isCommander && (
        <Badge variant="default" className="text-xs h-5 bg-purple-500">
          ⌘ CMDR
        </Badge>
      )}
      {!player.isCommander && player.isTeamLeader && (
        <Badge variant="outline" className="text-xs h-5">
          LEAD
        </Badge>
      )}
      {player.isHidden && (
        <Badge variant="destructive" className="text-xs h-5">
          HIDDEN
        </Badge>
      )}
      {player.onlineStatus !== undefined && <OnlineIndicator status={player.onlineStatus} />}
    </>
  );
}

function OnlineIndicator({ status }: { status: number }) {
  const isOnline = status > 0;
  return (
    <span
      className={`w-2 h-2 rounded-full ${isOnline ? 'bg-green-500' : 'bg-gray-500'}`}
      title={isOnline ? 'Online' : 'Offline'}
    />
  );
}
