import { expect, test } from '@playwright/test';
import { LATEST_PUBLISHED_VERSION } from '../src/core/config/site-config';

test.describe('AstraFlow 2.7.0 announcement', () => {
  const release: string = '2.7.0';
  test.skip(LATEST_PUBLISHED_VERSION !== release, 'The announcement belongs to release 2.7.0 only.');

  test('uses one Cairo launch week and expires in an open tab', async ({ page }) => {
    await page.clock.install({ time: new Date('2026-12-31T21:59:00Z') });
    await page.clock.pauseAt(new Date('2026-12-31T21:59:59Z'));
    await page.goto('/docs');
    const strip = page.locator('#release-announcement');
    await expect(strip).toBeAttached();
    await expect(strip).toBeHidden();
    await page.clock.fastForward(1000);
    await expect(strip).toBeVisible();
    await page.clock.fastForward(7 * 86_400_000 - 1000);
    await expect(strip).toBeVisible();
    await page.clock.fastForward(1000);
    await expect(strip).toBeHidden();
    await page.reload();
    await expect(strip).toBeHidden();
    await expect(page.locator('.site-header')).toBeInViewport();
  });

  test('release notes, keyboard dismissal and remembered preference', async ({ page }) => {
    await page.clock.setFixedTime(new Date('2027-01-04T10:00:00Z'));
    await page.goto('/');
    const strip = page.getByRole('complementary', { name: 'Release announcement' });
    await expect(strip).toHaveCount(1);
    await expect(strip).toContainText('AstraFlow 2.7.0 is live');
    await expect(page.locator('main')).not.toContainText('New in 2.7.0');
    await strip.getByRole('link', { name: /Release notes/ }).click();
    await expect(page).toHaveURL(/\/changelog#v2\.7\.0$/);
    await expect(page.locator('article[id="v2.7.0"]')).toBeVisible();
    await page.goto('/packages');
    const close = strip.getByRole('button', { name: 'Dismiss release announcement' });
    await close.focus();
    await close.press('Enter');
    await expect(strip).toBeHidden();
    await expect(page.locator('.site-header .brand')).toBeFocused();
    await page.goto('/guides');
    await expect(strip).toBeHidden();
    await page.reload();
    await expect(strip).toBeHidden();
  });

  test('fits a narrow screen, scrolls away and dismisses with storage blocked', async ({ page }) => {
    await page.setViewportSize({ width: 320, height: 640 });
    await page.emulateMedia({ reducedMotion: 'reduce' });
    await page.clock.setFixedTime(new Date('2027-01-07T21:00:00Z'));
    await page.addInitScript(() => {
      Object.defineProperty(window, 'localStorage', {
        get() { throw new DOMException('Blocked', 'SecurityError'); },
      });
    });
    await page.goto('/docs/messaging');
    const strip = page.locator('#release-announcement');
    await expect(strip).toBeVisible();
    await expect(strip.getByText(/Native messaging, API starters/)).toBeHidden();
    expect(await strip.evaluate((el) => el.scrollWidth <= el.clientWidth)).toBe(true);
    await page.evaluate(() => window.scrollTo(0, 500));
    await expect(strip).not.toBeInViewport();
    await expect(page.locator('.site-header')).toBeInViewport();
    await strip.getByRole('button').click();
    await expect(strip).toBeHidden();
  });
});
