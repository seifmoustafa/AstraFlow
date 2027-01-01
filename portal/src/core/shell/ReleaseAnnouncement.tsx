'use client';

import { useEffect, useRef } from 'react';
import { useTranslations } from 'next-intl';
import Link from 'next/link';
import { LATEST_PUBLISHED_VERSION } from '@core/config/site-config';
import { Button } from '@core/ui';
import styles from './ReleaseAnnouncement.module.css';

const version: string = '2.7.0';
const storageKey = 'astraflow:announcement:' + version;
// January 1–7 in Cairo. Static pages can outlive this window.
const start = Date.parse('2027-01-01T00:00:00+02:00');
const end = Date.parse('2027-01-08T00:00:00+02:00');

// Decide before the header paints so a returning reader never sees a layout jump.
// Only fixed release constants are interpolated here.
const bootstrap = `(() => {
  const now = Date.now();
  if (now < ${start} || now >= ${end}) return;
  try { if (localStorage.getItem('${storageKey}') === '1') return; } catch {}
  document.getElementById('release-announcement').hidden = false;
})();`;

export function ReleaseAnnouncement() {
  const t = useTranslations('core.announcement');
  const strip = useRef<HTMLElement>(null);
  const dismissed = useRef(false);

  useEffect(() => {
    const element = strip.current;
    if (!element) return;
    let timer: number | undefined;

    const update = () => {
      window.clearTimeout(timer);
      const now = Date.now();
      try {
        if (localStorage.getItem(storageKey) === '1') dismissed.current = true;
      } catch {
        // Private browsing can block storage. Keep dismissal for this visit.
      }
      const visible = !dismissed.current && now >= start && now < end;
      element.hidden = !visible;
      const next = now < start ? start : end;
      if (!dismissed.current && now < end) {
        timer = window.setTimeout(update, Math.min(next - now, 86_400_000));
      }
    };

    update();
    window.addEventListener('pageshow', update);
    window.addEventListener('storage', update);
    document.addEventListener('visibilitychange', update);
    return () => {
      window.clearTimeout(timer);
      window.removeEventListener('pageshow', update);
      window.removeEventListener('storage', update);
      document.removeEventListener('visibilitychange', update);
    };
  }, []);

  function dismiss() {
    dismissed.current = true;
    if (strip.current) strip.current.hidden = true;
    try {
      localStorage.setItem(storageKey, '1');
    } catch {
      // The in-memory dismissal still applies.
    }
    document.querySelector<HTMLElement>('.site-header .brand')?.focus({ preventScroll: true });
  }

  if (LATEST_PUBLISHED_VERSION !== version) return null;

  return (
    <>
      <aside
        id="release-announcement"
        ref={strip}
        className={styles.strip}
        aria-label={t('label')}
        hidden
        suppressHydrationWarning
      >
        <div className={`site-wrap ${styles.row}`}>
          <Link href={`/changelog#v${version}`} className={styles.link} scroll={false}>
            <strong className={styles.title}>
              <span className={styles.signal} aria-hidden="true" />
              {t('title', { version })}
            </strong>
            <span className={styles.detail}>{t('detail')}</span>
            <span className={styles.action}>
              {t('notes')}
              <svg width="16" height="16" viewBox="0 0 16 16" fill="none" aria-hidden="true">
                <path d="M2 8h12m-5-5 5 5-5 5" stroke="currentColor" strokeWidth="1.6" />
              </svg>
            </span>
          </Link>
          <Button type="button" className={styles.close} onClick={dismiss} aria-label={t('dismiss')}>
            <svg width="16" height="16" viewBox="0 0 16 16" fill="none" aria-hidden="true">
              <path d="m3 3 10 10M13 3 3 13" stroke="currentColor" strokeWidth="1.6" />
            </svg>
          </Button>
        </div>
      </aside>
      <script dangerouslySetInnerHTML={{ __html: bootstrap }} />
    </>
  );
}
