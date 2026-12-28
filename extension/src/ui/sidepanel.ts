const $ = <T extends HTMLElement>(id: string) => document.getElementById(id) as T;

let apiUrl = 'https://ext-u03f.onrender.com/api/v1';
let accessToken: string | null = null;
let refreshToken: string | null = null;
let orgId: string | null = null;
let orgName: string | null = null;
let userName: string | null = null;
let userEmail: string | null = null;
let userRole = 4;
let forceReport = false;
let submittedSessionId: string | null = null;
let activeDetailTab: 'steps' | 'requests' | 'errors' = 'steps';
let latestState: any = null;
let loadedProjects: any[] = [];
let loadedEnvs: any[] = [];

function applyExtensionTheme(pref: string) {
  const resolved = pref === 'system'
    ? (window.matchMedia('(prefers-color-scheme: dark)').matches ? 'dark' : 'light')
    : (pref === 'light' ? 'light' : 'dark');
  document.documentElement.setAttribute('data-theme', resolved);
}

async function initTheme() {
  const stored = await chrome.storage.local.get('reproTheme');
  const pref = (stored.reproTheme as string) || 'dark';
  ($<HTMLSelectElement>('themeSel')).value = pref;
  applyExtensionTheme(pref);
  $('themeSel').onchange = async (e) => {
    const next = (e.target as HTMLSelectElement).value;
    await chrome.storage.local.set({ reproTheme: next });
    applyExtensionTheme(next);
  };
}

async function init() {
  await initTheme();
  const state = await chrome.runtime.sendMessage({ type: 'REPRO_GET_STATE' });
  if (state?.apiUrl) {
    apiUrl = state.apiUrl;
  }
  if (state?.accessToken) {
    accessToken = state.accessToken;
    refreshToken = state.refreshToken || null;
    orgId = state.organizationId;
    orgName = state.orgName || null;
    userName = state.userName || null;
    userEmail = state.userEmail || null;
    userRole = state.userRole ?? 4;
    showRecorder();
    if (!userName || !userEmail) {
      api('/auth/me').then((me: any) => {
        userName = me?.fullName || me?.user?.fullName || userName;
        userEmail = me?.email || me?.user?.email || userEmail;
        orgName = me?.organizations?.find((o: any) => o.id === orgId)?.name || me?.organizations?.[0]?.name || orgName;
        renderProfileHeader();
        chrome.runtime.sendMessage({ type: 'REPRO_SET_AUTH', apiUrl, accessToken, refreshToken, organizationId: orgId, userRole, userName, userEmail, orgName }).catch(() => {});
      }).catch(() => {});
    }
    try {
      await loadProjects();
      syncUI(state);
    } catch {
      await chrome.runtime.sendMessage({ type: 'REPRO_SIGN_OUT' });
      accessToken = null;
      $('recorderCard').style.display = 'none';
      $('authCard').style.display = 'block';
      $('profileBtn').style.display = 'none';
      $('profileMenu').classList.remove('open');
      $('authMsg').textContent = 'Please sign in again to load your projects.';
      $('authMsg').style.display = 'block';
    }
  }
}

async function api(path: string, method = 'GET', body?: unknown) {
  const headers: Record<string, string> = { 'Content-Type': 'application/json' };
  if (accessToken) headers['Authorization'] = `Bearer ${accessToken}`;
  if (orgId) headers['X-Organization-Id'] = orgId;
  const r = await fetch(`${apiUrl}${path}`, { method, headers, body: body ? JSON.stringify(body) : undefined });
  if (r.status === 401 && !path.includes('/auth/login') && !path.includes('/auth/refresh')) {
    if (refreshToken) {
      const refResp = await fetch(`${apiUrl}/auth/refresh`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ refreshToken })
      });
      if (refResp.ok) {
        const refJson = await refResp.json();
        accessToken = refJson.data.accessToken;
        refreshToken = refJson.data.refreshToken;
        await chrome.runtime.sendMessage({ type: 'REPRO_SET_AUTH', apiUrl, accessToken, refreshToken, organizationId: orgId });
        return api(path, method, body);
      }
    }
    await chrome.runtime.sendMessage({ type: 'REPRO_SIGN_OUT' });
    accessToken = null;
    $('recorderCard').style.display = 'none';
    $('authCard').style.display = 'block';
    $('profileBtn').style.display = 'none';
    $('profileMenu').classList.remove('open');
    $('authMsg').textContent = 'Session expired. Please sign in again.';
    $('authMsg').style.display = 'block';
    throw new Error('Session expired');
  }
  const json = await r.json();
  if (!r.ok) throw new Error(json?.message || `HTTP ${r.status}`);
  return json.data;
}

