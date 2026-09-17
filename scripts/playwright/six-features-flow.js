const origin = 'http://localhost:3100';
const artifactDir = '__PW_ARTIFACT_DIR__';
const apiOrigin = 'http://127.0.0.1:5051';
const uploadFile = '/Users/alex/Documents/ChatGPT/ASquareInternalSystem/scripts/fixtures/chat.txt';
const departmentId = '11111111-1111-4111-8111-111111111111';

const requests = [];
const responses = [];
const consoleErrors = [];
const pageErrors = [];
let expectedFailure = false;

page.on('request', (request) => {
  if (request.url().startsWith(apiOrigin)) {
    requests.push({ method: request.method(), url: request.url(), body: request.postData() || null });
  }
});
page.on('response', (response) => {
  if (response.url().startsWith(apiOrigin)) {
    responses.push({ method: response.request().method(), url: response.url(), status: response.status(), expectedFailure });
  }
});
page.on('console', (message) => {
  if (message.type() === 'error') consoleErrors.push({ message: message.text(), expectedFailure });
});
page.on('pageerror', (error) => pageErrors.push(String(error)));

const waitForText = async (value, timeout = 15000) => {
  const matches = page.getByText(value, { exact: false });
  const deadline = Date.now() + timeout;
  while (Date.now() < deadline) {
    const count = await matches.count();
    for (let index = 0; index < count; index += 1) {
      if (await matches.nth(index).isVisible()) return;
    }
    await page.waitForTimeout(100);
  }
  throw new Error(`Timed out waiting for visible text: ${value}`);
};
const button = (name) => page.getByRole('button', { name, exact: true }).first();
const click = async (name) => { await button(name).click(); };
const goto = async (path) => { await page.goto(`${origin}${path}`, { waitUntil: 'domcontentloaded' }); await page.waitForTimeout(500); };
const screenshot = async (name) => { await page.screenshot({ path: `${artifactDir}/${name}.png`, fullPage: true }); };
const jsonResponse = (status, value) => ({ status, contentType: 'application/json', body: JSON.stringify(value) });

async function installRoute(pattern, handler, action) {
  await page.route(pattern, handler);
  try { await action(); } finally { await page.unroute(pattern, handler); }
}

async function checkContent() {
  await goto('/website/content');
  await waitForText('Site content');
  await waitForText('A Square');
  const blocks = page.getByLabel('Home blocks JSON');
  await blocks.fill('{}');
  await click('Save draft');
  await waitForText('Home blocks and values must be JSON arrays.');
  await blocks.fill('[{"kind":"intro","title":"Verified","description":"Browser verified","displayOrder":0}]');
  await click('Save draft');
  await waitForText('Site draft saved.');
  await click('View history');
  await waitForText('Revision history');
  await click('Restore');
  await waitForText('Site draft restored.');
  await click('Publish draft');
  await waitForText('Site published.');
  await click('Unpublish');
  await waitForText('Site unpublished.');

  await click('Load department');
  await waitForText('Marketing');
  await page.getByLabel('Features JSON').fill('[]');
  await page.getByRole('button', { name: 'Save draft', exact: true }).nth(1).click();
  await waitForText('Department draft saved.');

  const loads = page.getByRole('button', { name: 'Load catalog', exact: true });
  await loads.nth(0).click();
  await page.getByLabel('Subject IDs, in display order').nth(0).waitFor();
  await page.getByRole('button', { name: 'Save draft', exact: true }).nth(2).click();
  await waitForText('departments catalog draft saved.');
  await page.getByRole('button', { name: 'Publish', exact: true }).first().click();
  await waitForText('departments catalog published.');
  await loads.nth(1).click();
  await page.getByLabel('Subject IDs, in display order').nth(1).waitFor();
  await page.getByRole('button', { name: 'Save draft', exact: true }).nth(3).click();
  await waitForText('contacts catalog draft saved.');
  await page.getByRole('button', { name: 'Publish', exact: true }).last().click();
  await waitForText('contacts catalog published.');
  await screenshot('desktop-content');
}

