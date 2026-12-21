# Reproduce — System Architecture

## 1. Overview
Reproduce is a multi-tenant bug recording, automated report generation, controlled developer replay, and edge-case form testing (Breaker Engine) platform.

```
┌───────────────────────────┐       ┌──────────────────────────────────┐
│  Chrome / Edge MV3 Ext    │       │  Angular 19+ Web Dashboard       │
│  - Popup & Side Panel     │       │  - Dark-first Linear/Sentry UI   │
│  - Content & Page Scripts │       │  - SignalR Live Collaboration    │
│  - Privacy Redactor       │       │  - Chart.js Interactive BI       │
└─────────────┬─────────────┘       └────────────────┬─────────────────┘
              │ HTTPS + JWT                          │ HTTPS + JWT + WSS
              └──────────────────┬───────────────────┘
                                 ▼
              ┌──────────────────────────────────────┐
              │  ASP.NET Core 8 Web API              │
              │  - Clean Architecture (API/App/Dom/  │
              │    Infrastructure)                   │
              │  - JWT Auth & Tenant Isolation       │
              │  - Auto Report Generator             │
              │  - Playwright Replay Engine          │
              │  - Controlled Breaker Test Runner    │
              │  - SignalR Hub (/hubs/notifications) │
              └──────────────────┬───────────────────┘
                                 │ Npgsql + Service Role HTTP
                                 ▼
              ┌──────────────────────────────────────┐
              │  Supabase Platform                   │
              │  - PostgreSQL + EF Core Migrations   │
              │  - Row Level Security (RLS)          │
              │  - Private Storage Buckets + Signed  │
              │    URLs (Screenshots & Artifacts)    │
              └──────────────────────────────────────┘
```

## 2. Core Workflow (4-Stage Lifecycle)
1. **Capture (Tester)**: Extension records DOM interactions, stable selectors (`data-testid`, `aria-label`, CSS), console/JS errors, network requests/status codes (via page-world `fetch`/`XHR` hook where permitted), viewport, browser/OS, and screenshots—with automatic PII/secret redaction.
2. **Auto-Report (Platform)**: Backend synthesizes session steps, failed API calls, console errors, and environment metadata into a structured bug report with auto-generated title, steps to reproduce, and duplicate detection.
3. **Replay (Developer)**: Developer selects an explicit non-production environment, confirms replay, and executes the captured steps via Playwright against the target app, comparing step-by-step screenshots, console/network errors, and failing step diagnostics.
4. **Breaker Set (QA/Both)**: Controlled edge-case test runner executes safe, non-destructive boundary/validation checks on authorized target forms and categorizes findings (`Passed`, `Failed`, `Warning`, `Security concern`, `Validation issue`).

## 3. Security & Tenant Isolation
- **.NET as Primary Security Boundary**: Angular and the Browser Extension never hold Supabase credentials or database connections.
- **Server-Derived Authorization**: Organization ID, user ID, and role are resolved from verified JWT claims and database membership checks—never trusted from client payloads.
- **Supabase RLS**: Defense-in-depth PostgreSQL Row Level Security policies enforce `organization_id` isolation across all tenant-scoped tables.
- **Private Storage**: Screenshots and session artifacts are stored in private Supabase Storage buckets and served exclusively via short-lived signed URLs after membership authorization.
