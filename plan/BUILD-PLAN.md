# BZ2 Session Viewer - Build Plan

## Quick Resume Instructions

After restarting Cursor, tell the AI:
> "Continue building the BZ2 session viewer from the plan"

---

## Implementation Decisions

| Decision | Choice | Rationale |
|----------|--------|-----------|
| Hosting | **Vercel** | Free tier, secure API key storage, server-side caching |
| Steam API | **Yes** (key available) | Enables player avatars and display names |
| GOG API | **Yes** (no key needed) | Public API for GOG player enrichment |
| Framework | **Next.js 14+ App Router** | SSR, API routes, modern React |

---

## Tech Stack

| Layer | Technology | Purpose |
|-------|------------|---------|
| Framework | Next.js 14+ (App Router) | SSR, API routes, routing |
| UI Components | shadcn/ui | Card, Badge, Avatar, etc. |
| Data Fetching | TanStack Query | Caching, auto-refresh |
| Styling | Tailwind CSS | Utility-first CSS |
| Library | bz2api.js | BZ2 session data parsing |

---

## TODO List

- [ ] Initialize Next.js project with TypeScript, Tailwind, shadcn/ui
- [ ] Create .env.local with STEAM_API_KEY and .env.example template
- [ ] Copy bz2api.js to src/lib and configure for Node.js usage
- [ ] Create /api/sessions route with caching
- [ ] Implement Steam and GOG API clients for player enrichment
- [ ] Build SessionCard, PlayerList, PlayerRow, StatsBar components
- [ ] Create main page with TanStack Query integration and auto-refresh
- [ ] Test locally with npm run dev before deployment
- [ ] Deploy to Vercel with environment variables configured

---

## Key Files to Create

**Backend (API Routes):**
- `src/app/api/sessions/route.ts` - Main sessions endpoint
- `src/lib/bz2api.js` - Copy of bz2api.js library
- `src/lib/steam.ts` - Steam API client for player enrichment
- `src/lib/gog.ts` - GOG API client for player enrichment
- `src/lib/cache.ts` - In-memory caching utility

**Frontend (Components):**
- `src/components/sessions/SessionCard.tsx` - Collapsible session card
- `src/components/sessions/PlayerList.tsx` - Team-aware player list
- `src/components/sessions/PlayerRow.tsx` - Player with avatar/badges
- `src/components/sessions/StatsBar.tsx` - Summary statistics
- `src/hooks/useSessions.ts` - TanStack Query hook

---

## Environment Variables

| Variable | Required | Description |
|----------|----------|-------------|
| `STEAM_API_KEY` | Yes | Your Steam Web API key for player enrichment |
| `SESSION_CACHE_TTL` | No | Session cache TTL in ms (default: 30000) |

---

## Local Development

```bash
# Check Node.js is installed
node --version

# Install dependencies
npm install

# Create .env.local with your Steam API key
# STEAM_API_KEY=your_key_here

# Run dev server
npm run dev

# Open http://localhost:3000
```

---

## Deployment (Vercel)

1. Push code to GitHub
2. Go to vercel.com/signup (use GitHub login)
3. Import your repo
4. Add environment variable: STEAM_API_KEY
5. Deploy

Every `git push` will auto-deploy after initial setup.