function renderProfileHeader() {
  const roleNames = ['', 'Super Admin', 'Org Admin', 'QA Lead', 'Tester', 'Developer', 'Viewer'];
  const roleLabel = roleNames[userRole] || 'Member';
  const displayName = userName || userEmail?.split('@')[0] || 'User';
  const initials = displayName
    .split(/\s+/)
    .filter(Boolean)
    .slice(0, 2)
    .map(p => p[0].toUpperCase())
    .join('') || 'U';

  $('profileAvatar').textContent = initials;
  $('profileMenuAvatar').textContent = initials;
  $('profileNameShort').textContent = displayName;
  $('profileFullName').textContent = displayName;
  $('profileEmail').textContent = userEmail || 'Signed in';
  $('profileRole').textContent = roleLabel;
  $('profileOrg').textContent = orgName || 'Workspace';
  $('profileBtn').style.display = 'inline-flex';
}

function showRecorder() {
  $('authCard').style.display = 'none';
  $('recorderCard').style.display = 'block';
  renderProfileHeader();
  const roleNames = ['', 'Admin', 'Admin', 'QA Lead', 'Tester', 'Developer', 'Viewer'];
  const rb = $('roleBadge');
  rb.textContent = roleNames[userRole] || 'Member';
  rb.style.display = 'inline-block';
  if (userRole === 5) loadDevAssignedBugs();
  else $('devQueueCard').style.display = 'none';
}

async function loadDevAssignedBugs() {
  try {
    const res = await api('/bugs?assignedToMe=true');
    const card = $('devQueueCard');
    const list = $('devBugsList');
    card.style.display = 'block';
    list.innerHTML = '';
    if (!res.items || res.items.length === 0) {
      list.innerHTML = '<div class="step-chip">No bugs assigned to you yet.</div>';
      return;
    }
    for (const b of res.items.slice(0, 6)) {
      const btn = document.createElement('button');
      btn.className = 'btn btn-sec btn-sm';
      btn.style.textAlign = 'left';
      btn.textContent = `${b.bugKey}: ${b.title}`;
      btn.onclick = () => chrome.tabs.create({ url: `https://kinetixqa.vercel.app/bugs/${b.id}` });
      list.appendChild(btn);
    }
  } catch { /* ignore */ }
}

function hostOf(rawUrl?: string | null): string {
  if (!rawUrl) return '';
  try { return new URL(rawUrl).hostname.toLowerCase(); } catch { return ''; }
}

async function getActiveTabHost(): Promise<string> {
  try {
    const [tab] = await chrome.tabs.query({ active: true, lastFocusedWindow: true });
    if (!tab?.url || /^(chrome|chrome-extension|edge|about):/i.test(tab.url)) return '';
    return hostOf(tab.url);
  } catch { return ''; }
}

