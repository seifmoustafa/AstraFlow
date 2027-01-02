'use client';
import { Button } from '@core/ui';

import {
  useCallback,
  useEffect,
  useMemo,
  useRef,
  useState,
  type KeyboardEvent,
} from 'react';
import Link from 'next/link';
import { useTranslations } from 'next-intl';
import { motion } from 'motion/react';
import type { PresentedLearningMilestone } from '@modules/learning/guides';
import {
  LATEST_PUBLISHED_VERSION,
} from '@core/config/site-config';
import { scrollToElementOrHash } from '@core/motion';
import {
  createCamera,
  createFacingPredicate,
  createIsoPlateGeometry,
  fitCamera,
  ISO_PRISM_PALETTES,
  open,
  projectCamera,
  seg,
  useReducedMotionSafe,
  useViewportActivity,
  WARM_FOREST_PALETTE,
  type IsoPlateGeometry,
  type IsoPrismVariant,
  type Point3,
} from '@core/hairline';
import styles from './GuidesKineticRunway.module.css';

export const GUIDES_SELECT_EVENT = 'astraflow:select-milestone';
export const GUIDES_ACTIVE_EVENT = 'astraflow:active-milestone';

export interface GuidesSelectEventDetail {
  index: number;
}

export function dispatchGuidesSelectEvent(index: number) {
  if (typeof window === 'undefined') return;
  window.dispatchEvent(
    new CustomEvent<GuidesSelectEventDetail>(GUIDES_SELECT_EVENT, {
      detail: { index },
    }),
  );
}

function dispatchGuidesActiveEvent(index: number) {
  if (typeof window === 'undefined') return;
  window.dispatchEvent(
    new CustomEvent<GuidesSelectEventDetail>(GUIDES_ACTIVE_EVENT, {
      detail: { index },
    }),
  );
}

const STATION_CUE_KEYS = [
  'cueContracts',
  'cuePipelines',
  'cueProjections',
  'cueGenerators',
  'cueTelemetry',
  'cueTesting',
] as const;

const STATION_COORDS = [
  { svgX: 80, svgY: 288.8, groundY: 360 },
  { svgX: 246, svgY: 248.5, groundY: 360 },
  { svgX: 412, svgY: 208.2, groundY: 360 },
  { svgX: 578, svgY: 168.0, groundY: 360 },
  { svgX: 744, svgY: 127.7, groundY: 360 },
  { svgX: 910, svgY: 87.4, groundY: 360 },
] as const;

// Smooth ascending S-curve trace linking (8%, 76%) through (91%, 23%) in 1000x380 coordinates
const RUNWAY_ROUTE_PATH =
  'M 80 288.8 C 145 294 182 241 246 248.5 C 310 256 348 202 412 208.2 C 476 214 514 163 578 168.0 C 642 173 680 123 744 127.7 C 808 132 845 87.4 910 87.4';

const STATION_POS_CLASSES = [
  styles.stationPos0,
  styles.stationPos1,
  styles.stationPos2,
  styles.stationPos3,
  styles.stationPos4,
  styles.stationPos5,
] as const;

export interface GuidesHeroQuickJumpProps {
  milestones: Pick<
    PresentedLearningMilestone,
    'id' | 'stepNumber' | 'shortTitle'
  >[];
}