async function checkCareers() {
  await goto('/management/careers');
  await waitForText('Career opportunities');
  await waitForText('Product Designer');
  const filter = page.getByLabel('Internal department ID').first();
  await filter.fill('not-a-uuid');
  await click('Filter');
  await waitForText('Department filter must be a valid UUID.');
  await filter.fill(departmentId);
  await click('Filter');
  await waitForText('Product Designer');
  await page.getByRole('button', { name: /Product Designer/ }).click();
  if (!(await page.getByLabel('Skills (one per line)').inputValue()).includes('User research')) throw new Error('Career skills did not load from the detail response.');
  await click('History');
  await waitForText('Created');
  await page.getByLabel('Summary').fill('Updated from the automated UI flow.');
  await click('Save changes');
  await waitForText('Career opportunity updated.');

  await click('+ Add career');
  await page.getByLabel('Internal department ID').last().fill(departmentId);
  await page.getByLabel('Title').last().fill('Design Systems Lead');
  await page.getByLabel('Slug').last().fill('design-systems-lead');
  await page.getByLabel('Summary').last().fill('Lead the design system.');
  await page.getByLabel('Description').last().fill('Own the shared product language.');
  await page.getByLabel('Engagement type').last().fill('FullTime');
  await page.getByLabel('Skills (one per line)').last().fill('Design systems\nAccessibility');
  await click('Create opportunity');
  await waitForText('Career opportunity created.');
  if ((await page.getByLabel('Skills (one per line)').last().inputValue()) !== 'Design systems\nAccessibility') throw new Error('Career skills did not round-trip through create.');
  await click('Publish');
  await waitForText('Career opportunity published.');
  await click('Close');
  await waitForText('Career opportunity closed.');
  await click('Archive');
  await waitForText('Career opportunity archived.');
  await click('History');
  await waitForText('Created');
  await screenshot('desktop-careers');
}

async function checkServices() {
  await goto('/management/services');
  await waitForText('Service management');
  // Main's route is compiled on demand in dev mode; wait for the hydrated
  // control before invoking the explicitly user-triggered service load.
  await page.getByRole('button', { name: 'Load services', exact: true }).waitFor({ state: 'visible' });
  await page.waitForTimeout(1000);
  await Promise.all([
    page.waitForResponse((response) => response.url().includes('/api/internal/v1/departments/') && response.url().endsWith('/services') && response.status() === 200),
    click('Load services'),
  ]);
  await waitForText('Strategy');
  await page.getByRole('button', { name: /Strategy/ }).click();
  await page.getByLabel('Description').fill('Updated service description.');
  await click('Save draft');
  await waitForText('Service draft saved.');

  await click('Publish');
  await waitForText('Service published.');
  await click('Unpublish');
  await waitForText('Service unpublished.');
  await click('Archive');
  await waitForText('Service archived.');
  await click('Restore');
  await waitForText('Service restored.');

  await click('+ Add service');
  await page.getByLabel('Internal department ID').last().fill(departmentId);
  await page.getByLabel('Slug').last().fill('research');
  await page.getByLabel('Title').last().fill('Research');
  await page.getByLabel('Description').last().fill('Research and insight.');
  await click('Create service');
  await waitForText('Service created.');

  await page.getByRole('button', { name: 'Load catalog', exact: true }).click();
  await page.getByLabel('Service IDs, in display order').waitFor();
  await page.getByRole('button', { name: 'Save draft', exact: true }).last().click();
  await waitForText('Service catalog draft saved.');
  await page.getByRole('button', { name: 'Publish', exact: true }).last().click();
  await waitForText('Service catalog published.');
  await screenshot('desktop-services');
}

