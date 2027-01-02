import { useState } from 'react';
import { Button } from '@core/ui';
import Link from 'next/link';
import { useTranslations } from 'next-intl';
import styles from './ReleaseJourney.module.css';

const stops = [
  ['start', 'feature-kit'],
  ['map', 'mapping-upgrades'],
  ['guard', 'request-policies'],
  ['send', 'messaging'],
  ['test', 'http-testing'],
] as const;

export function ReleaseJourney() {
  const t = useTranslations('releases.changelog.journey');
  const [index, select] = useState(0);
  const [active, slug] = stops[index];
  return (
    <section className={styles.journey} aria-labelledby="release-journey">
      <div className="site-wrap">
        <p className="eyebrow">{t('kicker')}</p>
        <h2 id="release-journey">{t('title')}</h2>
        <div className={styles.route}>
          {stops.map(([key], i) => (
            <Button type="button" key={key} aria-pressed={i === index} onClick={() => select(i)}>
              <span aria-hidden="true">0{i + 1}</span>{t(`${key}.name`)}
            </Button>
          ))}
        </div>
        <div className={styles.step} aria-live="polite">
          <code key={active}>{t(`${active}.code`)}</code>
          <p>{t(`${active}.detail`)}</p>
          <Link href={`/docs/${slug}`}>{t('link')} →</Link>
        </div>
      </div>
    </section>
  );
}
