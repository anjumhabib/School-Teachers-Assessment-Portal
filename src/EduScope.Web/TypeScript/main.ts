import { ApiClient } from './api/apiClient';
import { showToast, openModal, closeModal } from './components/ui';
import { initDashboardAnalytics } from './charts/dashboardAnalytics';
import { initNotifications } from './notifications';

export const PAGE_ROUTES: Record<string, string> = {
  'overview': '/dashboard',
  'dashboard': '/dashboard',
  'platform': '/platform',
  'org-dashboard': '/organization/dashboard',
  'tasks': '/tasks',
  'calendar': '/calendar',
  'assessments': '/assessments',
  'teacherForms': '/teacher-forms',
  'observations': '/observations',
  'academic': '/academic',
  'students': '/students',
  'directory': '/staff',
  'staff': '/staff',
  'templates': '/templates',
  'assignments': '/assignments',
  'reviews': '/reviews',
  'actions': '/corrective-actions',
  'corrective-actions': '/corrective-actions',
  'reports': '/reports',
  'insights': '/analytics',
  'analytics': '/analytics',
  'notifications': '/notifications',
  'settings': '/settings',
  'audit': '/audit',
  'tenants': '/platform/organizations',
  'packages': '/platform/packages',
  'subscriptions': '/platform/subscriptions'
};

export class EduScopeApp {
  public currentRole: string = 'Principal';
  public currentPage: string = 'overview';
  public isPhoneMode: boolean = false;
  private isInitialized: boolean = false;

  public init(): void {
    if (this.isInitialized) return;
    this.isInitialized = true;

    console.log('✦ EduScope Academic Monitoring Client Initialized');

    // Detect active module from server-rendered metadata or current URL pathname
    const serverActive = (window as any).EDUSCOPE_ACTIVE_MODULE;
    if (serverActive && typeof serverActive === 'string') {
      this.currentPage = serverActive;
    } else {
      const path = window.location.pathname.toLowerCase();
      for (const [key, route] of Object.entries(PAGE_ROUTES)) {
        if (path === route || (route !== '/dashboard' && path.startsWith(route + '/'))) {
          this.currentPage = key;
          break;
        }
      }
    }

    const serverRole = (window as any).EDUSCOPE_USER_ROLE;
    if (serverRole && typeof serverRole === 'string') {
      this.currentRole = serverRole;
    }

    this.bindEvents();
    this.updateActiveNavState();
    this.checkSession();
    initDashboardAnalytics();
    initNotifications();
  }

  private bindEvents(): void {
    // Phone preview toggle
    const phoneToggle = document.getElementById('btn-phone-toggle');
    if (phoneToggle) {
      phoneToggle.addEventListener('click', () => {
        this.isPhoneMode = !this.isPhoneMode;
        document.body.classList.toggle('phone-mode', this.isPhoneMode);
        phoneToggle.textContent = this.isPhoneMode ? '▣ Desktop' : '▯ Phone Preview';
        showToast(this.isPhoneMode ? 'Phone preview mode activated' : 'Desktop view restored');
      });
    }

    // Mobile menu toggle & overlay
    const menuToggle = document.getElementById('btn-menu-toggle');
    const sidebar = document.querySelector('.sidebar');
    const overlay = document.getElementById('sidebar-overlay');

    if (menuToggle && sidebar) {
      menuToggle.addEventListener('click', () => {
        const isOpen = sidebar.classList.toggle('open');
        if (overlay) overlay.classList.toggle('active', isOpen);
      });
    }

    if (overlay && sidebar) {
      overlay.addEventListener('click', () => {
        sidebar.classList.remove('open');
        overlay.classList.remove('active');
      });
    }

    // Global navigation delegation: handles .nav-btn, .bottom-nav button/a, and [data-page]
    document.addEventListener('click', (e) => {
      const targetEl = (e.target as HTMLElement).closest('[data-page]') as HTMLElement | null;
      if (targetEl) {
        if (sidebar) sidebar.classList.remove('open');
        if (overlay) overlay.classList.remove('active');

        // Check if clicked element or parent is a link with real href
        const anchor = (e.target as HTMLElement).closest('a') as HTMLAnchorElement | null;
        const href = anchor?.getAttribute('href');
        if (href && href !== '#' && !href.startsWith('javascript:')) {
          // Normal link navigation - let the browser navigate naturally!
          return;
        }

        const page = targetEl.getAttribute('data-page');
        if (page) {
          e.preventDefault();
          this.navigateTo(page);
        }
      }
    });

    // Academic setup tabs delegation
    document.addEventListener('click', (e) => {
      const tabBtn = (e.target as HTMLElement).closest('.academic-tab-btn') as HTMLElement | null;
      if (tabBtn) {
        const tab = tabBtn.getAttribute('data-academic-tab');
        if (tab) {
          e.preventDefault();
          this.switchAcademicTab(tab);
        }
      }
    });
  }

