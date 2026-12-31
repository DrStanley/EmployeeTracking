import { Component, OnDestroy, OnInit, computed, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { RouterLink } from '@angular/router';
import { MatIconModule } from '@angular/material/icon';
import { AuthStore } from '../../core/auth/auth.store';
import { LocalAgentService, LocalAgentStatus } from '../../core/services/local-agent.service';

interface GuidePage {
  title: string;
  route: string;
  icon: string;
  roles?: string[];
  summary: string;
}

@Component({
  selector: 'app-guide',
  standalone: true,
  imports: [CommonModule, RouterLink, MatIconModule],
  templateUrl: './guide.component.html',
  styleUrl: './guide.component.scss'
})
export class GuideComponent implements OnInit, OnDestroy {
  readonly store = inject(AuthStore);
  private readonly localAgent = inject(LocalAgentService);
  private poll?: ReturnType<typeof setInterval>;

  agentStatus = signal<LocalAgentStatus | null>(null);
  checking = signal(true);

  readonly pages: GuidePage[] = [
    { title: 'Dashboard', route: '/dashboard', icon: 'grid_view', summary: 'See today’s clock status, weekly hours, and recent activity.' },
    { title: 'Activity', route: '/activity', icon: 'apps', summary: 'Review the apps EmpTrack Desktop recorded while people were clocked in.' },
    { title: 'Time Tracking', route: '/time-tracking', icon: 'schedule', roles: ['Employee', 'Manager'], summary: 'Clock in, take breaks, and clock out. Clock in works only when EmpTrack Desktop is connected on this computer.' },
    { title: 'Schedule', route: '/schedule', icon: 'event_note', roles: ['Employee', 'Manager'], summary: 'See the week you are assigned, including days off.' },
    { title: 'Calendar', route: '/calendar', icon: 'calendar_month', summary: 'View approved time off and company holidays on one month view.' },
    { title: 'Timesheets', route: '/timesheets', icon: 'fact_check', roles: ['Employee', 'Manager'], summary: 'Review the pay period and submit your hours for approval.' },
    { title: 'PTO', route: '/pto', icon: 'beach_access', roles: ['Employee', 'Manager'], summary: 'Check your balance and request time off. The PTO year restarts on your work anniversary.' },
    { title: 'Approvals', route: '/approvals', icon: 'task_alt', roles: ['Manager', 'Admin'], summary: 'Approve or reject timesheets and PTO for your team.' },
    { title: 'Payroll', route: '/payroll', icon: 'bar_chart', roles: ['Manager', 'Admin'], summary: 'Review hours summaries and generate payroll reports from accepted time.' },
    { title: 'Screen Reviews', route: '/screen-reviews', icon: 'monitor', summary: 'Read the screen review that runs after clock-out, including the apps EmpTrack Desktop recorded. Managers and admins can read every review.' },
    { title: 'Notifications', route: '/notifications', icon: 'notifications', summary: 'Open approvals, reminders, and other updates sent to your account.' },
    { title: 'Profile', route: '/profile', icon: 'person', summary: 'Update your personal details.' },
    { title: 'Companies', route: '/companies', icon: 'apartment', roles: ['SuperAdmin'], summary: 'Open a company to review people, admins, checks, and support sessions. Support sessions can view the app and cannot save changes.' },
    { title: 'People', route: '/admin/people', icon: 'group', roles: ['Admin'], summary: 'Add people, change roles, suspend an account for a period, or delete an account.' },
    { title: 'Policies', route: '/admin/policies', icon: 'rule', roles: ['Admin'], summary: 'Set attendance rules, overtime thresholds, and screen capture settings.' },
    { title: 'Shifts', route: '/admin/shifts', icon: 'work_history', roles: ['Admin'], summary: 'Create shifts and set the planned start, end, and grace period.' },
    { title: 'Holidays', route: '/admin/holidays', icon: 'celebration', roles: ['Admin'], summary: 'Add company holidays to the calendar.' },
    { title: 'Overtime Rules', route: '/admin/overtime-rules', icon: 'bolt', roles: ['Admin'], summary: 'Set daily and weekly overtime thresholds for a policy.' },
    { title: 'Pay Periods', route: '/admin/pay-periods', icon: 'date_range', roles: ['Admin'], summary: 'Open pay periods and lock a period when payroll is ready.' },
    { title: 'Audit History', route: '/admin/audit', icon: 'history', roles: ['Admin'], summary: 'Review approvals, rejections, and policy changes that stay on record.' }
  ];

  visiblePages = computed(() => {
    if (this.store.isSuperAdmin()) {
      return this.pages.filter(page => page.roles?.includes('SuperAdmin'));
    }
    const roles = this.store.user()?.roles ?? [];
    return this.pages.filter(page => !page.roles || page.roles.some(role => roles.includes(role)));
  });

  canClock = computed(() => this.store.isEmployee() || this.store.isManager());

  desktopReady = computed(() => {
    const status = this.agentStatus();
    const sameAccount = status?.sameAccount !== false;
    return !!status?.running && !!status.signedIn && !!status.registered && sameAccount;
  });

  desktopMessage = computed(() => {
    if (this.checking()) return 'Checking this computer for EmpTrack Desktop…';
    const status = this.agentStatus();
    if (!status?.running) return 'EmpTrack Desktop is not connected on this computer. Clock in stays blocked until it is running and signed in.';
    if (!status.signedIn) return 'EmpTrack Desktop is open, but it is not signed in. Sign in there with this same account.';
    if (!status.registered) return 'EmpTrack Desktop is still registering this computer. Wait a moment, then check again.';
    if (!this.desktopReady()) return 'EmpTrack Desktop is signed in as a different account. Sign in there with this same account.';
    return 'EmpTrack Desktop is connected. You can clock in from Time Tracking or from the desktop app.';
  });

  ngOnInit(): void {
    void this.refreshDesktop(true);
    this.poll = setInterval(() => void this.refreshDesktop(false), 5000);
  }

  ngOnDestroy(): void {
    if (this.poll) clearInterval(this.poll);
  }

  async refreshDesktop(showChecking = true): Promise<void> {
    if (showChecking) this.checking.set(true);
    this.agentStatus.set(await this.localAgent.status(this.store.user()?.employeeId));
    this.checking.set(false);
  }
}
