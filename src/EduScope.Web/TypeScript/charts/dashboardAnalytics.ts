export interface DashboardChartSegment {
  key: string;
  label: string;
  count: number;
  percentage: number | null;
  color: string;
  drillDownUrl?: string | null;
}

export interface DashboardTrendPoint {
  bucketKey: string;
  label: string;
  periodStart: string;
  periodEnd: string;
  scheduledTasksCount: number;
  eligibleAssessmentsCount: number;
  finallyApprovedCount: number;
  completionRate: number | null;
  scoredApprovedCount: number;
  averageApprovedScore: number | null;
  approvalEventsCount: number;
}

export interface DashboardStatusDistribution {
  title: string;
  dateBasisLabel: string;
  grainLabel: string;
  scheduledTasksCount: number;
  cancelledTasksCount: number;
  totalAssessmentsCount: number;
  notStartedCount: number;
  inProgressCount: number;
  submittedCount: number;
  underReviewCount: number;
  returnedCount: number;
  approvedCount: number;
  overdueCount: number;
  completionRate: number | null;
  averageApprovedScore: number | null;
  scoredAssessmentsCount: number;
  segments: DashboardChartSegment[];
}

export interface DashboardTrendChart {
  title: string;
  cohortDateBasisLabel: string;
  eventDateBasisLabel: string;
  granularity: string;
  buckets: DashboardTrendPoint[];
}

export interface DashboardCoordinatorBar {
  coordinatorUserId: string;
  coordinatorName: string;
  branchName: string;
  scheduledTasksCount: number;
  assessmentCount: number;
  notStartedCount: number;
  inProgressCount: number;
  submittedAwaitingReviewCount: number;
  approvedCount: number;
  returnedCount: number;
  pendingCount: number;
  overdueCount: number;
  completionRate: number | null;
  drillDownUrl?: string | null;
}

export interface DashboardCoordinatorAnalytics {
  title: string;
  dateBasisLabel: string;
  grainLabel: string;
  isOwnOnly: boolean;
  coordinatorsCount: number;
  totalScheduledTasksCount: number;
  totalAssessmentsCount: number;
  totalSubmittedCount: number;
  totalApprovedCount: number;
  totalPendingCount: number;
  totalReturnedCount: number;
  totalOverdueCount: number;
  overallCompletionRate: number | null;
  items: DashboardCoordinatorBar[];
}

export interface DashboardTeacherObservationAnalytics {
  title: string;
  dateBasisLabel: string;
  isTeacherSelfView: boolean;
  totalObservationsCount: number;
  awaitingReviewCount: number;
  approvedCount: number;
  awaitingReleaseCount: number;
  releasedCount: number;
  acknowledgedCount: number;
  releasedNotAcknowledgedCount: number;
  scoredObservationsCount: number;
  averageApprovedScore: number | null;
  statusSegments: DashboardChartSegment[];
  scoreTrend: DashboardTrendPoint[];
}

export interface DashboardPriorityStatus {
  priority: string;
  totalCount: number;
  openCount: number;
  inProgressCount: number;
  awaitingVerificationCount: number;
  returnedForWorkCount: number;
  closedCount: number;
  overdueCount: number;
}

export interface DashboardCorrectiveActionAnalytics {
  title: string;
  dateBasisLabel: string;
  totalActionsCount: number;
  openCount: number;
  inProgressCount: number;
  awaitingVerificationCount: number;
  returnedForWorkCount: number;
  closedCount: number;
  cancelledCount: number;
  overdueOpenCount: number;
  closedLateCount: number;
  eligibleForClosureCount: number;
  closureRate: number | null;
  statusSegments: DashboardChartSegment[];
  priorityBreakdown: DashboardPriorityStatus[];
}

export interface SchoolComparisonRow {
  schoolId: string;
  schoolName: string;
  schoolCode: string;
  branchCount: number;
  scheduledTasksCount: number;
  assessmentCount: number;
  approvedCount: number;
  completionRate: number | null;
  scoredAssessmentsCount: number;
  averageApprovedScore: number | null;
  overdueAssessmentsCount: number;
  approvedTeacherObservationsCount: number;
  releasedTeacherObservationsCount: number;
  openCorrectiveActionsCount: number;
  overdueCorrectiveActionsCount: number;
  drillDownUrl?: string | null;
}

export interface DashboardSchoolComparison {
  title: string;
  dateBasisLabel: string;
  isSingleSchool: boolean;
  hasSmallSampleWarning: boolean;
  totalSchoolsCount: number;
  totalBranchesCount: number;
  totalScheduledTasksCount: number;
  totalAssessmentsCount: number;
  totalApprovedCount: number;
  totalOverdueAssessmentsCount: number;
  overallCompletionRate: number | null;
  totalScoredAssessmentsCount: number;
  overallAverageApprovedScore: number | null;
  totalApprovedTeacherObservationsCount: number;
  totalReleasedTeacherObservationsCount: number;
  totalOpenCorrectiveActionsCount: number;
  totalOverdueCorrectiveActionsCount: number;
  schools: SchoolComparisonRow[];
}

export interface DashboardKpiCard {
  key: string;
  title: string;
  valueDisplay: string;
  numericValue: number | null;
  subtext: string;
  tone: string;
  drillDownUrl?: string | null;
}

export interface DashboardAttentionItem {
  category: string;
  title: string;
  detail: string;
  count: number;
  tone: string;
  dueLabel?: string | null;
  actionLabel: string;
  drillDownUrl: string;
}

export interface DashboardAnalyticsPayload {
  context: {
    roleDisplay: string;
    dashboardMode: string;
    schoolName: string;
    branchName: string;
    scopeSummary: string;
    periodSummary: string;
    sessionSummary: string;
    schoolTimeZoneId: string;
    lastUpdatedDisplay: string;
    granularity: string;
    isReadOnly: boolean;
    requiresSupportContext: boolean;
    supportContextMessage?: string | null;
    freshnessNote: string;
  };
  kpis: DashboardKpiCard[];
  assessmentStatusDistribution: DashboardStatusDistribution | null;
  completionTrend: DashboardTrendChart | null;
  coordinatorComparison: DashboardCoordinatorAnalytics | null;
  teacherObservations: DashboardTeacherObservationAnalytics | null;
  studentProgress: any | null;
  correctiveActions: DashboardCorrectiveActionAnalytics | null;
  schoolComparison: DashboardSchoolComparison | null;
  teacherFormsProgress: any | null;
  needsAttention: DashboardAttentionItem[];
  recentActivity: any[];
}

