---
name: UI Glassmorphism Redesign
overview: Redesign the BZ2 Session Viewer with a hypermodern glassmorphism aesthetic, dark mode by default with toggle, and expanded session cards in a responsive grid layout.
todos:
  - id: theme-system
    content: Create ThemeProvider and theme toggle with dark mode default
    status: pending
  - id: glass-css
    content: Add glassmorphism utilities and gradient background to globals.css
    status: pending
  - id: session-card
    content: Rewrite SessionCard with expanded layout and glass design
    status: pending
  - id: grid-layout
    content: Update page.tsx with responsive grid and new header
    status: pending
  - id: stats-polish
    content: Redesign StatsBar as compact inline header
    status: pending
isProject: false
---

# UI Glassmorphism Redesign

## Design Goals

- **Dark mode by default** with light/dark toggle
- **Glassmorphism aesthetic**: frosted glass cards with backdrop blur, subtle borders, transparency
- **Grid layout**: Multiple session cards visible simultaneously (responsive 1-3 columns)
- **Expanded by default**: All session details visible immediately, no collapsible sections
- **Compact information density**: Show all data without wasted space

---

## Visual Design Concept

```
+------------------------------------------+
|  BZ2 Sessions          [Stats] [Toggle]  |
+------------------------------------------+
| +----------------+ +----------------+    |
| | Game 1    2/10 | | Game 2    1/3  |    |
| | [Map Image]    | | [Map Image]    |    |
| | Map: Cubes     | | Map: Park      |    |
| | Time: 17m      | | Time: 4m       |    |
| | Host: andy     | | Host: yeah     |    |
| |                | |                |    |
| | Players        | | Team 1 | Team 2|    |
| | - andy (HOST)  | | yeah   | [AI]  |    |
| | - Sinbad       | |        |       |    |
| |                | |                |    |
| | v2.0.185 Stock | | v2.0.185 Mod   |    |
| | [Join]         | | [Join]         |    |
| +----------------+ +----------------+    |
+------------------------------------------+
```

---

## Key Changes

### 1. Theme System with Dark Default

**File:** `src/app/layout.tsx`

- Add `dark` class to `<html>` element by default
- Store preference in localStorage
- Create ThemeProvider component

**File:** `src/components/theme-toggle.tsx`

- Simple sun/moon icon button to toggle theme

### 2. Glassmorphism CSS

**File:** `src/app/globals.css`

- Add glassmorphism utility classes:
  - `.glass` - backdrop-blur, semi-transparent background, subtle border
  - Gradient background for the page
  - Glow effects for active states

```css
.glass {
  background: rgba(255, 255, 255, 0.05);
  backdrop-filter: blur(12px);
  border: 1px solid rgba(255, 255, 255, 0.1);
}
```

### 3. New Session Card Design

**File:** `src/components/sessions/SessionCard.tsx` (rewrite)

- Remove Collapsible - show everything expanded
- Glassmorphism card styling
- Grid-friendly fixed structure:
  - Header: Session name, player count badge, state badge
  - Map section: Image thumbnail + map name
  - Info grid: Time, Host, Version, NAT
  - Players section: Team columns or single list
  - Footer: Join button, mod info

### 4. Grid Layout for Sessions

**File:** `src/app/page.tsx`

- Change from vertical list to responsive grid
- `grid-cols-1 md:grid-cols-2 xl:grid-cols-3`

### 5. Compact Stats Header

**File:** `src/components/sessions/StatsBar.tsx`

- Inline stats instead of 4 separate cards
- Glassmorphism styling
- Theme toggle integrated

---

## Files to Modify


| File                                      | Changes                                   |
| ----------------------------------------- | ----------------------------------------- |
| `src/app/globals.css`                     | Add glassmorphism utilities, gradient bg  |
| `src/app/layout.tsx`                      | Add dark class, ThemeProvider             |
| `src/app/page.tsx`                        | Grid layout, new header design            |
| `src/components/sessions/SessionCard.tsx` | Complete rewrite - expanded, glass design |
| `src/components/sessions/PlayerList.tsx`  | Compact inline styling                    |
| `src/components/sessions/StatsBar.tsx`    | Inline compact version                    |


## New Files


| File                                | Purpose                       |
| ----------------------------------- | ----------------------------- |
| `src/components/theme-toggle.tsx`   | Dark/light mode toggle button |
| `src/components/theme-provider.tsx` | Theme context and persistence |


---

## Color Palette (Dark Mode)

- Background: Deep blue-black gradient (`#0a0a0f` to `#1a1a2e`)
- Glass cards: `rgba(255,255,255,0.03)` with `backdrop-blur(16px)`
- Borders: `rgba(255,255,255,0.08)`
- Accent: Cyan/teal for "In-Game" (`#22d3ee`)
- Warning: Amber for "PreGame" (`#fbbf24`)
- Text: White primary, `rgba(255,255,255,0.6)` muted

---

## Implementation Order

1. Theme provider and toggle (dark mode infrastructure)
2. Glassmorphism CSS utilities
3. Rewrite SessionCard (expanded, glassmorphism)
4. Update page layout (grid)
5. Compact StatsBar redesign
6. Polish and responsive tweaks

