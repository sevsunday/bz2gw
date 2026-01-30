/**
 * BZ2 Session Viewer - Custom Game Theme
 * Color tokens for game states, teams, platforms, and UI elements
 */

export const gameColors = {
  // Game state colors
  state: {
    preGame: {
      bg: 'rgba(251, 191, 36, 0.15)',
      border: 'rgba(251, 191, 36, 0.3)',
      text: '#fbbf24',
    },
    inGame: {
      bg: 'rgba(34, 197, 94, 0.15)',
      border: 'rgba(34, 197, 94, 0.3)',
      text: '#22c55e',
    },
    postGame: {
      bg: 'rgba(239, 68, 68, 0.15)',
      border: 'rgba(239, 68, 68, 0.3)',
      text: '#ef4444',
    },
  },

  // Team colors
  team: {
    1: {
      bg: 'rgba(59, 130, 246, 0.1)',
      border: 'rgba(59, 130, 246, 0.2)',
      text: '#3b82f6',
    },
    2: {
      bg: 'rgba(249, 115, 22, 0.1)',
      border: 'rgba(249, 115, 22, 0.2)',
      text: '#f97316',
    },
  },

  // Platform colors
  platform: {
    steam: '#1b9aee',
    gog: '#a855f7',
  },

  // Game balance
  balance: {
    vsr: '#3b82f6',
    stock: '#71717a',
  },

  // Glassmorphism
  glass: {
    background: 'rgba(255, 255, 255, 0.03)',
    backgroundHover: 'rgba(255, 255, 255, 0.06)',
    border: 'rgba(255, 255, 255, 0.08)',
    borderLight: 'rgba(255, 255, 255, 0.12)',
  },
};

// Tailwind-compatible class mappings
export const stateClasses = {
  PreGame: 'bg-amber-500/15 border-amber-500/30 text-amber-400',
  InGame: 'bg-emerald-500/15 border-emerald-500/30 text-emerald-400',
  PostGame: 'bg-red-500/15 border-red-500/30 text-red-400',
  Unknown: 'bg-zinc-500/15 border-zinc-500/30 text-zinc-400',
};

export const teamClasses = {
  1: 'text-blue-400',
  2: 'text-orange-400',
};