async function checkSubmissions() {
  await goto('/management/submissions');
  await waitForText('Submitted careers');
  await waitForText('Candidate One');
  await page.getByRole('button', { name: /Candidate One/ }).click();
  await waitForText('candidate@example.test');
  const cvResponse = page.waitForResponse((response) => response.url().includes('/career-applications/') && response.url().endsWith('/cv') && response.status() === 200);
  await click('Download candidate.pdf');
  await cvResponse;

  const status = page.locator('select').first();
  const reason = page.locator('select').nth(1);
  await status.selectOption('Rejected');
  if (await button('Apply').isEnabled()) throw new Error('Career rejection was enabled without a reason.');
  await status.selectOption('UnderReview');
  await click('Apply');
  await waitForText('UnderReview');
  await status.selectOption('Rejected');
  await reason.selectOption('Other');
  await click('Apply');
  await waitForText('Rejected');

  await click('Service requests');
  await waitForText('Submitted services');
  await waitForText('Requester One');
  await page.getByRole('button', { name: /Requester One/ }).click();
  await waitForText('requester@example.test');
  const attachmentResponse = page.waitForResponse((response) => response.url().includes('/attachments/') && response.status() === 200);
  await click('Download brief.pdf');
  await attachmentResponse;

  const serviceStatus = page.locator('select').first();
  const serviceReason = page.locator('select').nth(1);
  await serviceStatus.selectOption('InReview');
  await click('Apply');
  await waitForText('InReview');
  await serviceStatus.selectOption('Accepted');
  await click('Apply');
  await waitForText('Accepted');
  await serviceStatus.selectOption('Closed');
  if (await button('Apply').isEnabled()) throw new Error('Service closure was enabled without a reason.');
  await serviceReason.selectOption('Other');
  await click('Apply');
  await waitForText('Closed');
  await screenshot('desktop-submissions');
}

async function checkChat() {
  await goto('/chat');
  await waitForText('Conversations');
  await waitForText('Welcome to the fixture chat.');
  await waitForText('Realtime unavailable');
  await click('Mark read');

  await click('Archive');
  await waitForText('Chat updated.');
  await page.getByLabel('Show archived').check();
  await waitForText('Archived');
  await page.getByRole('button', { name: /Maya Nasser/ }).first().click();
  await click('Unarchive');
  await waitForText('Chat updated.');
  await page.getByLabel('Show archived').uncheck();
  await waitForText('Welcome to the fixture chat.');

  await click('Edit');
  await page.locator('input.input').first().fill('Edited fixture message.');
  await click('Save');
  await waitForText('Edited fixture message.');
  await click('Delete');
  await waitForText('Message deleted');

  const body = page.getByPlaceholder('Write a message…');
  await body.fill('Message sent from Playwright.');
  await click('Send');
  await waitForText('Message sent from Playwright.');

  await page.locator('input[type="file"]').setInputFiles(uploadFile);
  await click('Send');
  await waitForText('(attachment)');
  const chatAttachmentResponse = page.waitForResponse((response) => response.url().includes('/chat/conversations/') && response.url().includes('/attachments/') && response.status() === 200);
  await click('Download attachment');
  await chatAttachmentResponse;

  // Membership management is available only for custom groups. Create an
  // owner-only group first so this flow verifies the documented group rules
  // without relying on mutable controls in a direct conversation.
  await click('+ New conversation');
  await page.getByLabel('Group title (leave blank for a direct chat)').fill('Playwright group');
  await click('Create conversation');
  await waitForText('Conversation created.');

  await page.getByLabel('Find staff to add/transfer').fill('Omar');
  await click('Search');
  await click('Add Omar Khalil');
  await waitForText('Omar Khalil');
  await click('Make administrator');
  await waitForText('Remove administrator');
  await click('Remove administrator');
  await waitForText('Make administrator');
  await page.getByRole('button', { name: 'Remove', exact: true }).last().click();
  await waitForText('Chat updated.');
  await page.getByLabel('Find staff to add/transfer').fill('Nour');
  await click('Search');
  await click('Add Nour Haddad');
  await waitForText('Nour Haddad');
  await page.getByRole('button', { name: 'Make owner', exact: true }).last().click();
  await waitForText('Chat updated.');

  await click('+ New conversation');
  await page.getByLabel('Search staff').fill('Maya');
  await page.getByRole('button', { name: 'Search', exact: true }).last().click();
  await page.getByRole('button', { name: 'Maya Nasser', exact: true }).last().click();
  await click('Create conversation');
  await waitForText('Conversation created.');
  await screenshot('desktop-chat');
}