async function checkActiveTabUrlMatch(allowAutoSelect = false) {
  const banner = $('urlMatchMsg');
  const tabHost = await getActiveTabHost();
  if (!tabHost || tabHost === 'kinetixqa.vercel.app') {
    banner.style.display = 'none';
    return;
  }

  if (allowAutoSelect && loadedProjects.length > 1) {
    const matchedProj = loadedProjects.find(p => {
      const ph = hostOf(p.baseUrl);
      return ph && (tabHost === ph || tabHost.endsWith('.' + ph) || ph.endsWith('.' + tabHost));
    });
    const sel = $<HTMLSelectElement>('projectSel');
    if (matchedProj && sel.value !== matchedProj.id) {
      sel.value = matchedProj.id;
      await loadEnvs(matchedProj.id);
    }
  }

  const projId = $<HTMLSelectElement>('projectSel').value;
  const envId = $<HTMLSelectElement>('envSel').value;
  const proj = loadedProjects.find(p => p.id === projId);
  const env = loadedEnvs.find(e => e.id === envId) || loadedEnvs[0];
  const expectedUrl = env?.baseUrl || proj?.baseUrl || '';
  const expectedHost = hostOf(expectedUrl);

  if (!expectedHost || tabHost === expectedHost || tabHost.endsWith('.' + expectedHost) || expectedHost.endsWith('.' + tabHost)) {
    banner.style.display = 'none';
    return;
  }

  banner.textContent = `⚠ Active tab (${tabHost}) does not match ${proj?.name || 'selected project'} (${expectedHost}). Switch project or bugs will be filed under ${proj?.name || 'this project'}.`;
  banner.style.display = 'block';
}

async function loadProjects() {
  $('projectsSkeleton').style.display = 'block';
  $('projectsFields').style.display = 'none';
  try {
    const projects = await api('/projects');
    loadedProjects = projects || [];
    const sel = $<HTMLSelectElement>('projectSel');
    sel.innerHTML = '';
    for (const p of loadedProjects) {
      const opt = document.createElement('option');
      opt.value = p.id;
      opt.textContent = `${p.name} (${p.key})`;
      sel.appendChild(opt);
    }
    if (loadedProjects.length > 0) {
      await Promise.all([loadEnvs(loadedProjects[0].id), loadMembers()]);
      await checkActiveTabUrlMatch(true);
    } else {
      await loadMembers();
    }
  } finally {
    $('projectsSkeleton').style.display = 'none';
    $('projectsFields').style.display = 'block';
  }
}

async function loadMembers() {
  if (!orgId) return;
  try {
    const members = await api(`/organizations/${orgId}/members`);
    const sel = $<HTMLSelectElement>('assigneeSel');
    sel.innerHTML = '<option value="">Unassigned</option>';
    for (const m of members) {
      const opt = document.createElement('option');
      opt.value = m.userId;
      opt.textContent = `${m.fullName} (${m.email})`;
      sel.appendChild(opt);
    }
  } catch { /* ignore if member list unavailable */ }
}

async function loadEnvs(projectId: string) {
  const envs = await api(`/environments?projectId=${projectId}`);
  loadedEnvs = envs || [];
  const sel = $<HTMLSelectElement>('envSel');
  sel.innerHTML = '';
  for (const e of loadedEnvs) {
    const opt = document.createElement('option');
    opt.value = e.id;
    opt.textContent = `${e.name} (${e.baseUrl})`;
    sel.appendChild(opt);
  }
  await checkActiveTabUrlMatch(false);
}

function renderDetailList(s: any) {
  if (!s) return;
  $('tabSteps').classList.toggle('active', activeDetailTab === 'steps');
  $('tabRequests').classList.toggle('active', activeDetailTab === 'requests');
  $('tabErrors').classList.toggle('active', activeDetailTab === 'errors');

  const steps: string[] = (s.lastSteps && s.lastSteps.length > 0)
    ? s.lastSteps
    : (s.bufferedSteps || []).map((st: any) => `${st.stepOrder}. ${st.description}`);
  const requests: string[] = s.lastRequests || [];
  const errors: string[] = s.lastErrors || [];

  const items = activeDetailTab === 'steps' ? steps : activeDetailTab === 'requests' ? requests : errors;
  const titles = { steps: 'Recorded Steps', requests: 'Captured Requests', errors: 'Errors & Console Failures' };
  $('timelineTitle').textContent = titles[activeDetailTab];

  const hasAnyData = (s.stepCount || 0) > 0 || (s.networkCount || 0) > 0 || (s.errorCount || 0) > 0 || items.length > 0;
  if (!hasAnyData) {
    $('timelineWrap').style.display = 'none';
    return;
  }

  $('timelineWrap').style.display = 'block';
  const tl = $('timeline');
  tl.innerHTML = '';
  if (items.length === 0) {
    const empty = document.createElement('div');
    empty.className = 'step-chip';
    empty.style.color = 'var(--mut)';
    empty.textContent = `No ${activeDetailTab} captured yet.`;
    tl.appendChild(empty);
    return;
  }

  for (const text of items.slice(-25).reverse()) {
    const div = document.createElement('div');
    div.className = 'step-chip';
    if (activeDetailTab === 'errors') div.style.color = 'var(--bad)';
    div.textContent = text;
    tl.appendChild(div);
  }
}

