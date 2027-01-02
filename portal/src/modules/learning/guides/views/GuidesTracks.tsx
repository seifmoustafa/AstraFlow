'use client';

import { useState, type ReactNode } from 'react';
import { useTranslations } from 'next-intl';
import { HeroStageEntrance } from '@core/motion';
import { Button } from '@core/ui';
import type { PresentedLearningMilestone } from '../data/model';
import { GuidesHeroQuickJump, GuidesKineticRunway } from './GuidesKineticRunway';
import styles from './GuidesKineticRunway.module.css';

interface GuidesTracksProps {
  core: PresentedLearningMilestone[];
  delivery: PresentedLearningMilestone[];
  children: ReactNode;
}

export function GuidesTracks({ core, delivery, children }: GuidesTracksProps) {
  const [track, setTrack] = useState<'core' | 'delivery'>('core');
  const t = useTranslations('learning.guides.page');
  const milestones = track === 'core' ? core : delivery;

  return (
    <>
      <div className={styles.heroHeaderGrid}>
        {children}
        <div className={styles.trackPanel}>
          <div className={styles.trackSwitch} role="group" aria-label={t('chooseTrack')}>
            {(['core', 'delivery'] as const).map((id) => (
              <Button
                key={id}
                type="button"
                aria-pressed={track === id}
                onClick={() => setTrack(id)}
              >
                {t(id)}
              </Button>
            ))}
          </div>
          <HeroStageEntrance>
            <GuidesHeroQuickJump key={track} milestones={milestones} />
          </HeroStageEntrance>
        </div>
      </div>
      <GuidesKineticRunway key={track} milestones={milestones} />
    </>
  );
}
