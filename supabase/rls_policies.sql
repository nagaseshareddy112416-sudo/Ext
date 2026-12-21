-- ==============================================================================
-- REPRODUCE PLATFORM - SUPABASE RLS POLICIES
-- Defense-in-depth multi-tenant isolation at the PostgreSQL layer.
-- Note: The ASP.NET Core API connects with a privileged backend role and
-- enforces tenant isolation in code AND sets `app.current_org_id` / `app.current_user_id`
-- when executing tenant-scoped transactions.
-- ==============================================================================

-- Helper function to read current organization from session setting or JWT claim
CREATE OR REPLACE FUNCTION public.reproduce_current_org_id() RETURNS uuid AS $$
BEGIN
    RETURN NULLIF(current_setting('app.current_org_id', true), '')::uuid;
EXCEPTION WHEN others THEN
    RETURN NULL;
END;
$$ LANGUAGE plpgsql STABLE;

-- Enable RLS on all tenant-scoped tables
ALTER TABLE organizations ENABLE ROW LEVEL SECURITY;
ALTER TABLE organization_members ENABLE ROW LEVEL SECURITY;
ALTER TABLE invitations ENABLE ROW LEVEL SECURITY;
ALTER TABLE projects ENABLE ROW LEVEL SECURITY;
ALTER TABLE environments ENABLE ROW LEVEL SECURITY;
ALTER TABLE teams ENABLE ROW LEVEL SECURITY;
ALTER TABLE team_members ENABLE ROW LEVEL SECURITY;
ALTER TABLE browser_sessions ENABLE ROW LEVEL SECURITY;
ALTER TABLE session_steps ENABLE ROW LEVEL SECURITY;
ALTER TABLE session_screenshots ENABLE ROW LEVEL SECURITY;
ALTER TABLE session_network_logs ENABLE ROW LEVEL SECURITY;
ALTER TABLE session_console_logs ENABLE ROW LEVEL SECURITY;
ALTER TABLE bug_reports ENABLE ROW LEVEL SECURITY;
ALTER TABLE bug_attachments ENABLE ROW LEVEL SECURITY;
ALTER TABLE bug_comments ENABLE ROW LEVEL SECURITY;
ALTER TABLE bug_history ENABLE ROW LEVEL SECURITY;
ALTER TABLE bug_assignments ENABLE ROW LEVEL SECURITY;
ALTER TABLE replay_runs ENABLE ROW LEVEL SECURITY;
ALTER TABLE replay_steps ENABLE ROW LEVEL SECURITY;
ALTER TABLE test_suites ENABLE ROW LEVEL SECURITY;
ALTER TABLE test_cases ENABLE ROW LEVEL SECURITY;
ALTER TABLE test_runs ENABLE ROW LEVEL SECURITY;
ALTER TABLE test_results ENABLE ROW LEVEL SECURITY;
ALTER TABLE notifications ENABLE ROW LEVEL SECURITY;
ALTER TABLE audit_logs ENABLE ROW LEVEL SECURITY;

-- Tenant isolation policies
CREATE POLICY tenant_isolation_organizations ON organizations
    USING (id = public.reproduce_current_org_id());

DO $$
DECLARE
    tbl text;
    tables text[] := ARRAY[
        'organization_members', 'invitations', 'projects', 'environments',
        'teams', 'team_members', 'browser_sessions', 'session_steps',
        'session_screenshots', 'session_network_logs', 'session_console_logs',
        'bug_reports', 'bug_attachments', 'bug_comments', 'bug_history',
        'bug_assignments', 'replay_runs', 'replay_steps', 'test_suites',
        'test_cases', 'test_runs', 'test_results', 'notifications', 'audit_logs'
    ];
BEGIN
    FOREACH tbl IN ARRAY tables LOOP
        EXECUTE format(
            'CREATE POLICY tenant_isolation_%I ON %I USING ("OrganizationId" = public.reproduce_current_org_id()) WITH CHECK ("OrganizationId" = public.reproduce_current_org_id());',
            tbl, tbl
        );
    END LOOP;
END $$;
