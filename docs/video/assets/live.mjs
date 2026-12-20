// Real pages only. Hide identifying data before capturing, without changing the underlying records.
export async function visit(page, path) {
  await page.emulateMedia({ colorScheme: 'dark' });
  await page.goto(new URL(path, 'https://tutti.local').href);
  await page.locator('main').first().waitFor();
  await ready(page);
  // Names also occur in sentences (consent, join-code warning and field help).
  if (page.url().startsWith('https://tutti.local/')) await page.evaluate(async () => {
    const factory = await (await fetch('/api/factory')).json();
    if (!factory.name) throw new Error('Expected a joined factory');
    const walker = document.createTreeWalker(document.body, NodeFilter.SHOW_TEXT);
    while (walker.nextNode()) {
      const t = walker.currentNode;
      if (t.data.includes(factory.name)) t.data = t.data.replaceAll(factory.name, '••••');
    }
  });
  const privateFields = `
    .topbar__factory-name, .network-ring__name, .computers-table__name, .job-list__title,
    .job-list__computer, .job-list__sub, .activity-feed__text, .activity-feed__who,
    .agent-check__detail, .join-code__value, .settings .facts__value:not(:has(.settings__version)),
    .address-field__value, .network__fallback, .certificate .facts__value,
    .certificate__fingerprint-value, .job-detail__title, .job-detail__id,
    .job-detail__history-text, .job-detail__prompt-text, .output-log__text,
    .job-detail__column .facts__value, .output-log__meta, .settings input:not([type=number])`;
  await page.locator(privateFields).evaluateAll(fields => {
    for (const field of fields) {
      if (field.matches('.job-detail__column .facts__value') &&
          ['Attempt', 'Took', 'Exit code'].includes(field.previousElementSibling?.innerText)) continue;
      if (field.matches('.settings input') && !field.value) continue;
      field.style.fill = 'transparent';
      field.style.setProperty('color', 'transparent', 'important');
      field.style.backgroundColor = '#78768155';
      for (const child of field.children) child.style.visibility = 'hidden';
    }
  });
}

export async function ready(page) {
  await page.evaluate(() => document.fonts.ready);
  await page.waitForTimeout(600); // let the drawer or dialog settle
}

// Select a small area of the installed UI for a legible close-up. Drafts are never submitted.
export function record(...names) {
  return async ({ page, save }) => {
    page.setDefaultTimeout(10000);
    const shot = (name, selector) => save(name, page.locator(selector).first());
    const need = (...keys) => keys.some(k => names.includes(k));
    if (need('computers', 'jobs', 'tabs', 'draft', 'needs', 'attempts', 'after', 'prompt', 'empty', 'kinds')) {
      await visit(page, '/jobs');
      if (need('computers')) await shot('computers', 'section.panel');
      if (need('jobs')) await shot('jobs', '.job-list__row');
      if (need('tabs')) await shot('tabs', '.status-tabs');
      if (need('kinds')) await shot('kinds', '.job-filters');
      if (need('empty')) {
        await page.locator('.job-filters__search input').fill('no-matching-demo-job');
        await ready(page);
        await save('empty', page.locator('section.panel').nth(1));
      }
      if (need('draft', 'needs', 'attempts', 'after', 'prompt')) {
        await page.getByRole('button', { name: /new job/i }).first().click();
        await ready(page);
        await page.locator('.new-job input').first().fill('Review the export');
        await page.locator('.new-job textarea').fill('Read the export tests. List any missing cases and explain why they matter.');
        if (need('prompt')) await shot('prompt', '.new-job .field:has(textarea)');
        if (need('after')) await shot('after', '.new-job .field:has(tutti-job-picker)');
        if (need('attempts')) await shot('attempts', '.new-job .form-row:has(.form-row__inline)');
        if (need('needs', 'draft')) {
          const field = page.locator('.new-job .tag-input__field');
          await field.fill('agent:codex');
          await field.press('Enter');
          await field.blur();
          await ready(page);
          if (need('needs')) await shot('needs', '.new-job .field:has(tutti-tag-input)');
          if (need('draft')) await shot('draft', '.dialog__panel');
        }
      }
    }
    if (need('factory', 'agents', 'slots', 'kindsAllowed', 'accept', 'version', 'settings', 'leave')) {
      await visit(page, '/settings');
      await page.locator('.settings__version').waitFor();
      if (need('settings')) await shot('settings', '.drawer__panel');
      if (need('slots')) await shot('slots', '.settings .field:has([aria-label="Jobs at the same time"])');
      if (need('kindsAllowed')) await shot('kindsAllowed', '.settings .field:has(tutti-toggle-tags)');
      if (need('accept')) await shot('accept', '.settings .setting-row');
      if (need('version')) await shot('version', '.drawer__section:has(.settings__version)');
      if (need('agents')) await shot('agents', '.drawer__section:has(.agent-check)');
      if (need('factory')) await shot('factory', '.drawer__section:has(.settings__factory-actions)');
      if (need('leave')) await shot('leave', '.settings__factory-actions');
    }
    if (need('status', 'attempt', 'output', 'callback', 'schema', 'history')) {
      await visit(page, '/jobs');
      const id = await page.evaluate(async () => (await (await fetch('/api/jobs')).json()).items.findLast(j => j.status === 'Succeeded')?.jobId);
      if (!id) throw new Error('Need a completed job for this shot');
      await visit(page, '/jobs/' + id);
      if (need('status')) await shot('status', '.job-detail__eyebrow');
      if (need('attempt')) await shot('attempt', '#job-facts-title + dl');
      if (need('history')) await shot('history', '.job-detail__history');
      if (need('output')) await shot('output', '.output-log');
      if (need('callback')) await shot('callback', '.callback-status__section');
      if (need('schema')) await shot('schema', '.schema-check__section');
    }
    if (need('clients','client')) {
      await visit(page, '/settings/clients');
      if (need('clients')) await shot('clients', '.settings-layout__actions');
      if (need('client')) {
        await page.getByRole('button', { name: 'New client' }).first().click();
        await page.locator('#new-client-form input').fill('Build script');
        await ready(page);
        await shot('client', '.dialog__panel');
      }
    }
    if (need('access', 'trust', 'address', 'certificate')) {
      await visit(page, '/settings/network');
      for (const [name, selector] of Object.entries({access: '.access-list', trust: '.trust__tabs', address: '.address-field', certificate: '.certificate__actions'}))
        if (need(name)) await shot(name, selector);
    }
    if (need('rail','issue','filters')) {
      await visit(page, 'https://issues.tutti.local/');
      await page.locator('#search').fill('Codex');
      await page.locator('#issue-list').getByText(/Support Codex CLI/).first().click();
      await ready(page);
      await shot('rail', '.rail__head');
      await shot('issue', '#viewer h1');
      await shot('filters', '.toolbar');
    }
  };
}