export function GuidesHeroQuickJump({ milestones }: GuidesHeroQuickJumpProps) {
  const t = useTranslations('learning.guides.runway');
  const [syncedIndex, setSyncedIndex] = useState(0);

  useEffect(() => {
    const onActiveChange = (event: Event) => {
      const custom = event as CustomEvent<GuidesSelectEventDetail>;
      if (typeof custom.detail?.index === 'number') {
        setSyncedIndex(custom.detail.index);
      }
    };
    const onSelectChange = (event: Event) => {
      const custom = event as CustomEvent<GuidesSelectEventDetail>;
      if (typeof custom.detail?.index === 'number') {
        setSyncedIndex(custom.detail.index);
      }
    };
    window.addEventListener(GUIDES_ACTIVE_EVENT, onActiveChange);
    window.addEventListener(GUIDES_SELECT_EVENT, onSelectChange);
    return () => {
      window.removeEventListener(GUIDES_ACTIVE_EVENT, onActiveChange);
      window.removeEventListener(GUIDES_SELECT_EVENT, onSelectChange);
    };
  }, []);

  const currentStep = milestones[syncedIndex]?.stepNumber ?? '01';
  const totalCount = String(milestones.length).padStart(2, '0');

  return (
    <div className={styles.curriculumCard}>
      <div className={styles.curriculumHead}>
        <span className={styles.curriculumTitle}>
          <span className={styles.curriculumDot} aria-hidden="true" />
          {t('curriculumTitle')}
        </span>
        <span className={styles.curriculumCounter}>
          {t('curriculumCounter', { current: currentStep, total: totalCount })}
        </span>
      </div>

      <div
        className={styles.quickJumpMatrix}
        role="group"
        aria-label={t('quickJumpAria')}
      >
        {milestones.map((m, idx) => {
          const isActive = idx === syncedIndex;
          return (
            <Button
              key={m.id}
              type="button"
              aria-pressed={isActive}
              className={`${styles.quickJumpBtn}${
                isActive ? ` ${styles.quickJumpBtnActive}` : ''
              }`}
              onClick={() => {
                setSyncedIndex(idx);
                dispatchGuidesSelectEvent(idx);
                scrollToElementOrHash('guides-runway');
              }}
            >
              <span className={styles.quickJumpTop}>
                <span className={styles.quickJumpIndex}>{m.stepNumber}</span>
                <span className={styles.quickJumpArrow} aria-hidden="true">
                  ↘
                </span>
              </span>
              <span className={styles.quickJumpLabel}>{m.shortTitle}</span>
            </Button>
          );
        })}
      </div>
    </div>
  );
}

interface LocalCheckSpec {
  command: string;
}

const LOCAL_CHECKS: Record<string, LocalCheckSpec> = {
  starter: { command: 'dotnet test tests/AstraFlow.Features.Tests -c Release' },
  endpoint: { command: 'dotnet test tests/AstraFlow.Testing.AspNetCore.Tests -c Release' },
  publish: { command: 'dotnet test tests/AstraFlow.Messaging.Tests -c Release' },
  transport: { command: 'dotnet test tests/AstraFlow.Transport.Tests -c Release' },
  workflow: { command: 'dotnet test tests/AstraFlow.Workflows.Tests -c Release' },
  receipt: { command: 'dotnet test tests/AstraFlow.Messaging.Testing.Tests -c Release' },
  contracts: {
    command: 'dotnet build src/AstraFlow.Contracts/AstraFlow.Contracts.csproj -c Release',
  },
  'mediator-pipelines': {
    command: 'dotnet test tests/AstraFlow.Mediator.Tests/AstraFlow.Mediator.Tests.csproj -c Release',
  },
  'explicit-mapping': {
    command:
      'dotnet test tests/AstraFlow.Mapper.Tests/AstraFlow.Mapper.Tests.csproj && dotnet test tests/AstraFlow.Mapper.EntityFrameworkCore.Tests/AstraFlow.Mapper.EntityFrameworkCore.Tests.csproj',
  },
  'source-generators': {
    command:
      'dotnet test tests/AstraFlow.Generators.Tests/AstraFlow.Generators.Tests.csproj && dotnet test tests/AstraFlow.Analyzers.Tests/AstraFlow.Analyzers.Tests.csproj',
  },
  'diagnostics-cli': {
    command: 'dotnet run --project src/AstraFlow.Cli -- inspect AstraFlow.slnx',
  },
  'testing-harnesses': {
    command:
      'dotnet test tests/AstraFlow.Testing.Tests/AstraFlow.Testing.Tests.csproj && dotnet test tests/AstraFlow.Assertions.Tests/AstraFlow.Assertions.Tests.csproj',
  },
};

const DEFAULT_LOCAL_CHECK: LocalCheckSpec = {
  command: 'dotnet test AstraFlow.slnx -c Release',
};

interface SculptureSolid {
  geometry: IsoPlateGeometry;
  tone: 'base' | 'mid' | 'accent';
}

interface MilestoneSculpture {
  solids: SculptureSolid[];
  accents: string[];
}

