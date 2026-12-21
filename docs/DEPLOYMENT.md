# Production Deployment Guide

## 1. Supabase Setup
1. Create a Supabase project.
2. Copy the PostgreSQL connection string, `SUPABASE_URL`, and `SUPABASE_SERVICE_ROLE_KEY` (keep `SERVICE_ROLE_KEY` strictly on the ASP.NET Core backend).
3. Run EF Core migrations (`dotnet ef database update`) and apply `supabase/rls_policies.sql` + `supabase/storage_buckets.sql`.

## 2. ASP.NET Core 8 Backend
```bash
cd backend
dotnet publish src/Reproduce.API -c Release -o ./publish
# Install Playwright Chromium binaries on the host for Developer Replay & Breaker Engine:
pwsh ./publish/playwright.ps1 install chromium
```
Configure environment variables from `.env.example` in your container/hosting provider.

## 3. Angular 19 Frontend
```bash
cd frontend
npm ci
npm run build
```
Serve `frontend/dist/reproduce-web/browser` behind Nginx/CDN with `/api` and `/hubs` proxied to the ASP.NET Core backend.