function escapeHtml(text: unknown): string {
  const s = String(text ?? '');
  return s
    .replace(/&/g, '&amp;')
    .replace(/</g, '&lt;')
    .replace(/>/g, '&gt;')
    .replace(/"/g, '&quot;')
    .replace(/'/g, '&#39;');
}

function formatPct(val: number | null | undefined, decimals = 1): string {
  if (val === null || val === undefined || Number.isNaN(val)) return 'N/A';
  return `${Number(val).toFixed(decimals).replace(/\.0+$/, '').replace(/(\.\d*[1-9])0+$/, '$1')}%`;
}

function ensureTooltip(): HTMLDivElement {
  let tip = document.getElementById('eduscope-chart-tooltip') as HTMLDivElement | null;
  if (!tip) {
    tip = document.createElement('div');
    tip.id = 'eduscope-chart-tooltip';
    tip.className = 'chart-tooltip';
    tip.setAttribute('role', 'status');
    tip.setAttribute('aria-live', 'polite');
    tip.hidden = true;
    document.body.appendChild(tip);
  }
  return tip;
}

function showTooltip(el: Element, htmlContent: string): void {
  const tip = ensureTooltip();
  tip.innerHTML = htmlContent;
  tip.hidden = false;
  const rect = el.getBoundingClientRect();
  const scrollX = window.scrollX || document.documentElement.scrollLeft;
  const scrollY = window.scrollY || document.documentElement.scrollTop;
  const top = Math.max(8, rect.top + scrollY - tip.offsetHeight - 8);
  const left = Math.min(
    Math.max(8, rect.left + scrollX + rect.width / 2 - tip.offsetWidth / 2),
    (document.documentElement.clientWidth || window.innerWidth) + scrollX - tip.offsetWidth - 12
  );
  tip.style.top = `${top}px`;
  tip.style.left = `${left}px`;
}

function hideTooltip(): void {
  const tip = document.getElementById('eduscope-chart-tooltip') as HTMLDivElement | null;
  if (tip) tip.hidden = true;
}

function attachInteractiveHandlers(container: HTMLElement): void {
  const items = container.querySelectorAll<HTMLElement>('[data-tooltip]');
  items.forEach((el) => {
    const htmlContent = el.getAttribute('data-tooltip') || '';
    const href = el.getAttribute('data-href');

    el.addEventListener('mouseenter', () => showTooltip(el, htmlContent));
    el.addEventListener('mouseleave', hideTooltip);
    el.addEventListener('focus', () => showTooltip(el, htmlContent));
    el.addEventListener('blur', hideTooltip);

    if (href) {
      el.style.cursor = 'pointer';
      el.addEventListener('click', () => {
        window.location.href = href;
      });
      el.addEventListener('keydown', (e: KeyboardEvent) => {
        if (e.key === 'Enter' || e.key === ' ') {
          e.preventDefault();
          window.location.href = href;
        }
      });
    }
  });
}

function renderEmptyChart(container: HTMLElement, message = 'No data for this period'): void {
  container.innerHTML = `
    <div class="chart-empty-state" role="status">
      <div class="chart-empty-icon" aria-hidden="true">◔</div>
      <div class="chart-empty-title">${escapeHtml(message)}</div>
      <div class="subtle small">Adjust date range, academic session, or filters to inspect another cohort.</div>
    </div>
  `;
}

export function renderStatusDistributionChart(
  container: HTMLElement,
  dist: DashboardStatusDistribution | null
): void {
  if (!dist || dist.totalAssessmentsCount === 0) {
    renderEmptyChart(container, 'No assessments found for this period');
    return;
  }

  const total = dist.totalAssessmentsCount;
  const nonZeroSegments = dist.segments.filter((s) => s.count > 0);
  const radius = 58;
  const circumference = 2 * Math.PI * radius;
  let cumulative = 0;

  const arcs = nonZeroSegments
    .map((seg) => {
      const fraction = seg.count / total;
      const arcLength = Math.max(fraction * circumference, 2);
      const offset = -cumulative * circumference;
      cumulative += fraction;
      const pctText = formatPct(seg.percentage, 1);
      const tip = `<strong>${escapeHtml(seg.label)}</strong><br/>${seg.count} of ${total} assessment(s) (${pctText})`;
      const aria = `${seg.label}: ${seg.count} of ${total} (${pctText})`;
      return `<circle cx="80" cy="80" r="${radius}" fill="none" stroke="${escapeHtml(seg.color)}" stroke-width="20"
        stroke-dasharray="${arcLength.toFixed(2)} ${circumference.toFixed(2)}"
        stroke-dashoffset="${offset.toFixed(2)}"
        tabindex="0" role="button" aria-label="${escapeHtml(aria)}"
        data-tooltip="${escapeHtml(tip)}"
        ${seg.drillDownUrl ? `data-href="${escapeHtml(seg.drillDownUrl)}"` : ''}
        class="chart-focusable" />`;
    })
    .join('');

  const legendRows = dist.segments
    .map((seg) => {
      const pctText = formatPct(seg.percentage, 1);
      const tip = `<strong>${escapeHtml(seg.label)}</strong><br/>${seg.count} of ${total} (${pctText})`;
      return `
        <div class="chart-legend-row ${seg.drillDownUrl ? 'is-clickable' : ''}"
             tabindex="0"
             role="${seg.drillDownUrl ? 'link' : 'listitem'}"
             aria-label="${escapeHtml(`${seg.label}: ${seg.count} of ${total} (${pctText})`)}"
             data-tooltip="${escapeHtml(tip)}"
             ${seg.drillDownUrl ? `data-href="${escapeHtml(seg.drillDownUrl)}"` : ''}>
          <span class="chart-legend-label">
            <span class="chart-swatch" style="background:${escapeHtml(seg.color)};"></span>
            <span>${escapeHtml(seg.label)}</span>
          </span>
          <span class="chart-legend-val">
            <strong>${seg.count}</strong>
            <span class="subtle small">(${pctText})</span>
          </span>
        </div>
      `;
    })
    .join('');

  container.innerHTML = `
    <div class="chart-donut-layout">
      <div class="chart-donut-svg-wrap">
        <svg viewBox="0 0 160 160" class="chart-donut-svg" role="img" aria-label="${escapeHtml(dist.title)}: ${total} total assessments, ${dist.approvedCount} approved (${formatPct(dist.completionRate, 1)})">
          <title>${escapeHtml(dist.title)}</title>
          <desc>${dist.approvedCount} approved out of ${total} individual assessments across ${dist.scheduledTasksCount} scheduled tasks.</desc>
          <g transform="rotate(-90 80 80)">
            <circle cx="80" cy="80" r="${radius}" fill="none" stroke="#eef2f8" stroke-width="20" />
            ${arcs}
          </g>
          <text x="80" y="75" text-anchor="middle" class="chart-donut-center-num">${total}</text>
          <text x="80" y="94" text-anchor="middle" class="chart-donut-center-sub">Assessments</text>
        </svg>
      </div>
      <div class="chart-legend-list" role="list">
        ${legendRows}
      </div>
    </div>
    <div class="chart-meta-foot">
      <span>Grain: ${escapeHtml(dist.grainLabel)} · ${dist.scheduledTasksCount} scheduled task(s)${dist.cancelledTasksCount > 0 ? ` (${dist.cancelledTasksCount} cancelled excluded)` : ''}</span>
      <span>Completion: <strong>${formatPct(dist.completionRate, 1)}</strong> (${dist.approvedCount} / ${total})</span>
    </div>
  `;

  attachInteractiveHandlers(container);
}

export function renderCompletionTrendChart(
  container: HTMLElement,
  trend: DashboardTrendChart | null
): void {
  if (!trend || !trend.buckets || trend.buckets.length === 0) {
    renderEmptyChart(container, 'No data for this period');
    return;
  }

  const hasAnyData = trend.buckets.some((b) => b.eligibleAssessmentsCount > 0 || b.approvalEventsCount > 0);
  if (!hasAnyData) {
    renderEmptyChart(container, 'No data for this period');
    return;
  }

  const buckets = trend.buckets;
  const w = 640;
  const h = 230;
  const padL = 44;
  const padR = 20;
  const padT = 18;
  const padB = 42;
  const plotW = w - padL - padR;
  const plotH = h - padT - padB;

  const gridLines = [0, 25, 50, 75, 100]
    .map((pct) => {
      const y = padT + plotH - (pct / 100) * plotH;
      return `
        <line x1="${padL}" y1="${y.toFixed(1)}" x2="${w - padR}" y2="${y.toFixed(1)}" stroke="#e7ebf2" stroke-dasharray="3 3" />
        <text x="${padL - 8}" y="${(y + 4).toFixed(1)}" text-anchor="end" class="chart-axis-text">${pct}%</text>
      `;
    })
    .join('');

  const count = buckets.length;
  const xFor = (idx: number) =>
    count === 1 ? padL + plotW / 2 : padL + (idx * plotW) / (count - 1);

  const validPoints: { x: number; y: number; b: DashboardTrendPoint }[] = [];
  buckets.forEach((b, idx) => {
    if (b.completionRate !== null && b.completionRate !== undefined) {
      const x = xFor(idx);
      const y = padT + plotH - (Math.min(100, Math.max(0, b.completionRate)) / 100) * plotH;
      validPoints.push({ x, y, b });
    }
  });

  const linePath = validPoints.length > 1
    ? validPoints.map((p, i) => `${i === 0 ? 'M' : 'L'}${p.x.toFixed(1)} ${p.y.toFixed(1)}`).join(' ')
    : '';

  const areaPath = validPoints.length > 1
    ? `${linePath} L${validPoints[validPoints.length - 1].x.toFixed(1)} ${(padT + plotH).toFixed(1)} L${validPoints[0].x.toFixed(1)} ${(padT + plotH).toFixed(1)} Z`
    : '';

  const maxEvents = Math.max(1, ...buckets.map((b) => b.approvalEventsCount));
  const eventBars = buckets
    .map((b, idx) => {
      if (b.approvalEventsCount <= 0) return '';
      const x = xFor(idx);
      const barH = Math.max(4, (b.approvalEventsCount / maxEvents) * (plotH * 0.35));
      const barW = Math.min(18, Math.max(8, plotW / Math.max(count * 2.5, 6)));
      const y = padT + plotH - barH;
      return `<rect x="${(x - barW / 2).toFixed(1)}" y="${y.toFixed(1)}" width="${barW.toFixed(1)}" height="${barH.toFixed(1)}" rx="3" fill="#dbe6ff" />`;
    })
    .join('');

  const labelStep = count > 10 ? Math.ceil(count / 8) : 1;
  const xLabels = buckets
    .map((b, idx) => {
      if (idx % labelStep !== 0 && idx !== count - 1) return '';
      const x = xFor(idx);
      return `<text x="${x.toFixed(1)}" y="${h - 14}" text-anchor="middle" class="chart-axis-text">${escapeHtml(b.label)}</text>`;
    })
    .join('');

  const pointDots = buckets
    .map((b, idx) => {
      const x = xFor(idx);
      const hasRate = b.completionRate !== null && b.completionRate !== undefined;
      const y = hasRate
        ? padT + plotH - (Math.min(100, Math.max(0, b.completionRate!)) / 100) * plotH
        : padT + plotH;
      const rateLabel = formatPct(b.completionRate, 1);
      const avgLabel = formatPct(b.averageApprovedScore, 2);
      const tip = `<strong>${escapeHtml(b.label)}</strong><br/>Cohort Completion: <strong>${rateLabel}</strong> (${b.finallyApprovedCount} / ${b.eligibleAssessmentsCount})<br/>Avg Approved Score: ${avgLabel}<br/>Approval Events in Period: ${b.approvalEventsCount}`;
      const aria = `${b.label}: completion ${rateLabel} (${b.finallyApprovedCount} of ${b.eligibleAssessmentsCount}), approval events ${b.approvalEventsCount}`;
      return `<circle cx="${x.toFixed(1)}" cy="${y.toFixed(1)}" r="${hasRate ? 5 : 3.5}"
        fill="${hasRate ? '#2863e6' : '#94a3b8'}" stroke="#ffffff" stroke-width="2"
        tabindex="0" role="button" aria-label="${escapeHtml(aria)}"
        data-tooltip="${escapeHtml(tip)}" class="chart-focusable" />`;
    })
    .join('');

  container.innerHTML = `
    <div class="chart-svg-scroll">
      <svg viewBox="0 0 ${w} ${h}" class="chart-line-svg" role="img" aria-label="${escapeHtml(trend.title)}">
        <title>${escapeHtml(trend.title)}</title>
        <desc>${escapeHtml(trend.cohortDateBasisLabel)}</desc>
        ${gridLines}
        ${eventBars}
        ${areaPath ? `<path d="${areaPath}" fill="rgba(40,99,230,0.09)" />` : ''}
        ${linePath ? `<path d="${linePath}" fill="none" stroke="#2863e6" stroke-width="2.5" stroke-linecap="round" stroke-linejoin="round" />` : ''}
        ${pointDots}
        ${xLabels}
      </svg>
    </div>
    <div class="chart-inline-legend">
      <span><span class="chart-swatch" style="background:#2863e6;"></span> Cohort Completion Rate (%) — ScheduledDate</span>
      <span><span class="chart-swatch" style="background:#dbe6ff; border:1px solid #93b4f5;"></span> Approval Decision Events (AssessmentApprovalHistory)</span>
    </div>
  `;

  attachInteractiveHandlers(container);
}

export function renderCoordinatorComparisonChart(
  container: HTMLElement,
  coord: DashboardCoordinatorAnalytics | null
): void {
  if (!coord || !coord.items || coord.items.length === 0) {
    renderEmptyChart(container, 'No coordinator workload data for this period');
    return;
  }

  const rows = coord.items
    .map((item) => {
      const pct = item.completionRate ?? 0;
      const rateDisplay = formatPct(item.completionRate, 1);
      const tip = `<strong>${escapeHtml(item.coordinatorName)}</strong> (${escapeHtml(item.branchName)})<br/>` +
        `Completion: <strong>${rateDisplay}</strong> (${item.approvedCount} / ${item.assessmentCount})<br/>` +
        `Submitted: ${item.submittedAwaitingReviewCount} · Pending: ${item.pendingCount} · Returned: ${item.returnedCount} · Overdue: ${item.overdueCount}`;
      const barTone = item.overdueCount > 0 ? '#b67812' : '#16866a';

      return `
        <div class="hbar-row ${item.drillDownUrl ? 'is-clickable' : ''}"
             tabindex="0"
             role="${item.drillDownUrl ? 'link' : 'listitem'}"
             aria-label="${escapeHtml(`${item.coordinatorName}: ${rateDisplay}, ${item.approvedCount} of ${item.assessmentCount} approved, ${item.overdueCount} overdue`)}"
             data-tooltip="${escapeHtml(tip)}"
             ${item.drillDownUrl ? `data-href="${escapeHtml(item.drillDownUrl)}"` : ''}>
          <div class="hbar-head">
            <span>
              <strong>${escapeHtml(item.coordinatorName)}</strong>
              <span class="subtle small"> · ${escapeHtml(item.branchName)} · ${item.scheduledTasksCount} task(s)</span>
            </span>
            <span>
              <strong>${rateDisplay}</strong>
              <span class="subtle small">(${item.approvedCount}/${item.assessmentCount})</span>
              ${item.overdueCount > 0 ? `<span class="tag red" style="margin-left:4px;">${item.overdueCount} overdue</span>` : ''}
            </span>
          </div>
          <div class="progress">
            <b style="width:${Math.min(100, Math.max(0, pct))}%; background:${barTone};"></b>
          </div>
        </div>
      `;
    })
    .join('');

  container.innerHTML = `<div class="hbar-list" role="list">${rows}</div>`;
  attachInteractiveHandlers(container);
}

export function renderSegmentedBarChart(
  container: HTMLElement,
  segments: DashboardChartSegment[] | null,
  total: number,
  emptyMsg: string
): void {
  if (!segments || segments.length === 0 || total === 0) {
    renderEmptyChart(container, emptyMsg);
    return;
  }

  const stackSlices = segments
    .filter((s) => s.count > 0)
    .map((s) => {
      const w = (s.count / total) * 100;
      const pctText = formatPct(s.percentage, 1);
      const tip = `<strong>${escapeHtml(s.label)}</strong><br/>${s.count} of ${total} (${pctText})`;
      return `<div class="stack-bar-slice" style="width:${w.toFixed(2)}%; background:${escapeHtml(s.color)};"
        tabindex="0" role="button" aria-label="${escapeHtml(`${s.label}: ${s.count} of ${total} (${pctText})`)}"
        data-tooltip="${escapeHtml(tip)}"
        ${s.drillDownUrl ? `data-href="${escapeHtml(s.drillDownUrl)}"` : ''}></div>`;
    })
    .join('');

  const legend = segments
    .map((s) => {
      const pctText = formatPct(s.percentage, 1);
      const tip = `<strong>${escapeHtml(s.label)}</strong><br/>${s.count} of ${total} (${pctText})`;
      return `
        <div class="chart-legend-row ${s.drillDownUrl ? 'is-clickable' : ''}"
             tabindex="0"
             role="${s.drillDownUrl ? 'link' : 'listitem'}"
             data-tooltip="${escapeHtml(tip)}"
             ${s.drillDownUrl ? `data-href="${escapeHtml(s.drillDownUrl)}"` : ''}>
          <span class="chart-legend-label">
            <span class="chart-swatch" style="background:${escapeHtml(s.color)};"></span>
            <span>${escapeHtml(s.label)}</span>
          </span>
          <span class="chart-legend-val"><strong>${s.count}</strong> <span class="subtle small">(${pctText})</span></span>
        </div>
      `;
    })
    .join('');

  container.innerHTML = `
    <div class="stack-bar-track" role="group" aria-label="Status breakdown">${stackSlices}</div>
    <div class="chart-legend-list" role="list" style="margin-top:12px;">${legend}</div>
  `;
  attachInteractiveHandlers(container);
}

export function renderPriorityBarChart(
  container: HTMLElement,
  priorities: DashboardPriorityStatus[] | null
): void {
  if (!priorities || priorities.every((p) => p.totalCount === 0)) {
    renderEmptyChart(container, 'No corrective actions found for this period');
    return;
  }

  const maxTotal = Math.max(1, ...priorities.map((p) => p.totalCount));
  const rows = priorities
    .map((p) => {
      const widthPct = (p.totalCount / maxTotal) * 100;
      const tip = `<strong>${escapeHtml(p.priority)} Priority</strong><br/>Total: ${p.totalCount} · Open: ${p.openCount} · In Progress: ${p.inProgressCount} · Awaiting Verify: ${p.awaitingVerificationCount} · Returned: ${p.returnedForWorkCount} · Closed: ${p.closedCount} · Overdue: ${p.overdueCount}`;
      const color = p.priority === 'Critical' ? '#bf4351' : p.priority === 'High' ? '#b67812' : p.priority === 'Medium' ? '#2863e6' : '#6c7890';
      return `
        <div class="hbar-row is-clickable" tabindex="0" role="link" data-tooltip="${escapeHtml(tip)}" data-href="/corrective-actions?priority=${encodeURIComponent(p.priority)}">
          <div class="hbar-head">
            <span><strong>${escapeHtml(p.priority)}</strong></span>
            <span>
              <strong>${p.totalCount}</strong>
              <span class="subtle small"> · ${p.closedCount} closed</span>
              ${p.overdueCount > 0 ? `<span class="tag red" style="margin-left:4px;">${p.overdueCount} overdue</span>` : ''}
            </span>
          </div>
          <div class="progress">
            <b style="width:${widthPct.toFixed(1)}%; background:${color};"></b>
          </div>
        </div>
      `;
    })
    .join('');

  container.innerHTML = `<div class="hbar-list" role="list">${rows}</div>`;
  attachInteractiveHandlers(container);
}

export function renderSchoolComparisonChart(
  container: HTMLElement,
  cmp: DashboardSchoolComparison | null,
  sortMetric: 'completion' | 'score' | 'overdue' = 'completion'
): void {
  if (!cmp || !cmp.schools || cmp.schools.length === 0) {
    renderEmptyChart(container, 'No authorized school data for this period');
    return;
  }

  const sorted = [...cmp.schools].sort((a, b) => {
    if (sortMetric === 'score') return (b.averageApprovedScore ?? -1) - (a.averageApprovedScore ?? -1);
    if (sortMetric === 'overdue') return b.overdueAssessmentsCount - a.overdueAssessmentsCount;
    return (b.completionRate ?? -1) - (a.completionRate ?? -1);
  });

  const maxOverdue = Math.max(1, ...sorted.map((s) => s.overdueAssessmentsCount));
  const bars = sorted
    .map((s) => {
      const val = sortMetric === 'score'
        ? (s.averageApprovedScore ?? 0)
        : sortMetric === 'overdue'
          ? (s.overdueAssessmentsCount / maxOverdue) * 100
          : (s.completionRate ?? 0);

      const display = sortMetric === 'score'
        ? formatPct(s.averageApprovedScore, 2)
        : sortMetric === 'overdue'
          ? `${s.overdueAssessmentsCount} overdue`
          : formatPct(s.completionRate, 1);

      const color = sortMetric === 'overdue'
        ? (s.overdueAssessmentsCount > 0 ? '#bf4351' : '#16866a')
        : sortMetric === 'score' ? '#7556b7' : '#2863e6';

      const smallSample = s.assessmentCount > 0 && s.assessmentCount < 5
        ? ' <span class="tag amber" title="Fewer than 5 assessments">Small sample</span>'
        : '';

      const tip = `<strong>${escapeHtml(s.schoolName)}</strong> (${s.branchCount} campus/es)<br/>` +
        `Completion: ${formatPct(s.completionRate, 1)} (${s.approvedCount}/${s.assessmentCount})<br/>` +
        `Avg Approved Score: ${formatPct(s.averageApprovedScore, 2)} (${s.scoredAssessmentsCount} scored)<br/>` +
        `Overdue Assessments: ${s.overdueAssessmentsCount} · Open Actions: ${s.openCorrectiveActionsCount}`;

      return `
        <div class="hbar-row ${s.drillDownUrl ? 'is-clickable' : ''}"
             tabindex="0"
             role="${s.drillDownUrl ? 'link' : 'listitem'}"
             data-tooltip="${escapeHtml(tip)}"
             ${s.drillDownUrl ? `data-href="${escapeHtml(s.drillDownUrl)}"` : ''}>
          <div class="hbar-head">
            <span><strong>${escapeHtml(s.schoolName)}</strong>${smallSample}</span>
            <span><strong>${display}</strong> <span class="subtle small">(${s.assessmentCount} assessments)</span></span>
          </div>
          <div class="progress">
            <b style="width:${Math.min(100, Math.max(0, val)).toFixed(1)}%; background:${color};"></b>
          </div>
        </div>
      `;
    })
    .join('');

  container.innerHTML = `<div class="hbar-list" role="list">${bars}</div>`;
  attachInteractiveHandlers(container);
}

export class DashboardAnalyticsController {
  private root: HTMLElement;
  private abortCtrl: AbortController | null = null;
  private requestSeq = 0;
  private currentData: DashboardAnalyticsPayload | null = null;
  private schoolSortMetric: 'completion' | 'score' | 'overdue' = 'completion';

  constructor(root: HTMLElement) {
    this.root = root;
  }

  public init(): void {
    const scriptEl = document.getElementById('analytics-initial-data');
    if (scriptEl && scriptEl.textContent) {
      try {
        this.currentData = JSON.parse(scriptEl.textContent) as DashboardAnalyticsPayload;
        this.renderCharts(this.currentData);
      } catch (e) {
        console.warn('Failed to parse initial analytics payload', e);
      }
    }

    this.bindControls();
  }

  private bindControls(): void {
    const form = this.root.querySelector<HTMLFormElement>('#analytics-filter-form');
    const refreshBtn = this.root.querySelector<HTMLButtonElement>('#btn-refresh-analytics');
    const clearBtn = this.root.querySelector<HTMLButtonElement>('#btn-clear-analytics');
    const dateFrom = this.root.querySelector<HTMLInputElement>('#ana-date-from');
    const dateTo = this.root.querySelector<HTMLInputElement>('#ana-date-to');
    const schoolSelect = this.root.querySelector<HTMLSelectElement>('#ana-school');
    const branchSelect = this.root.querySelector<HTMLSelectElement>('#ana-branch');
    const gradeSelect = this.root.querySelector<HTMLSelectElement>('#ana-grade');
    const sectionSelect = this.root.querySelector<HTMLSelectElement>('#ana-section');

    if (form) {
      form.addEventListener('submit', (e) => {
        e.preventDefault();
        this.fetchAndUpdate(false);
      });
    }

    if (refreshBtn) {
      refreshBtn.addEventListener('click', () => {
        this.fetchAndUpdate(true);
      });
    }

    if (clearBtn) {
      clearBtn.addEventListener('click', () => {
        if (form) {
          form.querySelectorAll<HTMLInputElement>('input[type="date"]').forEach((i) => (i.value = ''));
          form.querySelectorAll<HTMLSelectElement>('select').forEach((s) => {
            s.selectedIndex = 0;
          });
          const gran = form.querySelector<HTMLSelectElement>('#ana-granularity');
          if (gran) gran.value = 'month';
        }
        this.syncCascadingBranchOptions();
        this.syncCascadingSectionOptions();
        this.fetchAndUpdate(false);
      });
    }

    this.root.querySelectorAll<HTMLButtonElement>('[data-date-preset]').forEach((btn) => {
      btn.addEventListener('click', () => {
        const preset = btn.getAttribute('data-date-preset');
        const todayStr = btn.getAttribute('data-local-today') || new Date().toISOString().slice(0, 10);
        if (!dateFrom || !dateTo) return;
        if (preset === 'month') {
          dateFrom.value = `${todayStr.slice(0, 7)}-01`;
          dateTo.value = todayStr;
        } else if (preset === '30d') {
          const dt = new Date(todayStr + 'T00:00:00');
          dt.setDate(dt.getDate() - 29);
          dateFrom.value = dt.toISOString().slice(0, 10);
          dateTo.value = todayStr;
        } else if (preset === 'all') {
          dateFrom.value = '';
          dateTo.value = '';
        }
        this.fetchAndUpdate(false);
      });
    });

    if (schoolSelect && branchSelect) {
      schoolSelect.addEventListener('change', () => this.syncCascadingBranchOptions());
    }
    if (gradeSelect && sectionSelect) {
      gradeSelect.addEventListener('change', () => this.syncCascadingSectionOptions());
    }

    this.root.querySelectorAll<HTMLButtonElement>('[data-school-sort]').forEach((btn) => {
      btn.addEventListener('click', () => {
        const mode = btn.getAttribute('data-school-sort') as 'completion' | 'score' | 'overdue';
        if (mode) {
          this.schoolSortMetric = mode;
          this.root.querySelectorAll('[data-school-sort]').forEach((b) => b.classList.remove('primary'));
          btn.classList.add('primary');
          const el = this.root.querySelector<HTMLElement>('#chart-school-comparison');
          if (el && this.currentData) {
            renderSchoolComparisonChart(el, this.currentData.schoolComparison, this.schoolSortMetric);
          }
        }
      });
    });
  }

  private syncCascadingBranchOptions(): void {
    const schoolSelect = this.root.querySelector<HTMLSelectElement>('#ana-school');
    const branchSelect = this.root.querySelector<HTMLSelectElement>('#ana-branch');
    if (!schoolSelect || !branchSelect) return;
    const schoolId = schoolSelect.value;
    Array.from(branchSelect.options).forEach((opt) => {
      const parentId = opt.getAttribute('data-parent-id');
      if (!opt.value || !schoolId || !parentId) {
        opt.hidden = false;
      } else {
        opt.hidden = parentId !== schoolId;
      }
    });
    if (branchSelect.selectedOptions[0]?.hidden) branchSelect.value = '';
  }

  private syncCascadingSectionOptions(): void {
    const gradeSelect = this.root.querySelector<HTMLSelectElement>('#ana-grade');
    const sectionSelect = this.root.querySelector<HTMLSelectElement>('#ana-section');
    if (!gradeSelect || !sectionSelect) return;
    const gradeId = gradeSelect.value;
    Array.from(sectionSelect.options).forEach((opt) => {
      const parentId = opt.getAttribute('data-parent-id');
      if (!opt.value || !gradeId || !parentId) {
        opt.hidden = false;
      } else {
        opt.hidden = parentId !== gradeId;
      }
    });
    if (sectionSelect.selectedOptions[0]?.hidden) sectionSelect.value = '';
  }

  private showError(message: string | null): void {
    const errBox = this.root.querySelector<HTMLElement>('#analytics-error-banner');
    if (!errBox) return;
    if (!message) {
      errBox.hidden = true;
      errBox.textContent = '';
    } else {
      errBox.hidden = false;
      errBox.innerHTML = `<b>Unable to update analytics:</b> ${escapeHtml(message)}`;
    }
  }

  private buildQueryString(): { qs: string; validationError: string | null } {
    const form = this.root.querySelector<HTMLFormElement>('#analytics-filter-form');
    if (!form) return { qs: '', validationError: null };

    const fd = new FormData(form);
    const dFrom = (fd.get('dateFrom') as string || '').trim();
    const dTo = (fd.get('dateTo') as string || '').trim();

    if (dFrom && dTo && dFrom > dTo) {
      return { qs: '', validationError: 'From Date cannot be later than To Date.' };
    }

    const params = new URLSearchParams();
    fd.forEach((val, key) => {
      const str = String(val).trim();
      if (str) params.set(key, str);
    });
    return { qs: params.toString(), validationError: null };
  }

  public async fetchAndUpdate(isRefresh: boolean): Promise<void> {
    const { qs, validationError } = this.buildQueryString();
    if (validationError) {
      this.showError(validationError);
      return;
    }

    this.showError(null);

    if (this.abortCtrl) {
      this.abortCtrl.abort();
    }
    this.abortCtrl = new AbortController();
    const seq = ++this.requestSeq;

    const refreshBtn = this.root.querySelector<HTMLButtonElement>('#btn-refresh-analytics');
    const applyBtn = this.root.querySelector<HTMLButtonElement>('#btn-apply-analytics');
    const loadingBadge = this.root.querySelector<HTMLElement>('#analytics-loading-indicator');
    const dataEndpoint = this.root.getAttribute('data-analytics-endpoint') || '/analytics/data';

    if (refreshBtn) {
      refreshBtn.disabled = true;
      refreshBtn.textContent = isRefresh ? '↻ Refreshing...' : '↻ Refresh Data';
    }
    if (applyBtn) applyBtn.disabled = true;
    if (loadingBadge) loadingBadge.hidden = false;

    try {
      const url = qs ? `${dataEndpoint}?${qs}` : dataEndpoint;
      const resp = await fetch(url, {
        method: 'GET',
        headers: { 'Accept': 'application/json', 'X-Requested-With': 'XMLHttpRequest' },
        cache: 'no-store',
        signal: this.abortCtrl.signal
      });

      const json = await resp.json();
      if (seq !== this.requestSeq) return; // Stale response guard

      if (!resp.ok || !json.success || !json.data) {
        this.showError(json?.message || `Failed to load analytics (status ${resp.status}).`);
        return;
      }

      this.currentData = json.data as DashboardAnalyticsPayload;
      this.updateDom(this.currentData);

      // Update browser URL so reload & back/forward preserve applied filters
      const pageBase = window.location.pathname;
      const newUrl = qs ? `${pageBase}?${qs}` : pageBase;
      if (window.location.pathname + window.location.search !== newUrl) {
        window.history.replaceState(null, '', newUrl);
      }
    } catch (err: any) {
      if (err?.name === 'AbortError') return;
      if (seq !== this.requestSeq) return;
      this.showError(err?.message || 'Network error while refreshing analytics.');
    } finally {
      if (seq === this.requestSeq) {
        if (refreshBtn) {
          refreshBtn.disabled = false;
          refreshBtn.textContent = '↻ Refresh Data';
        }
        if (applyBtn) applyBtn.disabled = false;
        if (loadingBadge) loadingBadge.hidden = true;
      }
    }
  }

  private updateDom(data: DashboardAnalyticsPayload): void {
    const scopeEl = this.root.querySelector<HTMLElement>('#analytics-scope-summary');
    const periodEl = this.root.querySelector<HTMLElement>('#analytics-period-summary');
    const sessionEl = this.root.querySelector<HTMLElement>('#analytics-session-summary');
    const updatedEl = this.root.querySelector<HTMLElement>('#analytics-last-updated');

    if (scopeEl) scopeEl.textContent = data.context.scopeSummary;
    if (periodEl) periodEl.textContent = data.context.periodSummary;
    if (sessionEl) sessionEl.textContent = data.context.sessionSummary;
    if (updatedEl) updatedEl.textContent = data.context.lastUpdatedDisplay;

    const kpiGrid = this.root.querySelector<HTMLElement>('#analytics-kpi-grid');
    if (kpiGrid) {
      kpiGrid.innerHTML = data.kpis.map((k) => {
        const valColor = k.tone === 'green' ? 'var(--green)'
          : k.tone === 'blue' ? 'var(--blue)'
          : k.tone === 'amber' ? 'var(--amber)'
          : k.tone === 'red' ? 'var(--red)'
          : k.tone === 'purple' ? 'var(--purple)' : 'var(--ink)';
        const tagOpen = k.drillDownUrl ? `<a href="${escapeHtml(k.drillDownUrl)}" class="card metric clickable">` : '<div class="card metric">';
        const tagClose = k.drillDownUrl ? '</a>' : '</div>';
        return `${tagOpen}
          <div class="k">${escapeHtml(k.title)}</div>
          <div class="v" style="color:${valColor};">${escapeHtml(k.valueDisplay)}</div>
          <div class="sub">${escapeHtml(k.subtext)}</div>
        ${tagClose}`;
      }).join('');
    }

    const attentionList = this.root.querySelector<HTMLElement>('#analytics-needs-attention');
    if (attentionList) {
      if (!data.needsAttention || data.needsAttention.length === 0) {
        attentionList.innerHTML = `
          <div class="empty-state" style="padding:20px; text-align:center; color:var(--muted);">
            <strong>Nothing urgent right now</strong>
            <div class="subtle small" style="margin-top:4px;">All items in the selected period are on track.</div>
          </div>`;
      } else {
        attentionList.innerHTML = data.needsAttention.map((item) => {
          const badgeTone = item.tone === 'red' ? 'red' : item.tone === 'blue' ? 'blue' : item.tone === 'purple' ? 'purple' : 'amber';
          return `
            <div class="attention-row">
              <div class="attention-main">
                <div class="attention-cat">
                  <span class="tag ${badgeTone}">${escapeHtml(item.category)}</span>
                  ${item.dueLabel ? `<span class="subtle small">${escapeHtml(item.dueLabel)}</span>` : ''}
                </div>
                <strong>${escapeHtml(item.title)}</strong>
                <div class="subtle small">${escapeHtml(item.detail)}</div>
              </div>
              <a href="${escapeHtml(item.drillDownUrl)}" class="btn sm">${escapeHtml(item.actionLabel)}</a>
            </div>
          `;
        }).join('');
      }
    }

    const obsSummaryEl = this.root.querySelector<HTMLElement>('#analytics-obs-summary');
    if (obsSummaryEl && data.teacherObservations) {
      const o = data.teacherObservations;
      obsSummaryEl.innerHTML = o.isTeacherSelfView
        ? `<span>Released: <strong>${o.releasedCount}</strong></span> · <span>Acknowledged: <strong>${o.acknowledgedCount}</strong></span> · <span>Awaiting Ack: <strong>${o.releasedNotAcknowledgedCount}</strong></span> · <span>Avg Score: <strong>${formatPct(o.averageApprovedScore, 2)}</strong></span>`
        : `<span>Total: <strong>${o.totalObservationsCount}</strong></span> · <span>Approved: <strong>${o.approvedCount}</strong></span> · <span>Awaiting Release: <strong>${o.awaitingReleaseCount}</strong></span> · <span>Acknowledged: <strong>${o.acknowledgedCount}</strong></span> · <span>Avg Score: <strong>${formatPct(o.averageApprovedScore, 2)}</strong></span>`;
    }

    const caSummaryEl = this.root.querySelector<HTMLElement>('#analytics-ca-summary');
    if (caSummaryEl && data.correctiveActions) {
      const c = data.correctiveActions;
      caSummaryEl.innerHTML = `<span>Total: <strong>${c.totalActionsCount}</strong></span> · <span>Open: <strong>${c.openCount}</strong></span> · <span>In Progress: <strong>${c.inProgressCount}</strong></span> · <span>Awaiting Verify: <strong>${c.awaitingVerificationCount}</strong></span> · <span>Returned: <strong>${c.returnedForWorkCount}</strong></span> · <span>Overdue: <strong style="color:${c.overdueOpenCount > 0 ? 'var(--red)' : 'inherit'};">${c.overdueOpenCount}</strong></span> · <span>Closure: <strong>${formatPct(c.closureRate, 1)}</strong> (${c.closedCount}/${c.eligibleForClosureCount})</span>`;
    }

    const stuEl = this.root.querySelector<HTMLElement>('#analytics-student-summary');
    if (stuEl && data.studentProgress) {
      const sp = data.studentProgress;
      const rowsHtml = (sp.gradeSectionSummaries || []).map((g: any) => `
        <tr>
          <td><strong>${escapeHtml(g.gradeName)}</strong>${g.sectionName && g.sectionName !== '-' ? ` · ${escapeHtml(g.sectionName)}` : ''}</td>
          <td>${g.scheduledTasksCount}</td>
          <td>${g.distinctStudentsAssessed}</td>
          <td><strong>${g.assessmentCount}</strong></td>
          <td><span class="tag green">${g.approvedCount}</span></td>
          <td>${g.overdueCount > 0 ? `<span class="tag red">${g.overdueCount}</span>` : '0'}</td>
          <td>${formatPct(g.completionRate, 1)}</td>
          <td>${formatPct(g.averageApprovedScore, 2)}</td>
        </tr>
      `).join('');

      stuEl.innerHTML = `
        <div class="analytics-mini-stats">
          <span>Tasks: <strong>${sp.scheduledTasksCount}</strong></span>
          <span>Distinct Students: <strong>${sp.distinctStudentsAssessed}</strong></span>
          <span>Individual Assessments: <strong>${sp.assessmentCount}</strong></span>
          <span>Completion: <strong>${formatPct(sp.completionRate, 1)}</strong> (${sp.approvedCount}/${sp.assessmentCount})</span>
          <span>Avg Score: <strong>${formatPct(sp.averageApprovedScore, 2)}</strong></span>
        </div>
        ${rowsHtml ? `
          <div class="table-wrap" style="margin-top:10px;">
            <table class="tbl">
              <thead>
                <tr><th>Grade / Section</th><th>Tasks</th><th>Students</th><th>Assessments</th><th>Approved</th><th>Overdue</th><th>Completion</th><th>Avg Score</th></tr>
              </thead>
              <tbody>${rowsHtml}</tbody>
            </table>
          </div>` : '<div class="chart-empty-state" style="padding:20px;"><div class="chart-empty-title">No student assessments for this period</div></div>'}
      `;
    }

    const tfEl = this.root.querySelector<HTMLElement>('#analytics-teacher-forms-summary');
    if (tfEl && data.teacherFormsProgress) {
      const tf = data.teacherFormsProgress;
      const itemsHtml = (tf.recentItems || []).map((item: any) => `
        <div class="attention-row">
          <div class="attention-main">
            <div class="attention-cat">
              <span class="tag ${item.status === 'Draft' ? (item.isOverdue ? 'red' : 'amber') : (item.status === 'Reviewed' ? 'green' : 'blue')}">${escapeHtml(item.status)}</span>
              <span class="subtle small">${escapeHtml(item.gradeSubjectLabel)}</span>
            </div>
            <strong>${escapeHtml(item.title)}</strong>
            <div class="subtle small">${escapeHtml(item.teacherName)}${item.dueDate ? ` · Due ${new Date(item.dueDate).toLocaleDateString()}` : ''}</div>
          </div>
          <a href="${escapeHtml(item.drillDownUrl)}" class="btn sm">${item.status === 'Draft' ? 'Open →' : 'View →'}</a>
        </div>
      `).join('');

      tfEl.innerHTML = `
        <div class="analytics-mini-stats">
          <span>Total Forms: <strong>${tf.totalFormsCount}</strong></span>
          <span>Draft: <strong>${tf.draftCount}</strong></span>
          <span>Submitted: <strong>${tf.submittedCount}</strong></span>
          <span>Reviewed: <strong>${tf.reviewedCount}</strong></span>
          <span>Overdue Drafts: <strong style="color:${tf.overdueDraftCount > 0 ? 'var(--red)' : 'inherit'};">${tf.overdueDraftCount}</strong></span>
          <span>Submission Rate: <strong>${formatPct(tf.submissionRate, 1)}</strong> (${tf.submittedCount + tf.reviewedCount}/${tf.totalFormsCount})</span>
        </div>
        <div class="subtle small" style="margin-top:8px;">${escapeHtml(tf.limitationNote)}</div>
        ${itemsHtml ? `<div style="margin-top:10px; display:flex; flex-direction:column; gap:8px;">${itemsHtml}</div>` : ''}
      `;
    }

    const schoolTableEl = this.root.querySelector<HTMLElement>('#analytics-school-comparison-table');
    if (schoolTableEl && data.schoolComparison) {
      const cmp = data.schoolComparison;
      if (!cmp.schools || cmp.schools.length === 0) {
        schoolTableEl.innerHTML = '<div class="subtle small">No authorized schools matched these filters.</div>';
      } else {
        const rowsHtml = cmp.schools.map((s) => `
          <tr>
            <td><strong>${escapeHtml(s.schoolName)}</strong><div class="subtle small">${escapeHtml(s.schoolCode)} · ${s.branchCount} campus(es)</div></td>
            <td><strong>${s.assessmentCount}</strong><div class="subtle small">${s.scheduledTasksCount} task(s)</div></td>
            <td><span class="tag green">${s.approvedCount}</span></td>
            <td>${formatPct(s.completionRate, 1)}</td>
            <td>${formatPct(s.averageApprovedScore, 2)}<div class="subtle small">${s.scoredAssessmentsCount} scored</div></td>
            <td>${s.overdueAssessmentsCount > 0 ? `<span class="tag red">${s.overdueAssessmentsCount}</span>` : '0'}</td>
            <td>${s.openCorrectiveActionsCount}${s.overdueCorrectiveActionsCount > 0 ? ` <span class="tag red">${s.overdueCorrectiveActionsCount} overdue</span>` : ''}</td>
            <td>${s.drillDownUrl ? `<a href="${escapeHtml(s.drillDownUrl)}" class="btn sm">Drill Down →</a>` : ''}</td>
          </tr>
        `).join('');
        schoolTableEl.innerHTML = `
          <div class="table-wrap">
            <table class="tbl">
              <thead>
                <tr><th>School</th><th>Assessments</th><th>Approved</th><th>Completion</th><th>Avg Score</th><th>Overdue</th><th>Open Actions</th><th></th></tr>
              </thead>
              <tbody>${rowsHtml}</tbody>
            </table>
          </div>
        `;
      }
    }

    this.renderCharts(data);
  }

  public renderCharts(data: DashboardAnalyticsPayload): void {
    const statusEl = this.root.querySelector<HTMLElement>('#chart-status-distribution');
    if (statusEl) renderStatusDistributionChart(statusEl, data.assessmentStatusDistribution);

    const trendEl = this.root.querySelector<HTMLElement>('#chart-completion-trend');
    if (trendEl) renderCompletionTrendChart(trendEl, data.completionTrend);

    const coordEl = this.root.querySelector<HTMLElement>('#chart-coordinator-workload');
    if (coordEl) renderCoordinatorComparisonChart(coordEl, data.coordinatorComparison);

    const obsStatusEl = this.root.querySelector<HTMLElement>('#chart-observation-status');
    if (obsStatusEl && data.teacherObservations) {
      renderSegmentedBarChart(
        obsStatusEl,
        data.teacherObservations.statusSegments,
        data.teacherObservations.isTeacherSelfView
          ? data.teacherObservations.releasedCount
          : data.teacherObservations.totalObservationsCount,
        'No teacher observations found for this period'
      );
    }

    const caStatusEl = this.root.querySelector<HTMLElement>('#chart-corrective-status');
    if (caStatusEl && data.correctiveActions) {
      renderSegmentedBarChart(
        caStatusEl,
        data.correctiveActions.statusSegments,
        data.correctiveActions.totalActionsCount,
        'No corrective actions found for this period'
      );
    }

    const caPriorityEl = this.root.querySelector<HTMLElement>('#chart-corrective-priority');
    if (caPriorityEl && data.correctiveActions) {
      renderPriorityBarChart(caPriorityEl, data.correctiveActions.priorityBreakdown);
    }

    const schoolCmpEl = this.root.querySelector<HTMLElement>('#chart-school-comparison');
    if (schoolCmpEl && data.schoolComparison) {
      renderSchoolComparisonChart(schoolCmpEl, data.schoolComparison, this.schoolSortMetric);
    }
  }
}

export function initDashboardAnalytics(): void {
  const roots = document.querySelectorAll<HTMLElement>('[data-dashboard-analytics-root]');
  roots.forEach((root) => {
    const ctrl = new DashboardAnalyticsController(root);
    ctrl.init();
  });
}
