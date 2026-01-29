---
name: BZ2 Session Viewer
overview: Build a full-featured Battlezone 2 multiplayer session viewer with Steam/GOG player enrichment, deployed to Vercel.
todos:
  - id: setup
    content: Initialize Next.js project with TypeScript, Tailwind, shadcn/ui
    status: completed
  - id: env-config
    content: Create .env.local with STEAM_API_KEY and .env.example template
    status: completed
  - id: bz2api
    content: Copy bz2api.js to src/lib and configure for Node.js usage
    status: completed
  - id: api-route
    content: Create /api/sessions route with caching
    status: completed
  - id: steam-gog
    content: Implement Steam and GOG API clients for player enrichment
    status: completed
  - id: components
    content: Build SessionCard, PlayerList, PlayerRow, StatsBar components
    status: completed
  - id: main-page
    content: Create main page with TanStack Query integration and auto-refresh
    status: completed
  - id: local-test
    content: Test locally with npm run dev before deployment
    status: completed
  - id: deploy
    content: Deploy to Vercel with environment variables configured
    status: completed
isProject: false
---

# BZ2 Session Viewer - Technical Specification

## Project Summary

A web application that displays real-time Battlezone 2: Combat Commander multiplayer sessions using the [bz2api.js](https://github.com/sevsunday/bz2api.js) library. The app shows active game sessions, player lists with avatars, map information, and game settings.

---

## Implementation Decisions


| Decision  | Choice                     | Rationale                                              |
| --------- | -------------------------- | ------------------------------------------------------ |
| Hosting   | **Vercel**                 | Free tier, secure API key storage, server-side caching |
| Steam API | **Yes** (key available)    | Enables player avatars and display names               |
| GOG API   | **Yes** (no key needed)    | Public API for GOG player enrichment                   |
| Framework | **Next.js 14+ App Router** | SSR, API routes, modern React                          |


---

## Architecture

```mermaid
flowchart TB
    subgraph client [Browser Client]
        UI[React/Next.js UI]
        TQ[TanStack Query]
    end
    
    subgraph server [Node.js Server]
        API["/api/sessions"]
        Cache[In-Memory Cache]
        Steam[Steam API Client]
        GOG[GOG API Client]
    end
    
    subgraph external [External APIs]
        Rebellion[Rebellion Lobby API]
        SteamAPI[Steam Web API]
        GOGAPI[GOG API]
        MapAPI[GameListAssets API]
    end
    
    UI --> TQ
    TQ --> API
    API --> Cache
    API --> Steam
    API --> GOG
    Cache --> Rebellion
    Steam --> SteamAPI
    GOG --> GOGAPI
    API --> MapAPI
```



---

## Tech Stack


| Layer         | Technology               | Purpose                   |
| ------------- | ------------------------ | ------------------------- |
| Framework     | Next.js 14+ (App Router) | SSR, API routes, routing  |
| UI Components | shadcn/ui                | Card, Badge, Avatar, etc. |
| Data Fetching | TanStack Query           | Caching, auto-refresh     |
| Styling       | Tailwind CSS             | Utility-first CSS         |
| Library       | bz2api.js                | BZ2 session data parsing  |


---

## Core Features

1. **Session List** - Display all active multiplayer sessions
2. **Session Details** - Expandable cards with map preview, players, settings
3. **Player Avatars** - Steam/GOG profile pictures and display names
4. **Auto-Refresh** - 30-second polling for updates
5. **Stats Bar** - Total sessions, players, in-game/lobby counts
6. **Join Button** - Steam protocol URL to join games
7. **VSR Map Data** - Pool counts, loose scrap, map size for VSR maps
8. **Server-side Caching** - Reduced API calls, faster responses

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

**Configuration:**

- `.env.local` - Steam API key (STEAM_API_KEY)
- `tailwind.config.ts` - Custom theme colors

---

## Environment Variables


| Variable            | Required | Description                                     |
| ------------------- | -------- | ----------------------------------------------- |
| `STEAM_API_KEY`     | Yes      | Your Steam Web API key for player enrichment    |
| `SESSION_CACHE_TTL` | No       | Session cache TTL in ms (default: 30000)        |
| `STEAM_CACHE_TTL`   | No       | Steam profile cache TTL in ms (default: 300000) |
| `GOG_CACHE_TTL`     | No       | GOG profile cache TTL in ms (default: 900000)   |


---

## Deployment (Vercel)

```bash
# Install Vercel CLI
npm i -g vercel

# Deploy (will prompt for project setup)
vercel

# Add Steam API key as environment variable
vercel env add STEAM_API_KEY
```

Vercel free tier includes:

- Serverless functions for API routes
- Automatic HTTPS
- Global CDN
- Environment variable management

---

## Implementation Phases

**Phase 1:** Project setup - Initialize Next.js with TypeScript, Tailwind, shadcn/ui
**Phase 2:** Backend - Build /api/sessions route with bz2api.js and caching
**Phase 3:** Enrichment - Add Steam/GOG API clients for player avatars
**Phase 4:** Frontend - Build SessionCard, PlayerList, PlayerRow, StatsBar components
**Phase 5:** Integration - Wire up TanStack Query with 30-second auto-refresh
**Phase 6:** Deploy - Push to Vercel with STEAM_API_KEY configured

---

## Manual Prerequisites (Things You Do By Hand)


| Resource       | Where to Get It                                                        | Notes                  |
| -------------- | ---------------------------------------------------------------------- | ---------------------- |
| Steam API Key  | [steamcommunity.com/dev/apikey](https://steamcommunity.com/dev/apikey) | You already have this  |
| Node.js 18+    | [nodejs.org](https://nodejs.org)                                       | Required for local dev |
| Vercel Account | [vercel.com/signup](https://vercel.com/signup)                         | Free, use GitHub login |
| Git Repository | GitHub/GitLab                                                          | For Vercel deployment  |


---

## Local Development Setup

### 1. Prerequisites Check

```bash
# Check Node.js version (need 18+)
node --version

# Check npm
npm --version
```

If Node.js is not installed, download from [nodejs.org](https://nodejs.org) (LTS version recommended).

### 2. Clone and Install

```bash
# Navigate to your project folder
cd c:\Users\dhira\Documents\Github\bz2gw

# Install dependencies (after project is initialized)
npm install
```

### 3. Configure Environment Variables

Create a file named `.env.local` in the project root:

```bash
# .env.local (DO NOT commit this file to git)
STEAM_API_KEY=your_actual_steam_api_key_here
```

### 4. Run Development Server

```bash
# Start local dev server
npm run dev
```

Open [http://localhost:3000](http://localhost:3000) in your browser.

The dev server hot-reloads - changes appear instantly without restart.

---

## Vercel Deployment Guide (First-Time Setup)

### Step 1: Create Vercel Account

1. Go to [vercel.com/signup](https://vercel.com/signup)
2. Click "Continue with GitHub" (easiest option)
3. Authorize Vercel to access your GitHub repos

### Step 2: Push Code to GitHub

```bash
# Make sure your code is committed
git add .
git commit -m "Initial commit"

# Push to GitHub (if not already)
git push origin main
```

### Step 3: Import Project to Vercel

1. In Vercel dashboard, click "Add New Project"
2. Select your GitHub repo (bz2gw)
3. Vercel auto-detects Next.js - accept defaults
4. **Important:** Before clicking "Deploy", expand "Environment Variables"
5. Add: `STEAM_API_KEY` = `your_actual_key`
6. Click "Deploy"

### Step 4: Wait for Build

- Vercel builds your project (1-2 minutes)
- You get a URL like `bz2gw.vercel.app`
- Every future `git push` auto-deploys

### Step 5: Custom Domain (Optional)

1. In Vercel project settings > Domains
2. Add your domain (e.g., `bz2viewer.com`)
3. Follow DNS instructions Vercel provides

---

## Environment Variables Reference


| Where     | File/Location                            | Purpose                          |
| --------- | ---------------------------------------- | -------------------------------- |
| Local Dev | `.env.local`                             | Your machine only, not committed |
| Vercel    | Project Settings > Environment Variables | Production server                |


**Never commit `.env.local` to git** - it contains your API key. The `.gitignore` file (created by Next.js) already excludes it.

---

## Troubleshooting


| Issue                        | Solution                                                |
| ---------------------------- | ------------------------------------------------------- |
| "STEAM_API_KEY is undefined" | Check `.env.local` exists and restart dev server        |
| Build fails on Vercel        | Check environment variables are set in Vercel dashboard |
| CORS errors locally          | This shouldn't happen with server-side API routes       |
| Port 3000 in use             | Run `npm run dev -- -p 3001` to use different port      |


