# BZ2 Session Viewer

Real-time Battlezone 2: Combat Commander multiplayer session viewer with Steam/GOG player enrichment.

## Features

- **Live Session List** - View all active multiplayer games
- **Player Avatars** - Steam and GOG profile pictures
- **Auto-Refresh** - Updates every 30 seconds
- **VSR Map Data** - Pool counts, loose scrap, map size for VSR maps
- **Join Button** - Direct Steam join links for games
- **Server-side Caching** - Fast responses, reduced API calls

## Tech Stack

- **Next.js 14+** - React framework with App Router
- **shadcn/ui** - UI components
- **TanStack Query** - Data fetching and caching
- **Tailwind CSS** - Styling
- **bz2api.js** - BZ2 session data parsing

## Getting Started

### Prerequisites

- Node.js 18+
- Steam API Key ([Get one here](https://steamcommunity.com/dev/apikey))

### Installation

```bash
# Clone the repository
git clone https://github.com/yourusername/bz2gw.git
cd bz2gw

# Install dependencies
npm install

# Copy environment template
cp .env.example .env.local

# Edit .env.local and add your Steam API key
# STEAM_API_KEY=your_actual_key_here
```

### Development

```bash
# Start dev server
npm run dev

# Open http://localhost:3000
```

### Production Build

```bash
npm run build
npm start
```

## Deployment

### Vercel (Recommended)

1. Push code to GitHub
2. Go to [vercel.com](https://vercel.com) and import your repo
3. Add environment variable: `STEAM_API_KEY`
4. Deploy

Every `git push` will auto-deploy.

## Environment Variables

| Variable | Required | Description |
|----------|----------|-------------|
| `STEAM_API_KEY` | Yes | Steam Web API key for player avatars |
| `SESSION_CACHE_TTL` | No | Session cache TTL in ms (default: 30000) |
| `STEAM_CACHE_TTL` | No | Steam cache TTL in ms (default: 300000) |
| `GOG_CACHE_TTL` | No | GOG cache TTL in ms (default: 900000) |

## API Endpoints

- `GET /api/sessions` - Fetch all sessions with player enrichment
- `GET /api/health` - Health check endpoint

## Credits

- [bz2api.js](https://github.com/sevsunday/bz2api.js) - Session data library
- [shadcn/ui](https://ui.shadcn.com/) - UI components

## License

MIT
