'use client';

import { useState } from 'react';
import { Card, CardHeader, CardContent } from '@/components/ui/card';
import { Badge } from '@/components/ui/badge';
import { Button } from '@/components/ui/button';
import {
  Collapsible,
  CollapsibleContent,
  CollapsibleTrigger,
} from '@/components/ui/collapsible';
import { PlayerList } from './PlayerList';
import type { EnrichedSession } from '@/types';

interface SessionCardProps {
  session: EnrichedSession;
}

export function SessionCard({ session }: SessionCardProps) {
  const [isOpen, setIsOpen] = useState(false);

  return (
    <Card className="mb-4">
      <Collapsible open={isOpen} onOpenChange={setIsOpen}>
        <CollapsibleTrigger asChild>
          <CardHeader className="cursor-pointer hover:bg-muted/50 transition-colors">
            <div className="flex justify-between items-start">
              <div className="flex-1">
                <div className="flex items-center gap-2 mb-2">
                  <span className="font-semibold">{session.name}</span>
                  {session.steamJoinUrl && (
                    <Button
                      size="sm"
                      variant="outline"
                      className="h-6 text-xs"
                      onClick={(e) => {
                        e.stopPropagation();
                        window.open(session.steamJoinUrl, '_blank');
                      }}
                    >
                      Join
                    </Button>
                  )}
                </div>
                <div className="flex flex-wrap gap-2 text-sm text-muted-foreground">
                  <span>🗺️ {session.mapName || session.mapFile}</span>
                  <span>
                    👥 {session.playerCount}/{session.maxPlayers}
                  </span>
                  <span>⏱️ {formatTime(session.gameTimeMinutes)}</span>
                  <span>📡 {session.nat.name}</span>
                </div>
              </div>
              <div className="flex items-center gap-2">
                <SessionBadges session={session} />
                <ChevronIcon isOpen={isOpen} />
              </div>
            </div>
          </CardHeader>
        </CollapsibleTrigger>

        <CollapsibleContent>
          <CardContent className="pt-0">
            <SessionDetails session={session} />
          </CardContent>
        </CollapsibleContent>
      </Collapsible>
    </Card>
  );
}

function ChevronIcon({ isOpen }: { isOpen: boolean }) {
  return (
    <svg
      className={`h-4 w-4 transition-transform ${isOpen ? 'rotate-90' : ''}`}
      fill="none"
      stroke="currentColor"
      viewBox="0 0 24 24"
    >
      <path strokeLinecap="round" strokeLinejoin="round" strokeWidth={2} d="M9 5l7 7-7 7" />
    </svg>
  );
}

function SessionBadges({ session }: { session: EnrichedSession }) {
  const stateVariant = {
    PreGame: 'secondary',
    InGame: 'default',
    PostGame: 'destructive',
    Unknown: 'outline',
  }[session.state] as 'secondary' | 'default' | 'destructive' | 'outline';

  return (
    <div className="flex gap-1 flex-wrap">
      <Badge variant={stateVariant}>{session.state}</Badge>
      <Badge variant="outline">{session.gameModeName}</Badge>
      {session.gameBalance === 'VSR' && (
        <Badge variant="default" className="bg-blue-500">
          VSR
        </Badge>
      )}
      {session.isLocked && <Badge variant="outline">🔒</Badge>}
      {session.hasPassword && <Badge variant="destructive">PWD</Badge>}
    </div>
  );
}

function SessionDetails({ session }: { session: EnrichedSession }) {
  return (
    <div className="space-y-4">
      {/* Map preview */}
      {session.mapImageUrl && (
        <div className="float-right ml-4 mb-2">
          <img
            src={session.mapImageUrl}
            alt={session.mapName || session.mapFile}
            className="w-32 h-32 object-cover rounded border"
          />
        </div>
      )}

      {/* MOTD */}
      {session.motd && (
        <div className="p-3 bg-blue-500/10 border-l-2 border-blue-500 rounded">
          {session.motd}
        </div>
      )}

      {/* Hidden players warning */}
      {session.hiddenPlayers.length > 0 && (
        <div className="p-3 bg-red-500/10 border-l-2 border-red-500 rounded text-sm">
          <strong>Hidden Players:</strong> {session.hiddenPlayers.join(', ')}
        </div>
      )}

      {/* Players */}
      <div>
        <h4 className="text-sm font-semibold mb-2">
          Players {session.players.some((p) => p.kills != null) && '(K/D/S)'}
        </h4>
        <PlayerList session={session} />
      </div>

      {/* Game details grid */}
      <div className="grid grid-cols-2 md:grid-cols-4 gap-2 text-sm">
        <DetailItem label="Version" value={session.version} />
        <DetailItem label="Game Mode" value={session.gameModeName} />
        <DetailItem label="Respawn" value={session.respawn} />
        <DetailItem label="NAT Type" value={session.nat.name} />
        <DetailItem label="TPS" value={session.tps} />
        <DetailItem label="Max Ping" value={`${session.maxPing}ms`} />
        <DetailItem
          label="Time Limit"
          value={session.timeLimitMinutes ? `${session.timeLimitMinutes}m` : 'None'}
        />
        <DetailItem label="Kill Limit" value={session.killLimit || 'None'} />
      </div>

      {/* VSR data */}
      {session.vsrPools != null && (
        <div>
          <h4 className="text-sm font-semibold mb-2">VSR Map Data</h4>
          <div className="grid grid-cols-2 md:grid-cols-5 gap-2 text-sm">
            <DetailItem label="Pools" value={session.vsrPools} />
            <DetailItem
              label="Loose Scrap"
              value={session.vsrLoose === -1 ? 'Unknown' : session.vsrLoose}
            />
            <DetailItem label="Author" value={session.vsrAuthor || 'Unknown'} />
            <DetailItem label="Map Size" value={`${session.vsrMapSize}×${session.vsrMapSize}`} />
            <DetailItem label="Base-to-Base" value={session.vsrBaseToBase || 'N/A'} />
          </div>
        </div>
      )}
    </div>
  );
}

function DetailItem({ label, value }: { label: string; value: unknown }) {
  return (
    <div className="p-2 bg-muted rounded">
      <div className="text-xs text-muted-foreground">{label}</div>
      <div className="font-medium">{String(value)}</div>
    </div>
  );
}

function formatTime(minutes: number | null): string {
  if (minutes == null) return 'N/A';
  if (minutes >= 255) return '4h+';
  if (minutes >= 60) {
    const h = Math.floor(minutes / 60);
    const m = minutes % 60;
    return `${h}h ${m}m`;
  }
  return `${minutes}m`;
}
