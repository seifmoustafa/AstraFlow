'use client';

import { Button } from '@core/ui';
import Link from 'next/link';
import { useState } from 'react';
import { useTranslations } from 'next-intl';
import { GITHUB_URL } from '@core/config/site-config';
import styles from './DeliveryLab.module.css';

const sources = {
  duplicate: 'examples/Messaging/Program.cs',
  restart: 'scripts/verify-rabbitmq-docker.sh',
  election: 'scripts/verify-rabbitmq-quorum.sh',
} as const;
type Scenario = keyof typeof sources;

export function DeliveryLab() {
  const t = useTranslations('community.lab');
  const [selected, select] = useState<Scenario>('duplicate');
  return (
    <section className={styles.lab} aria-labelledby="delivery-lab">
      <div className={`site-wrap ${styles.grid}`}>
        <div>
          <p className="eyebrow">{t('kicker')}</p>
          <h2 id="delivery-lab">{t('title')}</h2>
          <p>{t('intro')}</p>
          <div className={styles.controls}>
            {(Object.keys(sources) as Scenario[]).map(key => (
              <Button key={key} type="button" aria-pressed={selected === key} onClick={() => select(key)}>
                {t(`${key}.name`)}
              </Button>
            ))}
          </div>
        </div>
        <div className={styles.panel} aria-live="polite">
          <ol key={selected}>
            {(t.raw(`${selected}.steps`) as string[]).map(step => <li key={step}>{step}</li>)}
          </ol>
          <p>{t(`${selected}.detail`)}</p>
          <small>{t('report')}</small>
          <div className={styles.controls}>
            <a href={`${GITHUB_URL}/blob/main/${sources[selected]}`}>{t('link')} ↗</a>
            <Link href="/docs/messaging">{t('docs')} →</Link>
          </div>
        </div>
      </div>
    </section>
  );
}
