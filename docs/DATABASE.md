# Database Architecture (Supabase PostgreSQL)

Reproduce uses **Supabase PostgreSQL** managed via **Entity Framework Core 8** (`Npgsql.EntityFrameworkCore.PostgreSQL`), paired with **Row Level Security (RLS)** and **Supabase Private Storage**.

## Core Tables (27 Entities)
- **Identity & Tenancy**: `users`, `user_preferences`, `user_refresh_tokens`, `organizations`, `organization_members`, `invitations`
- **Projects & Teams**: `projects`, `environments`, `teams`, `team_members`
- **Session Recording**: `browser_sessions`, `session_steps`, `session_screenshots`, `session_network_logs`, `session_console_logs`
- **Bug Management**: `bug_reports`, `bug_attachments`, `bug_comments`, `bug_history`, `bug_assignments`
- **Replay & Breaker Engine**: `replay_runs`, `replay_steps`, `test_suites`, `test_cases`, `test_runs`, `test_results`
- **Collaboration & Governance**: `notifications`, `audit_logs`

## Applying Migrations & RLS to Supabase
1. Set `ConnectionStrings__DefaultConnection` in `.env` or environment variables.
2. Apply EF Core migrations:
   ```bash
   cd backend
   dotnet ef database update --project src/Reproduce.Infrastructure --startup-project src/Reproduce.API
   ```
3. Run `supabase/rls_policies.sql` and `supabase/storage_buckets.sql` in the Supabase SQL Editor.