  public navigateTo(page: string): void {
    const route = PAGE_ROUTES[page] || `/${page}`;
    const currentPath = window.location.pathname.toLowerCase();

    // If current path is already at this route, stay on page and toggle local view if present
    const isSameRoute = currentPath === route || (currentPath === '/' && route === '/dashboard');
    if (!isSameRoute) {
      window.location.href = route;
      return;
    }

    this.currentPage = page;
    this.updateActiveNavState();

    // Show/hide module views if multiple exist in single-page mode
    const views = document.querySelectorAll('.module-view');
    if (views.length > 1) {
      views.forEach((mv) => {
        mv.classList.add('hidden');
      });

      const targetView = document.getElementById(`view-${page}`);
      if (targetView) {
        targetView.classList.remove('hidden');
      } else {
        console.warn(`View #view-${page} not found in DOM`);
      }
    }

    // Scroll main window/container to top
    const main = document.querySelector('.main');
    if (main) main.scrollTop = 0;
    window.scrollTo({ top: 0, behavior: 'smooth' });
  }

  public switchAcademicTab(tab: string): void {
    document.querySelectorAll('.academic-tab-btn').forEach((btn) => {
      if (btn.getAttribute('data-academic-tab') === tab) {
        btn.classList.add('active');
      } else {
        btn.classList.remove('active');
      }
    });

    document.querySelectorAll('.academic-tab-content').forEach((content) => {
      content.classList.add('hidden');
    });

    const activeContent = document.getElementById(`academic-tab-${tab}`);
    if (activeContent) {
      activeContent.classList.remove('hidden');
    }
  }

  public updateActiveNavState(): void {
    // Update active state on sidebar nav buttons/links
    document.querySelectorAll('.nav-btn').forEach((b) => {
      if (b.getAttribute('data-page') === this.currentPage) {
        b.classList.add('active');
      } else {
        b.classList.remove('active');
      }
    });

    // Update active state on phone mode bottom nav
    document.querySelectorAll('.bottom-nav button, .bottom-nav a').forEach((b) => {
      if (b.getAttribute('data-page') === this.currentPage) {
        b.classList.add('active');
      } else {
        b.classList.remove('active');
      }
    });
  }

  public filterNavigationByRole(): void {
    // Server-rendered navigation via INavigationService is authoritative
    this.updateActiveNavState();
  }

  public showToast(message: string, durationMs?: number): void {
    showToast(message, durationMs);
  }

  public openModal(title: string, bodyHtml: string, footerHtml?: string): void {
    openModal(title, bodyHtml, footerHtml);
  }

  public closeModal(): void {
    closeModal();
  }

  private async checkSession(): Promise<void> {
    const dot = document.getElementById('api-status-dot');
    const text = document.getElementById('api-status-text');

    try {
      const startTime = performance.now();
      const health = await ApiClient.get<{ status: string; version: string; environment: string }>('/api/v1/health');
      const latencyMs = Math.round(performance.now() - startTime);

      if (health.success && health.data?.status === 'Healthy') {
        console.log(`✓ API health verified in ${latencyMs}ms:`, health.data);
        if (dot) dot.style.background = '#16866a';
        if (text) text.textContent = `API Online (${latencyMs}ms)`;
      } else {
        if (dot) dot.style.background = '#bf4351';
        if (text) text.textContent = 'API Degraded';
      }
    } catch (err) {
      console.warn('API health check error:', err);
      if (dot) dot.style.background = '#bf4351';
      if (text) text.textContent = 'API Offline';
    }

    // Attach click handler to status button
    const statusBtn = document.getElementById('btn-api-status');
    if (statusBtn && !statusBtn.hasAttribute('data-bound')) {
      statusBtn.setAttribute('data-bound', 'true');
      statusBtn.addEventListener('click', () => this.runApiSmokeTest());
    }
  }

