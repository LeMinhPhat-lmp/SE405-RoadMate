# RoadMate Admin Web

Standalone **React Admin + TypeScript + Vite** administration portal for RoadMate.

## Features
- **Dashboard:** Real-time overview metrics (users, trips, groups, open & critical SOS/Crash alerts), 7-day activity chart, live open safety alerts list, and recent audit trail.
- **User Management:** Search/filter riders, inspect activity totals, promote/demote `admin` role (with self-demotion and last-admin protection), and ban/unban accounts with reason logging.
- **Safety Alerts Monitoring:** Filter open/critical alerts (`sos`, `crash`, `idle`, `lateReturn`, `lostSignal`), open GPS coordinates in Google Maps, and resolve/cancel alerts as `admin`.
- **Content Moderation:** Inspect, force-unpublish, soft-delete, and restore Trips; force-close, soft-delete, and restore Groups; remove abusive Comments.
- **Admin Audit Logs:** Immutable trail of every administrative action with actor, target, summary, and JSON metadata.
- **Dual Auth Mode:** Supports local **Dev Auth** (`Auth:UseDevAuth=true`) and production **Firebase Auth** (Email/Password + ID Token).

## Quick Start

1. Start the RoadMate backend (Development mode has `Auth:UseDevAuth=true` and automatically seeds `dev-admin` / `admin@dev.local` as Admin on startup):
   ```bash
   # Via Docker Compose (listens on http://localhost:8080):
   cd backend && docker compose up --build

   # Or directly via .NET CLI (listens on http://localhost:5027):
   cd backend/src/RoadMate && dotnet run
   ```
2. Configure environment variables:
   ```bash
   cd frontend/admin-web
   cp .env.example .env
   ```
3. Install dependencies and start the dev server:
   ```bash
   npm install
   npm run dev
   ```
4. Open `http://localhost:5173` and sign in with the **Dev Auth** tab (`dev-admin` / `admin@dev.local`) or switch to **Firebase Auth** after setting `VITE_FIREBASE_*`.

## Production Bootstrap (Backend)

Seed initial administrators via environment variables or `appsettings.json`:

```json
"Admin": {
  "BootstrapEmails": ["admin@your-domain.com"],
  "BootstrapFirebaseUids": ["your-firebase-uid"],
  "SyncFirebaseCustomClaims": true
}
```

Also ensure the web admin origin is listed in backend `Cors:AllowedOrigins`.

## Scripts

- `npm run dev` — Start Vite dev server on port 5173
- `npm run typecheck` — Run TypeScript strict type checking
- `npm run build` — Typecheck and build production bundle
- `npm test` — Run Vitest unit tests
