// The Tutti jobs example: connect with a token, send a job, follow it live with EventSource, cancel it, and find your
// jobs again after a reload. Plain JavaScript, no framework. The address and token stay in sessionStorage: in this tab
// only, until it is closed. Serve this folder from an address that Tutti allows for the token (Clients & network, the
// client's Allowed web origins), such as http://192.168.1.30:5173 on your computer.
'use strict';

const $ = (selector) => document.querySelector(selector);
const ui = {
  notice: $('.notice'),
  connectForm: $('.connect__form'),
  address: $('#address'),
  token: $('#token'),
  forget: $('.connect__forget'),
  who: $('.connect__who'),
  send: $('.send'),
  sendForm: $('.send__form'),
  prompt: $('#prompt'),
  job: $('.job'),
  jobTitle: $('.job__title'),
  jobStatus: $('.job__status'),
  jobNote: $('.job__note'),
  lines: $('.job__lines'),
  resultHeading: $('.job__result-heading'),
  result: $('.job__result'),
  cancel: $('.job__cancel'),
  jobs: $('.jobs'),
  jobsList: $('.jobs__list'),
  jobsEmpty: $('.jobs__empty'),
};
const ENDED = ['Succeeded', 'Failed', 'Cancelled'];

let settings = null; // { url, token }
let current = null;  // the job on show: { id, source }

function showNotice(message) {
  ui.notice.textContent = message || '';
  ui.notice.hidden = !message;
}

/** Calls Tutti with the token; throws an Error whose message can be shown as it is. */
async function call(path, { method = 'GET', body, headers = {} } = {}) {
  let response;
  try {
    response = await fetch(settings.url + path, {
      method,
      headers: { Authorization: `Bearer ${settings.token}`, ...(body ? { 'Content-Type': 'application/json' } : {}), ...headers },
      body: body ? JSON.stringify(body) : undefined,
    });
  } catch {
    // The browser hides why: Tutti unreachable, its certificate not trusted, or this page's address not allowed.
    throw new Error(`Tutti did not answer at ${settings.url}. Check the address, that this device trusts Tutti's certificate, `
      + `and that ${location.origin} is an allowed web origin for this token in Tutti, under Clients & network.`);
  }
  if (!response.ok) {
    let problem = {};
    try { problem = await response.json(); } catch { /* not JSON */ }
    throw new Error(problem.detail || problem.title || `Tutti answered ${response.status}.`);
  }
  return response.status === 204 ? null : response.json();
}

/** An Idempotency-Key. crypto.randomUUID needs https or localhost; getRandomValues works on any address. */
function newKey() {
  if (crypto.randomUUID) return crypto.randomUUID();
  return [...crypto.getRandomValues(new Uint8Array(16))].map((b) => b.toString(16).padStart(2, '0')).join('');
}

async function connect(url, token) {
  settings = { url: url.trim().replace(/\/+$/, ''), token: token.trim() };
  const client = await call('/api/client');
  sessionStorage.setItem('tutti.url', settings.url);
  sessionStorage.setItem('tutti.token', settings.token);
  ui.who.textContent = `Signed in as ${client.name}`;
  ui.forget.hidden = false;
  ui.send.hidden = false;
  ui.jobs.hidden = false;
  await loadJobs();
}

function setStatus(status, waiting) {
  ui.jobStatus.textContent = status;
  ui.jobStatus.className = `status job__status status--${status.toLowerCase()}`;
  ui.jobNote.textContent = waiting?.message ?? '';
  ui.cancel.hidden = ENDED.includes(status);
}

function showResult(result) {
  const output = result?.output;
  const text = typeof output === 'string' ? output
    : output !== undefined && output !== null ? JSON.stringify(output, null, 2) : result?.summary ?? '';
  ui.result.textContent = text;
  ui.result.hidden = ui.resultHeading.hidden = !result;
}

function render(job) {
  ui.jobTitle.textContent = job.draft.title;
  setStatus(job.status, job.waiting);
  if (job.status === 'Failed') ui.jobNote.textContent = `The job failed: ${job.result?.summary ?? ''}`;
  showResult(job.result);
}

function addLine(text) {
  const line = document.createElement('div');
  line.className = 'job__line';
  line.textContent = text;
  ui.lines.append(line);
  ui.lines.scrollTop = ui.lines.scrollHeight;
}

/**
 * Follows the job's event stream. EventSource connects again by itself after a drop and sends Last-Event-ID, so Tutti
 * sends only what came after: every line shows once. The token goes in the address, as EventSource sends no headers.
 */