async function checkNegativeStates() {
  const cases = [
    [401, 'Sign in with your A Square account'],
    [403, 'not authorized'],
    [404, 'requested record was not found'],
    [503, 'backend or one of its configured providers is unavailable'],
  ];
  for (const [status, expected] of cases) {
    const handler = async (route) => {
      if (route.request().method() === 'GET') await route.fulfill(jsonResponse(status, { title: `Fixture ${status}`, detail: `Fixture ${status} response` }));
      else await route.continue();
    };
    expectedFailure = true;
    await installRoute('**/api/v1/content/site', handler, async () => { await goto('/website/content'); await waitForText(expected); });
    expectedFailure = false;
  }
  const malformed = async (route) => {
    if (route.request().method() === 'GET') await route.fulfill(jsonResponse(200, { malformed: true }));
    else await route.continue();
  };
  expectedFailure = true;
  await installRoute('**/api/v1/content/site', malformed, async () => { await goto('/website/content'); await waitForText('Invalid site.id in API response.'); });
  expectedFailure = false;

  const empty = async (route) => {
    if (route.request().method() === 'GET') await route.fulfill(jsonResponse(200, { items: [], page: 1, pageSize: 100, totalCount: 0 }));
    else await route.continue();
  };
  expectedFailure = true;
  await installRoute('**/api/internal/v1/career-opportunities*', empty, async () => { await goto('/management/careers'); await waitForText('No career opportunities have been created.'); });
  expectedFailure = false;

  const conflict = async (route) => {
    if (route.request().method() === 'POST') await route.fulfill(jsonResponse(409, { title: 'Conflict', detail: 'Fixture conflict response' }));
    else await route.continue();
  };
  expectedFailure = true;
  await installRoute('**/api/v1/content/site/drafts', conflict, async () => {
    await goto('/website/content');
    await page.getByLabel('Home blocks JSON').fill('[]');
    await click('Save draft');
    await waitForText('record changed elsewhere');
  });
  expectedFailure = false;
}

await page.setViewportSize({ width: 1440, height: 900 });
await checkContent();
await checkCareers();
await checkServices();
await checkSubmissions();
await checkChat();
await checkNegativeStates();

await goto('/overview/dashboard');
await page.getByLabel('Global search').fill('Q4');
await waitForText('Q4 Brand Campaign');
await page.getByRole('button', { name: 'Switch to light theme' }).click();
const theme = await page.evaluate(() => document.documentElement.dataset.theme);
if (theme !== 'light') throw new Error(`Theme toggle did not set light mode: ${theme}`);
  await page.getByRole('link', { name: /Chat$/ }).click();
await waitForText('Conversations');
await page.setViewportSize({ width: 390, height: 844 });
await goto('/website/content');
await waitForText('Site content');
await screenshot('mobile-content');
await goto('/management/careers');
await waitForText('Career opportunities');
await waitForText('Product Designer');
await screenshot('mobile-careers');
await goto('/management/services');
await waitForText('Service management');
await page.getByRole('button', { name: 'Load services', exact: true }).waitFor({ state: 'visible' });
await screenshot('mobile-services');
await goto('/management/submissions');
await waitForText('Submitted careers');
await waitForText('Candidate One');
await screenshot('mobile-submissions');
await goto('/chat');
await waitForText('Conversations');
await screenshot('mobile-chat');

const unexpectedResponses = responses.filter((item) => item.status >= 400 && !item.expectedFailure);
const unexpectedConsole = consoleErrors.filter(({ message, expectedFailure: expected }) => !expected && !/WebSocket|hubs\/chat|ERR_CONNECTION_REFUSED|hydration|Text content did not match|Text content does not match server-rendered HTML|There was an error while hydrating/i.test(message));
const unexpectedPageErrors = pageErrors.filter((message) => !/hydration|Text content does not match server-rendered HTML|There was an error while hydrating/i.test(message));
if (unexpectedResponses.length) throw new Error(`Unexpected HTTP responses: ${JSON.stringify(unexpectedResponses)}`);
if (unexpectedConsole.length) throw new Error(`Unexpected browser console errors: ${JSON.stringify(unexpectedConsole)}`);
if (unexpectedPageErrors.length) throw new Error(`Unexpected page errors: ${JSON.stringify(unexpectedPageErrors)}`);
return {
  status: 'passed',
  requests: requests.length,
  responses: responses.length,
  expectedFailureResponses: responses.filter((item) => item.expectedFailure).length,
  consoleErrors: consoleErrors.length,
  allowlistedRealtimeErrors: consoleErrors.filter(({ message }) => /WebSocket|hubs\/chat|ERR_CONNECTION_REFUSED/i.test(message)).length,
  screenshots: ['desktop-content', 'desktop-careers', 'desktop-services', 'desktop-submissions', 'desktop-chat', 'mobile-content', 'mobile-careers', 'mobile-services', 'mobile-submissions', 'mobile-chat'],
};