function syncUI(s: any) {
  latestState = s;
  $('stepCount').textContent = String(s.stepCount || 0);
  $('netCount').textContent = String(s.networkCount || 0);
  $('errCount').textContent = String(s.errorCount || 0);

  const recording = s.state === 'recording' || s.state === 'paused';
  $('startBtn').style.display = recording ? 'none' : 'block';
  $('activeControls').style.display = recording ? 'block' : 'none';
  $('recBadge').style.display = recording ? 'inline-flex' : 'none';
  $('pauseBtn').textContent = s.state === 'paused' ? 'Resume' : 'Pause';

  if (recording && s.startedAtMs) {
    const sec = Math.max(0, Math.floor((Date.now() - s.startedAtMs) / 1000));
    const mm = String(Math.floor(sec / 60)).padStart(2, '0');
    const ss = String(sec % 60).padStart(2, '0');
    $('timer').textContent = `${mm}:${ss}`;
  }

  renderDetailList(s);

  if (s.sessionId && s.state === 'idle') {
    $('reportCard').style.display = 'block';
    const hasErrors = (s.errorCount || 0) > 0;
    $('noErrorNotice').style.display = hasErrors || forceReport ? 'none' : 'block';
    $('reportFields').style.display = hasErrors || forceReport ? 'block' : 'none';
    const errBox = $('errorPreview');
    if (hasErrors) {
      errBox.style.display = 'flex';
      errBox.innerHTML = '';
      for (const errText of (s.lastErrors || []).slice(-8)) {
        const d = document.createElement('div');
        d.className = 'step-chip';
        d.style.color = 'var(--bad)';
        d.textContent = errText;
        errBox.appendChild(d);
      }
    } else {
      errBox.style.display = 'none';
    }
  }
}

$('togglePwdBtn').onclick = () => {
  const pwd = $<HTMLInputElement>('password');
  const isPwd = pwd.type === 'password';
  pwd.type = isPwd ? 'text' : 'password';
  $('togglePwdBtn').textContent = isPwd ? 'Hide' : 'Show';
};

$('loginBtn').onclick = async () => {
  const loginBtn = $<HTMLButtonElement>('loginBtn');
  if (loginBtn.disabled) return;
  const email = $<HTMLInputElement>('email').value.trim();
  const password = $<HTMLInputElement>('password').value;
  $('authMsg').style.display = 'none';
  loginBtn.disabled = true;
  loginBtn.innerHTML = '<span class="ext-spinner"></span>Signing in...';
  try {
    const data = await api('/auth/login', 'POST', { email, password, deviceInfo: 'Reproduce MV3 Extension' });
    accessToken = data.accessToken;
    refreshToken = data.refreshToken;
    orgId = data.organizations?.[0]?.id || null;
    orgName = data.organizations?.[0]?.name || null;
    userName = data.user?.fullName || email.split('@')[0];
    userEmail = data.user?.email || email;
    userRole = data.organizations?.[0]?.role ?? 4;
    await chrome.runtime.sendMessage({
      type: 'REPRO_SET_AUTH',
      apiUrl,
      accessToken,
      refreshToken,
      organizationId: orgId,
      userRole,
      userName,
      userEmail,
      orgName
    });
    showRecorder();
    await loadProjects();
  } catch (err: any) {
    $('authMsg').textContent = err?.message || 'Sign in failed.';
    $('authMsg').style.display = 'block';
  } finally {
    loginBtn.disabled = false;
    loginBtn.textContent = 'Sign In →';
  }
};

$('profileBtn').onclick = (e) => {
  e.stopPropagation();
  $('profileMenu').classList.toggle('open');
};