function buildMilestoneSculpture(index: number): MilestoneSculpture {
  const cam = createCamera(45, 0.5, 1.32);
  const extrema: Point3[] = [
    [-17, -17, 0],
    [17, 17, 0],
    [-17, 17, 24],
    [17, -17, 24],
  ];
  fitCamera(cam, extrema, 36, 33);

  const P = projectCamera(cam);
  const front = createFacingPredicate(cam);

  const box = (
    x0: number,
    y0: number,
    x1: number,
    y1: number,
    z0: number,
    z1: number,
    tone: SculptureSolid['tone'],
  ): SculptureSolid => ({
    tone,
    geometry: createIsoPlateGeometry({
      camera: cam,
      project: P,
      front,
      x0,
      y0,
      x1,
      y1,
      z0,
      z1,
      radius: 1.8,
      creaseInset: 0.9,
      steps: 4,
    }),
  });

  let raw: SculptureSolid[] = [];
  const accents: string[] = [];

  switch (index) {
    case 0: {
      // 01 Contract Slabs: interlocking beveled horizontal + stepped interface tablets
      raw = [
        box(-14, -14, 14, 14, 0, 5, 'base'),
        box(-11, -11, 2, 4, 5, 12, 'mid'),
        box(-2, -4, 11, 11, 8, 16, 'accent'),
      ];
      accents.push(seg(P(-6, -2, 16.5), P(6, 5, 16.5)));
      break;
    }
    case 1: {
      // 02 Mediator Gateways: pipeline arches flanking tall central spire
      raw = [
        box(-15, -15, 15, 15, 0, 4, 'base'),
        box(-13, -6, -6, 6, 4, 15, 'mid'),
        box(-6, -13, 6, -6, 4, 15, 'mid'),
        box(-4, -4, 6, 6, 4, 22, 'accent'),
      ];
      accents.push(
        open([P(-10, 0, 15.5), P(1, 0, 22.5), P(10, 0, 8)]),
      );
      break;
    }
    case 2: {
      // 03 Mapper Prism: separated Source & DTO monoliths connected by projection vector
      raw = [
        box(-15, -14, 15, 14, 0, 3, 'base'),
        box(-14, -13, -2, 1, 3, 15, 'mid'),
        box(2, -1, 14, 13, 3, 15, 'accent'),
      ];
      accents.push(seg(P(-6, -5, 16), P(7, 5, 16)));
      break;
    }
    case 3: {
      // 04 Roslyn AST Lattice: analyzer die + 2x2 emitted AST lattice tiles
      raw = [
        box(-15, -15, 15, 15, 0, 5, 'base'),
        box(-7, -7, 7, 7, 5, 13, 'mid'),
        box(-11, -11, -2, -2, 14, 20, 'accent'),
        box(2, -11, 11, -2, 14, 20, 'mid'),
        box(-11, 2, -2, 11, 14, 20, 'mid'),
        box(2, 2, 11, 11, 14, 20, 'accent'),
      ];
      break;
    }
    case 4: {
      // 05 Telemetry Spire: 3 ascending metric bars + CLI baseline bar
      raw = [
        box(-15, -12, 15, 12, 0, 4, 'base'),
        box(-13, -5, -5, 5, 4, 11, 'mid'),
        box(-4, -5, 4, 5, 4, 17, 'mid'),
        box(5, -5, 13, 5, 4, 23, 'accent'),
      ];
      accents.push(open([P(-9, 0, 11.5), P(0, 0, 17.5), P(9, 0, 23.5)]));
      break;
    }
    default: {
      // 06 Testing Harness Cube: U-cradle dock framing lifted verified assertion block
      raw = [
        box(-14, -14, 14, 14, 0, 4, 'base'),
        box(-14, -14, 14, -5, 4, 12, 'mid'),
        box(-14, -5, -5, 14, 4, 12, 'mid'),
        box(-3, -3, 12, 12, 7, 18, 'accent'),
      ];
      accents.push(
        open([P(1, 5, 18.6), P(4, 8, 18.6), P(9, 1, 18.6)]),
      );
      break;
    }
  }

  raw.sort((a, b) => a.geometry.depthKey - b.geometry.depthKey);
  return { solids: raw, accents };
}

function getPackageQualifier(pkg: string): string | null {
  if (pkg === 'AstraFlow.Cli') return '.NET tool';
  if (pkg === 'AstraFlow.Generators' || pkg === 'AstraFlow.Analyzers') {
    return 'PrivateAssets="all"';
  }
  return null;
}

