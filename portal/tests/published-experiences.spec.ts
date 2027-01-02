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
  await page.getByRole('button', { name: 'Messaging', exact: true }).first().click();
  await expect(page.getByRole('tab', { name: /RabbitMQ/i }).first()).toBeVisible();
});

test('a reader can move from an order to related documentation', async ({ page }) => {
  await page.goto('/docs');
  await page.getByRole('button', { name: /Deduplicate/ }).click();
  await page.goto('/docs/messaging');
  const next = page.getByRole('navigation', { name: 'Continue by task' });
  await expect(next.getByRole('link')).toHaveCount(2);
  await page.goto('/guides');
  await page.getByRole('button', { name: 'API to receipt', exact: true }).click();
  await expect(page.getByRole('tab', { name: /Workflow/i }).first()).toBeVisible();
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
