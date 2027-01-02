import { test, expect } from '@playwright/test';

test.use({ reducedMotion: 'reduce' });

test('order delivery is discoverable in the home journey and the catalog', async ({ page }) => {
  await page.goto('/');
  for (const id of ['messaging', 'workflow']) {
    const tab = page.locator('#flow-cap-tab-' + id);
    await tab.click();
    await expect(tab).toHaveAttribute('aria-selected', 'true');
  }
  await page.goto('/packages');
  const map = page.getByRole('tablist', { name: 'AstraFlow capability modules' });
  await map.getByRole('tab', { name: /Messaging/i }).click();
  const transport = page.getByRole('button', { name: 'RabbitMQ transport (AstraFlow.Transport)', exact: true });
  await transport.click();
  await expect(transport).toHaveAttribute('aria-pressed', 'true');
  await expect(page.getByRole('tabpanel').filter({ has: transport })).toContainText('RabbitMQ');
  const inventory = new Set<string>();
  for (const tab of await map.getByRole('tab').all()) {
    await tab.click();
    const members = page.getByRole('tabpanel').getByRole('button', { name: /\(AstraFlow(?:[.]|\))/ });
    await expect(members.first()).toBeVisible();
    for (const member of await members.all()) {
      inventory.add((await member.getAttribute('title')) ?? '');
    }
  }
  expect(inventory).not.toContain('');
  expect(inventory.size).toBe(33);
});

test('a reader can move from an order to related documentation', async ({ page }) => {
  await page.goto('/docs');
  await page.getByRole('button', { name: /Deduplicate/ }).click();
  await page.goto('/docs/messaging');
  const next = page.getByRole('navigation', { name: 'Continue by task' });
  await expect(next.getByRole('link')).toHaveCount(2);
  await page.goto('/guides');
  const flow = page.getByRole('tablist', { name: 'AstraFlow learning milestones' });
  await flow.getByRole('tab', { name: /Workflow/i }).click();
  await expect(page.locator('#runway-workbench-panel')).toContainText('AstraFlow.Workflows');
  await page.keyboard.press('End');
  await expect(page.locator('#runway-tab-receipt')).toHaveAttribute('aria-selected', 'true');
});

test('release and contribution paths point to the selected task', async ({ page }) => {
  await page.goto('/changelog');
  const journey = page.locator('section[aria-labelledby="release-journey"]');
  await journey.getByRole('button', { name: 'Publish' }).click();
  await expect(journey.getByRole('link')).toHaveAttribute('href', '/docs/messaging');
  await page.goto('/community');
  const lab = page.locator('section[aria-labelledby="delivery-lab"]');
  await lab.getByRole('button', { name: 'Leader loss' }).click();
  await expect(lab.getByRole('link', { name: /Inspect/ })).toHaveAttribute('href', /verify-rabbitmq-quorum\.sh$/);
});