function getLanguageLabel(lang: PresentedLearningMilestone['codeLang']): string {
  switch (lang) {
    case 'csharp':
      return 'C#';
    case 'xml':
      return 'XML';
    case 'bash':
      return 'CLI / Bash';
    default:
      return lang;
  }
}

function resolveSculptureColors(
  tone: SculptureSolid['tone'],
  isSelected: boolean,
  isTraversed: boolean,
) {
  let variant: IsoPrismVariant;
  if (isSelected) {
    if (tone === 'accent') {
      variant = 'terracotta';
    } else if (tone === 'mid') {
      variant = 'ivory';
    } else {
      variant = 'sand';
    }
  } else {
    if (tone === 'accent') {
      variant = isTraversed ? 'terracotta' : 'forest';
    } else if (tone === 'mid') {
      variant = 'ivory';
    } else {
      variant = 'sand';
    }
  }
  return ISO_PRISM_PALETTES[variant];
}

export interface GuidesKineticRunwayProps {
  milestones: PresentedLearningMilestone[];
}

export function GuidesKineticRunway({ milestones }: GuidesKineticRunwayProps) {
  const t = useTranslations('learning.guides.runway');
  const [activeIndex, setActiveIndex] = useState(0);
  const [hoveredIndex, setHoveredIndex] = useState<number | null>(null);
  const [isStageHovered, setIsStageHovered] = useState(false);
  const [isStageFocused, setIsStageFocused] = useState(false);
  const [hasInteracted, setHasInteracted] = useState(false);
  const [waveIndex, setWaveIndex] = useState(0);
  const [copiedKind, setCopiedKind] = useState<'code' | 'cli' | null>(null);
  const [liveAnnouncement, setLiveAnnouncement] = useState('');

  const stageRef = useRef<HTMLDivElement | null>(null);
  const tabRefs = useRef<(HTMLButtonElement | null)[]>([]);
  const copyTimerRef = useRef<number | null>(null);

  const reducedMotion = useReducedMotionSafe();
  const stageActivity = useViewportActivity(stageRef, {
    paused: reducedMotion,
    initialInView: false,
  });

  useEffect(() => {
    return () => {
      if (copyTimerRef.current !== null) {
        window.clearTimeout(copyTimerRef.current);
      }
    };
  }, []);

  // Gentle idle beacon wave without altering deterministic initial activeIndex/aria-selected
  useEffect(() => {
    if (
      reducedMotion ||
      !stageActivity.isActive ||
      hasInteracted ||
      hoveredIndex !== null ||
      isStageHovered ||
      isStageFocused ||
      milestones.length <= 1
    ) {
      return;
    }

    const timer = window.setInterval(() => {
      setWaveIndex((prev) => (prev + 1) % milestones.length);
    }, 2400);

    return () => {
      window.clearInterval(timer);
    };
  }, [
    reducedMotion,
    stageActivity.isActive,
    hasInteracted,
    hoveredIndex,
    isStageHovered,
    isStageFocused,
    milestones.length,
  ]);

  // Listen to hero quick-jump milestone selection events
  useEffect(() => {
    const onExternalSelect = (event: Event) => {
      const custom = event as CustomEvent<GuidesSelectEventDetail>;
      if (typeof custom.detail?.index === 'number') {
        const clamped = Math.max(
          0,
          Math.min(milestones.length - 1, custom.detail.index),
        );
        setHasInteracted(true);
        setActiveIndex(clamped);
        dispatchGuidesActiveEvent(clamped);
      }
    };
    window.addEventListener(GUIDES_SELECT_EVENT, onExternalSelect);
    return () => {
      window.removeEventListener(GUIDES_SELECT_EVENT, onExternalSelect);
    };
  }, [milestones.length]);

  const count = milestones.length;
  const safeActiveIndex = Math.max(0, Math.min(count - 1, activeIndex));
  const active = milestones[safeActiveIndex];

  const sculptures = useMemo(
    () => milestones.map((_, idx) => buildMilestoneSculpture(idx)),
    [milestones],
  );

  const selectMilestone = useCallback(
    (nextIdx: number, focusTab = false) => {
      if (count === 0) return;
      const wrapped = ((nextIdx % count) + count) % count;
      setHasInteracted(true);
      setActiveIndex(wrapped);
      dispatchGuidesActiveEvent(wrapped);
      const chosen = milestones[wrapped];
      if (chosen) {
        setLiveAnnouncement(
          t('milestoneAnnouncement', {
            step: chosen.stepNumber,
            title: chosen.shortTitle,
          }),
        );
      }
      if (focusTab) {
        tabRefs.current[wrapped]?.focus();
      }
    },
    [count, milestones, t],
  );

  const handleTabKeyDown = (
    event: KeyboardEvent<HTMLButtonElement>,
    index: number,
  ) => {
    switch (event.key) {
      case 'ArrowRight':
      case 'ArrowDown':
        event.preventDefault();
        selectMilestone(index + 1, true);
        break;
      case 'ArrowLeft':
      case 'ArrowUp':
        event.preventDefault();
        selectMilestone(index - 1, true);
        break;
      case 'Home':
        event.preventDefault();
        selectMilestone(0, true);
        break;
      case 'End':
        event.preventDefault();
        selectMilestone(count - 1, true);
        break;
      default:
        break;
    }
  };

  const copyText = async (text: string, kind: 'code' | 'cli', label: string) => {
    try {
      if (navigator.clipboard && window.isSecureContext) {
        await navigator.clipboard.writeText(text);
      } else {
        const helper = document.createElement('textarea');
        helper.value = text;
        helper.setAttribute('readonly', 'true');
        helper.style.position = 'fixed';
        helper.style.opacity = '0';
        document.body.appendChild(helper);
        helper.select();
        document.execCommand('copy');
        document.body.removeChild(helper);
      }
      setCopiedKind(kind);
      setLiveAnnouncement(t('copiedAnnouncement', { label }));
      if (copyTimerRef.current !== null) {
        window.clearTimeout(copyTimerRef.current);
      }
      copyTimerRef.current = window.setTimeout(() => setCopiedKind(null), 1800);
    } catch {
      setLiveAnnouncement(
        t('fallbackAnnouncement', { label: label.toLowerCase() }),
      );
    }
  };

  if (!active) {
    return null;
  }

  const localCheckCopy = {
    starter: { title: t('localCheckTitles.starter'), note: t('localCheckNotes.starter') },
    endpoint: { title: t('localCheckTitles.endpoint'), note: t('localCheckNotes.endpoint') },
    publish: { title: t('localCheckTitles.publish'), note: t('localCheckNotes.publish') },
    transport: { title: t('localCheckTitles.transport'), note: t('localCheckNotes.transport') },
    workflow: { title: t('localCheckTitles.workflow'), note: t('localCheckNotes.workflow') },
    receipt: { title: t('localCheckTitles.receipt'), note: t('localCheckNotes.receipt') },
    contracts: {
      title: t('localCheckTitles.contracts'),
      note: t('localCheckNotes.contracts'),
    },
    'mediator-pipelines': {
      title: t('localCheckTitles.mediator-pipelines'),
      note: t('localCheckNotes.mediator-pipelines'),
    },
    'explicit-mapping': {
      title: t('localCheckTitles.explicit-mapping'),
      note: t('localCheckNotes.explicit-mapping'),
    },
    'source-generators': {
      title: t('localCheckTitles.source-generators'),
      note: t('localCheckNotes.source-generators'),
    },
    'diagnostics-cli': {
      title: t('localCheckTitles.diagnostics-cli'),
      note: t('localCheckNotes.diagnostics-cli'),
    },
    'testing-harnesses': {
      title: t('localCheckTitles.testing-harnesses'),
      note: t('localCheckNotes.testing-harnesses'),
    },
    default: {
      title: t('localCheckTitles.default'),
      note: t('localCheckNotes.default'),
    },
  };
  const deliveryCues: Record<string, string> = {
    starter: t('deliveryCues.starter'),
    endpoint: t('deliveryCues.endpoint'),
    publish: t('deliveryCues.publish'),
    transport: t('deliveryCues.transport'),
    workflow: t('deliveryCues.workflow'),
    receipt: t('deliveryCues.receipt'),
  };
  const localCheck = {
    ...(LOCAL_CHECKS[active.id] ?? DEFAULT_LOCAL_CHECK),
    ...(localCheckCopy[active.id as keyof typeof localCheckCopy] ??
      localCheckCopy.default),
  };
  const activeCoord =
    STATION_COORDS[safeActiveIndex] ?? STATION_COORDS[STATION_COORDS.length - 1];
  const progressFraction =
    count > 1 ? Math.max(0.14, safeActiveIndex / (count - 1)) : 1;

  return (
    <div
      ref={stageRef}
      id="guides-runway"
      className={styles.runwayRoot}
      onMouseEnter={() => setIsStageHovered(true)}
      onMouseLeave={() => setIsStageHovered(false)}
      onFocusCapture={() => setIsStageFocused(true)}
      onBlurCapture={(event) => {
        if (!event.currentTarget.contains(event.relatedTarget as Node | null)) {
          setIsStageFocused(false);
        }
      }}
    >
      <div className={styles.runwayHeader}>
        <div className={styles.runwayMeta}>
          <span>{t('runwayName')}</span>
          <span className={styles.runwayActiveCount}>
            {t('activeCount', {
              current: active.stepNumber,
              total: String(count).padStart(2, '0'),
            })}
          </span>
        </div>

        <div className={styles.runwayControls}>
          <span className={styles.signalLiveBadge}>
            <span className={styles.signalLiveDot} aria-hidden="true" />
            {t('liveProgression')}
          </span>
          <Button
            type="button"
            className={styles.navBtn}
            onClick={() => selectMilestone(safeActiveIndex - 1)}
            aria-label={t('previousMilestoneAria')}
          >
            {t('previousMilestone')}
          </Button>
          <Button
            type="button"
            className={styles.navBtn}
            onClick={() => selectMilestone(safeActiveIndex + 1)}
            aria-label={t('nextMilestoneAria')}
          >
            {t('nextMilestone')}
          </Button>
        </div>
      </div>

      {/* Open diagonal ascending 6-station architectural trajectory */}
      <div className={styles.runwayStage} data-parallax="stage">
        <div className={styles.runwayGridBackdrop} aria-hidden="true" />

        <svg
          className={styles.runwayTrace}
          viewBox="0 0 1000 380"
          preserveAspectRatio="none"
          aria-hidden="true"
        >
          {/* Ground altitude drop lines anchored from diagonal trajectory */}
          {STATION_COORDS.map((coord, idx) => (
            <g key={`alt-${idx}`}>
              <line
                x1={coord.svgX}
                y1={coord.svgY}
                x2={coord.svgX}
                y2={coord.groundY}
                stroke={
                  idx <= safeActiveIndex
                    ? WARM_FOREST_PALETTE.action
                    : WARM_FOREST_PALETTE.border
                }
                strokeOpacity={idx <= safeActiveIndex ? 0.48 : 0.72}
                strokeWidth={1.15}
                strokeDasharray="3 4"
              />
              <circle
                cx={coord.svgX}
                cy={coord.groundY}
                r={2.5}
                fill={
                  idx <= safeActiveIndex
                    ? WARM_FOREST_PALETTE.signal
                    : WARM_FOREST_PALETTE.muted
                }
              />
            </g>
          ))}

          {/* Base ground horizon line */}
          <line
            x1={80}
            y1={360}
            x2={910}
            y2={360}
            stroke={WARM_FOREST_PALETTE.border}
            strokeWidth={1}
            strokeDasharray="4 6"
          />

          {/* Base architectural trajectory spine */}
          <path
            d={RUNWAY_ROUTE_PATH}
            fill="none"
            stroke="#9eb0a2"
            strokeWidth={2.4}
            strokeLinecap="round"
          />

          {/* Soft Signal Orange energy halo along traveled progression */}
          <motion.path
            d={RUNWAY_ROUTE_PATH}
            fill="none"
            stroke={WARM_FOREST_PALETTE.signal}
            strokeWidth={11}
            strokeOpacity={0.22}
            strokeLinecap="round"
            initial={false}
            animate={{ pathLength: progressFraction }}
            transition={{
              duration: reducedMotion ? 0 : 0.6,
              ease: [0.22, 0.8, 0.22, 1],
            }}
          />

          {/* Crisp Signal Orange progress beam */}
          <motion.path
            d={RUNWAY_ROUTE_PATH}
            fill="none"
            stroke={WARM_FOREST_PALETTE.signal}
            strokeWidth={3.2}
            strokeLinecap="round"
            initial={false}
            animate={{ pathLength: progressFraction }}
            transition={{
              duration: reducedMotion ? 0 : 0.6,
              ease: [0.22, 0.8, 0.22, 1],
            }}
          />

          {/* Continuous traveling ambient signal pulse along the full ascending trace */}
          <path
            d={RUNWAY_ROUTE_PATH}
            fill="none"
            stroke={WARM_FOREST_PALETTE.signal}
            strokeWidth={2.5}
            strokeLinecap="round"
            strokeDasharray="28 190"
            className={styles.signalDashStream}
            opacity={0.85}
          />

          {/* Traveling milestone cursor ring */}
          <motion.circle
            r={7}
            fill={WARM_FOREST_PALETTE.paperRaised}
            stroke={WARM_FOREST_PALETTE.signal}
            strokeWidth={3}
            initial={false}
            animate={{ cx: activeCoord.svgX, cy: activeCoord.svgY }}
            transition={{
              duration: reducedMotion ? 0 : 0.55,
              ease: [0.22, 0.8, 0.22, 1],
            }}
          />
        </svg>

        <div
          className={styles.runwayStations}
          role="tablist"
          aria-label={t('milestonesAria')}
        >
          {milestones.map((milestone, index) => {
            const isSelected = index === safeActiveIndex;
            const isTraversed = index < safeActiveIndex;
            const isIdleWave =
              !hasInteracted &&
              hoveredIndex === null &&
              !isStageHovered &&
              !isStageFocused &&
              waveIndex === index &&
              !isSelected;

            const sculpture = sculptures[index];
            const posClass = STATION_POS_CLASSES[index] ?? '';
            const cueKey = STATION_CUE_KEYS[index] ?? 'cueContracts';
            const cue = deliveryCues[milestone.id] ?? t(cueKey);

            return (
              <Button
                key={milestone.id}
                ref={(el) => {
                  tabRefs.current[index] = el;
                }}
                type="button"
                role="tab"
                id={`runway-tab-${milestone.id}`}
                aria-selected={isSelected}
                aria-controls="runway-workbench-panel"
                tabIndex={isSelected ? 0 : -1}
                data-traversed={isTraversed ? 'true' : 'false'}
                data-wave={isIdleWave ? 'true' : 'false'}
                className={`${styles.stationCard} ${posClass}`}
                onClick={() => selectMilestone(index)}
                onMouseEnter={() => setHoveredIndex(index)}
                onMouseLeave={() => setHoveredIndex(null)}
                onKeyDown={(event) => handleTabKeyDown(event, index)}
              >
                {/* 72x60 Bespoke 3D Isometric Hairline Architectural Monument Plinth */}
                <svg
                  className={styles.stationSculptSvg}
                  viewBox="0 0 72 60"
                  aria-hidden="true"
                >
                  {sculpture?.solids.map((solid, solidIdx) => {
                    const palette = resolveSculptureColors(
                      solid.tone,
                      isSelected,
                      isTraversed,
                    );
                    return (
                      <g key={`solid-${index}-${solidIdx}`}>
                        <path
                          d={solid.geometry.silPath}
                          fill={palette.fill}
                          stroke={
                            isSelected && solid.tone === 'accent'
                              ? WARM_FOREST_PALETTE.peach
                              : palette.stroke
                          }
                          strokeWidth={1.15}
                          strokeLinejoin="round"
                        />
                        {solid.geometry.creasePath ? (
                          <path
                            d={solid.geometry.creasePath}
                            fill="none"
                            stroke={palette.crease}
                            strokeWidth={0.8}
                            strokeLinecap="round"
                          />
                        ) : null}
                      </g>
                    );
                  })}
                  {sculpture?.accents.map((d, accentIdx) => (
                    <path
                      key={`accent-${index}-${accentIdx}`}
                      d={d}
                      fill="none"
                      stroke={
                        isSelected
                          ? WARM_FOREST_PALETTE.peach
                          : WARM_FOREST_PALETTE.signal
                      }
                      strokeWidth={1.7}
                      strokeLinecap="round"
                      strokeLinejoin="round"
                    />
                  ))}
                </svg>

                <span className={styles.stationMetaRow}>
                  <span className={styles.stationStepNum}>
                    {milestone.stepNumber}
                  </span>
                </span>

                <strong className={styles.stationTitle}>
                  {milestone.shortTitle}
                </strong>

                <span className={styles.stationSubtitleCue}>{cue}</span>
              </Button>
            );
          })}
        </div>
      </div>

      {/* Persistent Interactive Workbench Panel */}
      <div className={styles.workbenchShell}>
        <div
          id="runway-workbench-panel"
          role="tabpanel"
          tabIndex={0}
          aria-labelledby={`runway-tab-${active.id}`}
        >
          <motion.div
            key={active.id}
            className={styles.workbenchPanel}
            initial={reducedMotion ? false : { opacity: 1, y: 6 }}
            animate={{ opacity: 1, y: 0 }}
            transition={{
              duration: reducedMotion ? 0 : 0.16,
              ease: [0.22, 0.8, 0.22, 1],
            }}
          >
            <div className={styles.workbenchCopy}>
              <div className={styles.panelHeaderRow}>
                <span className={styles.panelEyebrow}>
                  {t('milestoneHeading', {
                    step: active.stepNumber,
                    title: active.shortTitle.toUpperCase(),
                  })}
                </span>
                <span
                  className={`${styles.provenancePill} ${styles.provenancePublished}`}
                >
                  {t('suite', { version: LATEST_PUBLISHED_VERSION })}
                </span>
              </div>

              <h2 className={styles.panelHeading}>{active.subtitle}</h2>
              <p className={styles.panelSummary}>{active.summary}</p>

              <span className={styles.pkgSectionLabel}>
                {t('requiredPackages')}
              </span>
              <div
                className={styles.pkgRow}
                aria-label={t('requiredPackages')}
              >
                {active.packages.map((pkg) => {
                  const qualifier = getPackageQualifier(pkg);
                  return (
                    <Link
                      key={pkg}
                      href={`/packages#${encodeURIComponent(pkg)}`}
                      className={styles.pkgPill}
                    >
                      <span>{pkg}</span>
                      {qualifier ? (
                        <span className={styles.pkgQualifier}>{qualifier}</span>
                      ) : null}
                    </Link>
                  );
                })}
              </div>

              <ul className={styles.conceptList}>
                {active.keyConcepts.map((concept) => (
                  <li key={concept}>{concept}</li>
                ))}
              </ul>

              <div className={styles.ctaRow}>
                <Link className="button button-primary" href={active.docHref}>
                  {active.docLabel}
                  <span aria-hidden="true" className="arrow">
                    ↗
                  </span>
                </Link>
                {active.secondaryLinks.map((linkItem) => (
                  <Link
                    key={linkItem.href}
                    className="button button-outline"
                    href={linkItem.href}
                  >
                    {linkItem.label}
                    <span aria-hidden="true" className="arrow">
                      ↗
                    </span>
                  </Link>
                ))}
              </div>
            </div>

            <div className={styles.workbenchCodeCol}>
              <div className={styles.codeCard}>
                <div className={styles.codeHeader}>
                  <span className={styles.codeTitleGroup}>
                    <span className={styles.codeDots} aria-hidden="true" />
                    <span className={styles.codeLangTag}>
                      {getLanguageLabel(active.codeLang)}
                    </span>
                    <span>{active.codeTitle}</span>
                  </span>
                  <Button
                    type="button"
                    className={styles.copyBtn}
                    onClick={() =>
                      copyText(active.code, 'code', active.codeTitle)
                    }
                  >
                    {copiedKind === 'code' ? t('copied') : t('copySnippet')}
                  </Button>
                </div>
                <pre className={styles.codePre} tabIndex={0}>
                  <code
                    className={`language-${active.codeLang}`}
                    dangerouslySetInnerHTML={{ __html: active.codeHtml }}
                  />
                </pre>
              </div>

              <div className={styles.verifyBox}>
                <div className={styles.verifyHead}>
                  <span className={styles.verifyTitle}>{localCheck.title}</span>
                  <Button
                    type="button"
                    className={styles.verifyCopyBtn}
                    onClick={() =>
                      copyText(
                        localCheck.command,
                        'cli',
                        'Verification CLI check',
                      )
                    }
                  >
                    {copiedKind === 'cli'
                      ? t('copied')
                      : t('copyVerification')}
                  </Button>
                </div>
                <code className={styles.verifyCmd} tabIndex={0}>
                  {localCheck.command}
                </code>
                <p className={styles.verifyCaption}>{localCheck.note}</p>
              </div>
            </div>
          </motion.div>
        </div>
      </div>

      <div className={styles.srLive} aria-live="polite" aria-atomic="true">
        {liveAnnouncement}
      </div>
    </div>
  );
}
