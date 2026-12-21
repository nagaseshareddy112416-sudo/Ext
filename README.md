# Reproduce — Bug Recording, Reproduction & QA Automation Platform

Reproduce is an enterprise-grade developer and QA collaboration platform for recording browser bugs, auto-generating structured reproduction reports, replaying tester sessions with Playwright, and running controlled edge-case form tests (Breaker Engine).

## Repository Structure
- `backend/` — ASP.NET Core 8 Web API (Clean Architecture: Domain, Application, Infrastructure, API) + Unit & Integration Tests
- `frontend/` — Angular 19+ Dark-First SaaS Dashboard with SignalR & Chart.js
- `extension/` — Chrome & Microsoft Edge Manifest V3 Extension (Angular UI + TypeScript Service Worker & Content Scripts)
- `supabase/` — PostgreSQL initial schema, Row Level Security (RLS) policies, and Storage bucket setup
- `docs/` — Architecture, Database, API, Extension Installation, and Production Deployment guides

## Quick Start
1. Copy `.env.example` to `.env` and fill in your Supabase PostgreSQL & Storage credentials.
2. See [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) and [docs/DEPLOYMENT.md](docs/DEPLOYMENT.md) for full setup instructions.