function follow(id) {
  const source = new EventSource(`${settings.url}/api/jobs/${id}/events?access_token=${encodeURIComponent(settings.token)}`);
  current.source = source;
  const mine = () => current?.source === source;
  source.addEventListener('open', () => { if (mine() && ui.jobNote.textContent === 'Reconnecting…') ui.jobNote.textContent = ''; });
  source.addEventListener('status', (event) => {
    if (!mine()) return;
    const status = JSON.parse(event.data);
    setStatus(status.status, status.waiting);
    if (status.result) showResult(status.result);
  });
  source.addEventListener('output', (event) => { if (mine()) addLine(JSON.parse(event.data).line); });
  source.addEventListener('reset', () => { if (mine()) ui.lines.replaceChildren(); }); // it starts again from the beginning
  source.addEventListener('end', async () => {
    source.close(); // or EventSource would connect again
    if (!mine()) return;
    try {
      render(await call(`/api/jobs/${id}`));
      await loadJobs();
    } catch (error) {
      showNotice(error.message);
    }
  });
  source.addEventListener('error', () => {
    if (!mine()) return;
    ui.jobNote.textContent = source.readyState === EventSource.CLOSED ? 'Lost the live view. Open the job again to retry.' : 'Reconnecting…';
  });
}

async function open(id) {
  current?.source?.close();
  current = { id, source: null };
  const job = await call(`/api/jobs/${id}`);
  if (current?.id !== id) return;
  ui.lines.replaceChildren();
  render(job);
  ui.job.hidden = false;
  follow(id); // an ended job's stream gives its lines, then end
  markCurrent();
}

function markCurrent() {
  for (const button of ui.jobsList.querySelectorAll('.jobs__open')) {
    const isCurrent = button.dataset.id === current?.id;
    button.classList.toggle('jobs__open--current', isCurrent);
    if (isCurrent) button.setAttribute('aria-current', 'true');
    else button.removeAttribute('aria-current');
  }
}

async function loadJobs() {
  const page = await call('/api/jobs?limit=20');
  ui.jobsList.replaceChildren(...page.items.map((job) => {
    const item = document.createElement('li');
    item.className = 'jobs__item';
    const button = document.createElement('button');
    button.type = 'button';
    button.className = 'jobs__open';
    button.dataset.id = job.jobId;
    const title = document.createElement('span');
    title.className = 'jobs__title';
    title.textContent = job.title;
    const status = document.createElement('span');
    status.className = `status jobs__status status--${job.status.toLowerCase()}`;
    status.textContent = job.status;
    button.append(title, status);
    button.addEventListener('click', () => open(job.jobId).catch((error) => showNotice(error.message)));
    item.append(button);
    return item;
  }));
  ui.jobsEmpty.hidden = page.items.length > 0;
  markCurrent();
}

/** Runs a form's work with its button busy, and shows what went wrong. */
async function busy(form, work) {
  const button = form.querySelector('button[type="submit"]');
  button.disabled = true;
  showNotice('');
  try {
    await work();
  } catch (error) {
    showNotice(error.message);
  } finally {
    button.disabled = false;
  }
}

ui.connectForm.addEventListener('submit', (event) => {
  event.preventDefault();
  busy(ui.connectForm, () => connect(ui.address.value, ui.token.value));
});

ui.forget.addEventListener('click', () => {
  sessionStorage.removeItem('tutti.url');
  sessionStorage.removeItem('tutti.token');
  location.reload();
});

ui.sendForm.addEventListener('submit', (event) => {
  event.preventDefault();
  busy(ui.sendForm, async () => {
    const prompt = ui.prompt.value.trim();
    const draft = { kind: 'custom', title: prompt.split('\n')[0].slice(0, 200), prompt };
    // One key per job: if the answer is lost and the person sends again, Tutti gives back the same job.
    const key = ui.sendForm.dataset.key || (ui.sendForm.dataset.key = newKey());
    const { jobId } = await call('/api/jobs', { method: 'POST', body: draft, headers: { 'Idempotency-Key': key } });
    delete ui.sendForm.dataset.key;
    ui.prompt.value = '';
    await loadJobs();
    await open(jobId);
  });
});

ui.prompt.addEventListener('input', () => { delete ui.sendForm.dataset.key; }); // a new prompt is a new job

ui.cancel.addEventListener('click', async () => {
  ui.cancel.disabled = true;
  try {
    const answer = await call(`/api/jobs/${current.id}/cancel`, { method: 'POST' });
    setStatus(answer.status);
    await loadJobs();
  } catch (error) {
    showNotice(error.message);
  } finally {
    ui.cancel.disabled = false;
  }
});

// After a reload, sign in again from this tab's sessionStorage and list the jobs.
const saved = { url: sessionStorage.getItem('tutti.url'), token: sessionStorage.getItem('tutti.token') };
if (saved.url && saved.token) {
  ui.address.value = saved.url;
  ui.token.value = saved.token;
  connect(saved.url, saved.token).catch((error) => showNotice(error.message));
}