document.addEventListener('click', (e) => {
  const menu = $('profileMenu');
  const btn = $('profileBtn');
  if (menu.classList.contains('open') && !menu.contains(e.target as Node) && !btn.contains(e.target as Node)) {
    menu.classList.remove('open');
  }
});

$('signOutBtn').onclick = async () => {
  $('profileMenu').classList.remove('open');
  await chrome.runtime.sendMessage({ type: 'REPRO_SIGN_OUT' });
  accessToken = null;
  userName = null;
  userEmail = null;
  orgName = null;
  $('recorderCard').style.display = 'none';
  $('authCard').style.display = 'block';
  $('profileBtn').style.display = 'none';
  $('roleBadge').style.display = 'none';
};

$<HTMLSelectElement>('projectSel').onchange = async e => {
  await loadEnvs((e.target as HTMLSelectElement).value);
};

$<HTMLSelectElement>('envSel').onchange = () => {
  checkActiveTabUrlMatch(false);
};

chrome.tabs?.onActivated?.addListener(() => { checkActiveTabUrlMatch(true); });
chrome.tabs?.onUpdated?.addListener((_id, info) => { if (info.url || info.status === 'complete') checkActiveTabUrlMatch(true); });

async function runFill(mode: 'realistic' | 'tricky') {
  const res = await chrome.runtime.sendMessage({ type: 'REPRO_FILL_FORM', mode });
  const msg = $('fillMsg');
  if (res?.filled > 0) {
    msg.textContent = res.errorDetected
      ? `Filled ${res.filled} field(s) — error detected ("${res.errorDetected}"). Auto-screenshot captured if recording.`
      : `Filled ${res.filled} form field(s) with ${mode} data.`;
    msg.className = res.errorDetected ? 'msg err' : 'msg';
  } else {
    msg.textContent = 'No visible form inputs found on the active tab.';
    msg.className = 'msg';
  }
  msg.style.display = 'block';
}

$('fillRealBtn').onclick = () => runFill('realistic');
$('fillTrickyBtn').onclick = () => runFill('tricky');

$('tabSteps').onclick = () => { activeDetailTab = 'steps'; renderDetailList(latestState); };
$('tabRequests').onclick = () => { activeDetailTab = 'requests'; renderDetailList(latestState); };
$('tabErrors').onclick = () => { activeDetailTab = 'errors'; renderDetailList(latestState); };

$('forceReportBtn').onclick = () => {
  forceReport = true;
  $('noErrorNotice').style.display = 'none';
  $('reportFields').style.display = 'block';
};

let startingRecording = false;
$('startBtn').onclick = async () => {
  const startBtn = $<HTMLButtonElement>('startBtn');
  if (startingRecording || startBtn.disabled || latestState?.state === 'recording') return;
  forceReport = false;
  submittedSessionId = null;
  const genBtn = $<HTMLButtonElement>('genBugBtn');
  genBtn.disabled = false;
  genBtn.textContent = 'Generate & Submit Bug';
  $('statusMsg').style.display = 'none';
  const recMsg = $('recStatusMsg');
  recMsg.style.display = 'none';

  const projectId = $<HTMLSelectElement>('projectSel').value;
  const environmentId = $<HTMLSelectElement>('envSel').value || null;
  if (!projectId) {
    recMsg.className = 'msg err';
    recMsg.textContent = 'No project loaded. Please sign out and sign in again.';
    recMsg.style.display = 'block';
    return;
  }

  startingRecording = true;
  startBtn.disabled = true;
  startBtn.innerHTML = '<span class="ext-spinner"></span>Starting...';
  try {
    const title = $<HTMLInputElement>('sessionTitle').value.trim();
    const res = await chrome.runtime.sendMessage({ type: 'REPRO_START', projectId, environmentId, title });
    if (!res?.ok) {
      recMsg.className = 'msg err';
      recMsg.textContent = res?.error || 'Could not start recording. Please try again.';
      recMsg.style.display = 'block';
      return;
    }
    $('reportCard').style.display = 'none';
    syncUI(await chrome.runtime.sendMessage({ type: 'REPRO_GET_STATE' }));
  } catch (err: any) {
    recMsg.className = 'msg err';
    recMsg.textContent = err?.message || 'Could not start recording.';
    recMsg.style.display = 'block';
  } finally {
    startingRecording = false;
    startBtn.disabled = false;
    startBtn.textContent = 'Start Recording';
  }
};

