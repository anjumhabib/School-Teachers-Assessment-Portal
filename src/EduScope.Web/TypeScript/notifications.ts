interface NotificationItemDto {
  id: string;
  categoryLabel: string;
  icon: string;
  title: string;
  message: string;
  openUrl: string;
  isRead: boolean;
  createdAtLocalDisplay: string;
  relativeTimeDisplay: string;
}

interface NotificationSummaryDto {
  unreadCount: number;
  recent: NotificationItemDto[];
}

function getCsrfToken(): string {
  const meta = document.querySelector('meta[name="csrf-token"]');
  return meta?.getAttribute('content') || '';
}

function escapeHtml(text: string): string {
  const div = document.createElement('div');
  div.textContent = text;
  return div.innerHTML;
}

export function initNotifications(): void {
  const bellBtn = document.getElementById('btn-notif-bell') as HTMLButtonElement | null;
  const dropdown = document.getElementById('notif-dropdown');
  const badge = document.getElementById('unread-notifications-count');
  const listEl = document.getElementById('notif-dropdown-list');
  const markAllBtn = document.getElementById('btn-notif-mark-all') as HTMLButtonElement | null;

  if (!bellBtn || !dropdown || !badge || !listEl) return;

  let isOpen = false;
  let cachedSummary: NotificationSummaryDto | null = null;

  const updateBadge = (count: number) => {
    const safeCount = Math.max(0, Number(count) || 0);
    badge.textContent = safeCount > 99 ? '99+' : String(safeCount);
    badge.hidden = safeCount === 0;
    bellBtn.setAttribute(
      'aria-label',
      safeCount > 0 ? `Notifications (${safeCount} unread)` : 'Notifications'
    );
    if (markAllBtn) {
      markAllBtn.hidden = safeCount === 0;
    }
  };

  const renderDropdownList = (summary: NotificationSummaryDto) => {
    updateBadge(summary.unreadCount);

    if (!summary.recent || summary.recent.length === 0) {
      listEl.innerHTML = `
        <div class="notif-empty">
          <div class="notif-empty-title">You're all caught up</div>
          <div class="notif-empty-sub">New task, review, and observation alerts will appear here.</div>
        </div>
      `;
      return;
    }

    listEl.innerHTML = summary.recent
      .map((item) => {
        const unreadClass = item.isRead ? 'read' : 'unread';
        const markBtn = item.isRead
          ? ''
          : `<button type="button" class="notif-item-read-btn" data-notif-read="${escapeHtml(item.id)}" aria-label="Mark as read">Mark as read</button>`;
        const unreadDot = item.isRead ? '' : '<span class="notif-dot" aria-hidden="true"></span>';

        return `
          <div class="notif-item ${unreadClass}" data-notif-id="${escapeHtml(item.id)}">
            <div class="notif-item-top">
              <span class="notif-item-cat">${escapeHtml(item.icon)} ${escapeHtml(item.categoryLabel)}</span>
              <span class="notif-item-time">${escapeHtml(item.createdAtLocalDisplay || item.relativeTimeDisplay)}</span>
            </div>
            <a href="${escapeHtml(item.openUrl)}" class="notif-item-link">
              <div class="notif-item-title">${unreadDot}${escapeHtml(item.title)}</div>
              <div class="notif-item-msg">${escapeHtml(item.message)}</div>
            </a>
            ${markBtn ? `<div class="notif-item-actions">${markBtn}</div>` : ''}
          </div>
        `;
      })
      .join('');
  };

  const loadSummary = async () => {
    try {
      const resp = await fetch('/notifications/summary?take=8', {
        headers: { Accept: 'application/json' },
        credentials: 'same-origin'
      });
      if (!resp.ok) return;
      const data: NotificationSummaryDto = await resp.json();
      cachedSummary = data;
      renderDropdownList(data);
    } catch {
      // Fail silently on background summary load; user can still click View All
    }
  };

  const setOpen = (open: boolean) => {
    isOpen = open;
    dropdown.hidden = !open;
    bellBtn.setAttribute('aria-expanded', open ? 'true' : 'false');
    if (open) {
      loadSummary();
    }
  };

  bellBtn.addEventListener('click', (e) => {
    e.stopPropagation();
    setOpen(!isOpen);
  });

  dropdown.addEventListener('click', (e) => {
    e.stopPropagation();
  });

  document.addEventListener('click', () => {
    if (isOpen) setOpen(false);
  });

  document.addEventListener('keydown', (e) => {
    if (e.key === 'Escape' && isOpen) {
      setOpen(false);
      bellBtn.focus();
    }
  });

  listEl.addEventListener('click', async (e) => {
    const target = e.target as HTMLElement | null;
    const btn = target?.closest('[data-notif-read]') as HTMLButtonElement | null;
    if (!btn) return;
    e.preventDefault();
    e.stopPropagation();

    const id = btn.getAttribute('data-notif-read');
    if (!id) return;
    btn.disabled = true;

    try {
      const resp = await fetch(`/notifications/${encodeURIComponent(id)}/read`, {
        method: 'POST',
        headers: {
          Accept: 'application/json',
          'X-Requested-With': 'XMLHttpRequest',
          RequestVerificationToken: getCsrfToken()
        },
        credentials: 'same-origin'
      });
      if (resp.ok) {
        const json = await resp.json();
        if (cachedSummary && json?.data) {
          cachedSummary.unreadCount = json.data.unreadCount;
          const found = cachedSummary.recent.find((x) => x.id === id);
          if (found) found.isRead = true;
          renderDropdownList(cachedSummary);
        } else {
          await loadSummary();
        }
      }
    } finally {
      btn.disabled = false;
    }
  });

  if (markAllBtn) {
    markAllBtn.addEventListener('click', async (e) => {
      e.preventDefault();
      markAllBtn.disabled = true;
      try {
        const resp = await fetch('/notifications/read-all', {
          method: 'POST',
          headers: {
            Accept: 'application/json',
            'X-Requested-With': 'XMLHttpRequest',
            RequestVerificationToken: getCsrfToken()
          },
          credentials: 'same-origin'
        });
        if (resp.ok && cachedSummary) {
          cachedSummary.unreadCount = 0;
          cachedSummary.recent.forEach((x) => (x.isRead = true));
          renderDropdownList(cachedSummary);
        }
      } finally {
        markAllBtn.disabled = false;
      }
    });
  }

  // Initial unread count & recent items load from authoritative server endpoint
  loadSummary();
}
