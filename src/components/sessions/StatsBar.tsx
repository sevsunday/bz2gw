'use client';

import { Card, CardContent } from '@/components/ui/card';

interface StatsBarProps {
  totalSessions: number;
  totalPlayers: number;
  inGame: number;
  inLobby: number;
}

export function StatsBar({ totalSessions, totalPlayers, inGame, inLobby }: StatsBarProps) {
  return (
    <div className="grid grid-cols-2 md:grid-cols-4 gap-4 mb-6">
      <StatCard label="Sessions" value={totalSessions} />
      <StatCard label="Players" value={totalPlayers} />
      <StatCard label="In-Game" value={inGame} variant="success" />
      <StatCard label="In-Lobby" value={inLobby} variant="muted" />
    </div>
  );
}

function StatCard({
  label,
  value,
  variant = 'default',
}: {
  label: string;
  value: number;
  variant?: 'default' | 'success' | 'muted';
}) {
  const valueClass = {
    default: 'text-primary',
    success: 'text-green-500',
    muted: 'text-muted-foreground',
  }[variant];

  return (
    <Card>
      <CardContent className="p-4">
        <div className={`text-2xl font-bold ${valueClass}`}>{value}</div>
        <div className="text-sm text-muted-foreground">{label}</div>
      </CardContent>
    </Card>
  );
}