  public async runApiSmokeTest(): Promise<void> {
    const baseUrl = ApiClient.getBaseUrl() || window.location.origin;

    openModal(
      'Live API & Backend Connectivity Smoke Test',
      `
      <div style="font-family: monospace; font-size: 13px; line-height: 1.6;">
        <div class="callout" style="margin-bottom: 15px;">
          <b>Target API Endpoint:</b> <a href="${baseUrl}/api/v1/health" target="_blank">${baseUrl}</a><br>
          <b>Client Runtime:</b> Browser Fetch + JWT Bearer Token Storage<br>
          <b>Database Target:</b> Microsoft SQL Server (EduScopeDb)
        </div>

        <div id="smoke-step-health" style="margin: 10px 0; padding: 10px; border-radius: 8px; background: #f8faff; border: 1px solid #e2ebf8;">
          ⏳ <b>Step 1: Health Check</b> (GET /api/v1/health)...
        </div>
        <div id="smoke-step-login" style="margin: 10px 0; padding: 10px; border-radius: 8px; background: #f8faff; border: 1px solid #e2ebf8;">
          ⏳ <b>Step 2: Database Authentication</b> (POST /api/v1/auth/login)...
        </div>
        <div id="smoke-step-me" style="margin: 10px 0; padding: 10px; border-radius: 8px; background: #f8faff; border: 1px solid #e2ebf8;">
          ⏳ <b>Step 3: Authenticated Claims Verification</b> (GET /api/v1/auth/me)...
        </div>

        <div id="smoke-summary" style="margin-top: 15px;"></div>
      </div>
      `,
      `<button class="btn sm" id="btn-rerun-smoke">Re-run Tests</button><button class="btn sm primary" onclick="EduScope.closeModal()">Close</button>`
    );

    document.getElementById('btn-rerun-smoke')?.addEventListener('click', () => this.runApiSmokeTest());

    const stepHealth = document.getElementById('smoke-step-health');
    const stepLogin = document.getElementById('smoke-step-login');
    const stepMe = document.getElementById('smoke-step-me');
    const summary = document.getElementById('smoke-summary');

    // Step 1: Health
    try {
      const t0 = performance.now();
      const health = await ApiClient.get<{ status: string; version: string; environment: string; timestamp: string }>('/api/v1/health');
      const msHealth = Math.round(performance.now() - t0);

      if (health.success) {
        if (stepHealth) {
          stepHealth.style.background = '#eaf7f2';
          stepHealth.style.borderColor = '#b7e4d2';
          stepHealth.innerHTML = `✅ <b>Step 1: Health Check Passed (${msHealth}ms)</b><br><small style="color:#16866a">Status: ${health.data?.status} | Version: ${health.data?.version} | Environment: ${health.data?.environment}</small>`;
        }
      } else {
        if (stepHealth) {
          stepHealth.style.background = '#fef0f1';
          stepHealth.innerHTML = `❌ <b>Step 1: Health Check Failed</b><br><small style="color:#bf4351">${health.message}</small>`;
        }
        return;
      }

      // Step 2: Login
      const t1 = performance.now();
      const login = await ApiClient.post<{ token: string; user: { fullName: string; role: string; email: string; tenantName: string } }>(
        '/api/v1/auth/login',
        { email: 'nadia@greenfield.edu.pk', password: 'Password123!' }
      );
      const msLogin = Math.round(performance.now() - t1);

      if (login.success && login.data?.token) {
        ApiClient.setToken(login.data.token);
        if (stepLogin) {
          stepLogin.style.background = '#eaf7f2';
          stepLogin.style.borderColor = '#b7e4d2';
          stepLogin.innerHTML = `✅ <b>Step 2: Database Authentication Passed (${msLogin}ms)</b><br><small style="color:#16866a">Authenticated User: ${login.data.user.fullName} (${login.data.user.email}) | Role: ${login.data.user.role} | Tenant: ${login.data.user.tenantName}</small>`;
        }
      } else {
        if (stepLogin) {
          stepLogin.style.background = '#fef0f1';
          stepLogin.innerHTML = `❌ <b>Step 2: Login Failed</b><br><small style="color:#bf4351">${login.message}</small>`;
        }
        return;
      }

      // Step 3: Protected /me
      const t2 = performance.now();
      const me = await ApiClient.get<{ id: string; email: string; fullName: string; role: string; isPlatformAdmin: boolean; permissions: string[] }>('/api/v1/auth/me');
      const msMe = Math.round(performance.now() - t2);

      if (me.success && me.data) {
        if (stepMe) {
          stepMe.style.background = '#eaf7f2';
          stepMe.style.borderColor = '#b7e4d2';
          stepMe.innerHTML = `✅ <b>Step 3: Protected Claims Verification Passed (${msMe}ms)</b><br><small style="color:#16866a">JWT Token Validated by Server | Subject: ${me.data.fullName} | User ID: ${me.data.id}</small>`;
        }

        if (summary) {
          summary.innerHTML = `
            <div style="padding: 12px; background: #eaf7f2; border: 1px solid #16866a; border-radius: 10px; color: #16866a; font-weight: bold; text-align: center;">
              🎉 Live API-to-Web Communication Verified End-to-End!<br>
              <span style="font-size: 11px; font-weight: normal;">Browser Fetch ↔ Web API (HTTPS) ↔ ASP.NET Identity ↔ SQL Server ↔ JWT Authorizer</span>
            </div>
          `;
        }
      } else {
        if (stepMe) {
          stepMe.style.background = '#fef0f1';
          stepMe.innerHTML = `❌ <b>Step 3: Protected Authorization Check Failed</b><br><small style="color:#bf4351">${me.message}</small>`;
        }
      }
    } catch (e: any) {
      if (summary) {
        summary.innerHTML = `<div class="tag red">Smoke test failed with unexpected exception: ${e.message}</div>`;
      }
    }
  }
}

// Global bootstrap: instantiate and attach to window.EduScope
const appInstance = new EduScopeApp();
(window as any).EduScope = appInstance;

// Auto-initialize when DOM is ready
if (typeof document !== 'undefined') {
  if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', () => {
      appInstance.init();
    });
  } else {
    appInstance.init();
  }
}

export default appInstance;