$('pauseBtn').onclick = async () => {
  const s = await chrome.runtime.sendMessage({ type: 'REPRO_GET_STATE' });
  await chrome.runtime.sendMessage({ type: s.state === 'paused' ? 'REPRO_RESUME' : 'REPRO_PAUSE' });
  syncUI(await chrome.runtime.sendMessage({ type: 'REPRO_GET_STATE' }));
};

$('shotBtn').onclick = async () => {
  await chrome.runtime.sendMessage({ type: 'REPRO_CAPTURE_SCREENSHOT', caption: 'Tester screenshot' });
};

$('addStepBtn').onclick = async () => {
  const input = $<HTMLInputElement>('manualNote');
  if (!input.value.trim()) return;
  await chrome.runtime.sendMessage({ type: 'REPRO_ADD_MANUAL_STEP', description: input.value.trim() });
  input.value = '';
  syncUI(await chrome.runtime.sendMessage({ type: 'REPRO_GET_STATE' }));
};

$('stopBtn').onclick = async () => {
  const stopBtn = $<HTMLButtonElement>('stopBtn');
  if (stopBtn.disabled) return;
  stopBtn.disabled = true;
  stopBtn.innerHTML = '<span class="ext-spinner"></span>Stopping...';
  try {
    await chrome.runtime.sendMessage({ type: 'REPRO_STOP' });
    syncUI(await chrome.runtime.sendMessage({ type: 'REPRO_GET_STATE' }));
    const recMsg = $('recStatusMsg');
    recMsg.className = 'msg';
    recMsg.textContent = 'Recording stopped and saved.';
    recMsg.style.display = 'block';
  } finally {
    stopBtn.disabled = false;
    stopBtn.textContent = 'Stop Recording';
  }
};

$('genBugBtn').onclick = async () => {
  const genBtn = $<HTMLButtonElement>('genBugBtn');
  const msg = $('statusMsg');
  if (genBtn.disabled) return;

  const state = await chrome.runtime.sendMessage({ type: 'REPRO_GET_STATE' });
  if (state?.sessionId && state.sessionId === submittedSessionId) {
    msg.className = 'msg err';
    msg.textContent = 'This session has already been submitted.';
    msg.style.display = 'block';
    return;
  }

  genBtn.disabled = true;
  genBtn.textContent = 'Submitting...';
  try {
    const title = $<HTMLInputElement>('bugTitle').value.trim();
    const assigneeId = $<HTMLSelectElement>('assigneeSel').value || null;
    const res = await chrome.runtime.sendMessage({
      type: 'REPRO_GENERATE_BUG',
      payload: { title: title || undefined, assigneeId }
    });
    if (!res?.ok) throw new Error(res?.error || 'Could not submit bug report.');
    submittedSessionId = state?.sessionId || 'submitted';
    genBtn.textContent = `Submitted ${res.bug.bugKey} ✓`;
    msg.className = 'msg';
    msg.textContent = `Submitted ${res.bug.bugKey}: ${res.bug.title}`;
    msg.style.display = 'block';
  } catch (err: any) {
    genBtn.disabled = false;
    genBtn.textContent = 'Generate & Submit Bug';
    msg.className = 'msg err';
    msg.textContent = err?.message || 'Duplicate or failed submission.';
    msg.style.display = 'block';
  }
};

$('openDashBtn').onclick = () => chrome.tabs.create({ url: 'https://kinetixqa.vercel.app/bugs' });
$('openBreakerBtn').onclick = () => chrome.tabs.create({ url: 'https://kinetixqa.vercel.app/testing' });

window.setInterval(async () => {
  const s = await chrome.runtime.sendMessage({ type: 'REPRO_GET_STATE' });
  if (s?.accessToken) syncUI(s);
}, 1000);

init();
