import { AfterViewInit, Component, OnDestroy, inject, signal } from '@angular/core';
import { Title } from '@angular/platform-browser';
import { Router, RouterLink } from '@angular/router';
import { MatIconModule } from '@angular/material/icon';
import { AuthStore } from '../../core/auth/auth.store';
import { environment } from '../../../environments/environment';

@Component({
  selector: 'app-home',
  standalone: true,
  imports: [RouterLink, MatIconModule],
  templateUrl: './home.component.html',
  styleUrl: './home.component.scss'
})
export class HomeComponent implements AfterViewInit, OnDestroy {
  private readonly authStore = inject(AuthStore);
  private readonly router = inject(Router);
  private observer?: IntersectionObserver;
  private statusTimer?: ReturnType<typeof setInterval>;

  readonly liveStatus = signal(0);
  readonly desktopDownloadUrl = environment.desktopDownloadUrl;
  readonly desktopDownloadName = environment.desktopDownloadName;

  readonly roles = [
    {
      icon: 'person',
      title: 'Employees',
      image: 'assets/home/clock-in.jpg',
      imageAlt: 'Employee clocking in at a desk with a laptop and monitor',
      text: 'Start the day, take a break, and see your hours without chasing a spreadsheet.',
      items: ['Get added by a company admin', 'Share your entire screen to clock in', 'Clock in and take breaks', 'See this week’s hours', 'Request time off']
    },
    {
      icon: 'groups',
      title: 'Managers and admins',
      image: 'assets/home/manager-review.jpg',
      imageAlt: 'Manager reviewing hours and timesheets on a laptop',
      text: 'See who is working, read screen reviews, and keep approvals moving.',
      items: ['Admins assign manager access and add people', 'See who is working', 'Read screen reviews', 'Approve timesheets and PTO', 'Run payroll']
    }
  ];

  readonly features = [
    { icon: 'schedule', title: 'Clock and breaks', text: 'Clock in shares your entire screen. Snapshots are sent while you work, and clock-out is saved right away.' },
    { icon: 'monitor', title: 'Screen review', text: 'After clock-out, the session is uploaded and reviewed. You can read your own review. Managers and admins can read every review.' },
    { icon: 'apps', title: 'App hours', text: 'Compare time spent in EmpTrack and other apps with the hours you actually clocked.' },
    { icon: 'event_note', title: 'Shift schedule', text: 'See the week you are assigned, including which days are off.' },
    { icon: 'calendar_month', title: 'PTO calendar', text: 'Approved time off and company holidays on one month view.' },
    { icon: 'task_alt', title: 'Approvals', text: 'Managers review timesheets and PTO. Admins can see who is working right now.' },
    { icon: 'history', title: 'Audit history', text: 'Approvals, rejections, and policy changes stay on record.' }
  ];

  readonly steps = [
    {
      number: '01',
      title: 'Get added by an admin',
      text: 'A company admin adds people, assigns manager access, and sets the policies the team follows.',
      image: 'assets/home/team-collab.jpg',
      imageAlt: 'Team gathering around a tablet in a bright office'
    },
    {
      number: '02',
      title: 'Clock in and work the shift',
      text: 'Clock-in shares the entire screen. Breaks, hours, and the assigned week stay visible while the day is in progress.',
      image: 'assets/home/clock-in.jpg',
      imageAlt: 'Employee working across a laptop and external monitor'
    },
    {
      number: '03',
      title: 'Review, approve, and pay',
      text: 'Screen review runs after clock-out. Managers approve timesheets and PTO, then payroll uses the hours that were accepted.',
      image: 'assets/home/manager-review.jpg',
      imageAlt: 'Manager reviewing a timesheet on a laptop'
    }
  ];

  readonly stories = [
    {
      eyebrow: 'During the shift',
      title: 'Clock in, take a break, and keep the day on record.',
      text: 'EmpTrack is built around the workday itself. Employees share the entire screen to clock in, snapshots continue while they work, and clock-out is stored as soon as the shift ends.',
      points: ['Entire-screen share at clock-in', 'Breaks recorded with the session', 'This week’s hours always in view'],
      image: 'assets/home/dashboard-desk.jpg',
      imageAlt: 'Laptop showing a time-tracking dashboard beside a watch and notebook',
      reverse: false
    },
    {
      eyebrow: 'After clock-out',
      title: 'Screen review happens in the background, then managers read the result.',
      text: 'The review is not something employees sit through at the end of the day. It runs after clock-out. Managers and admins open the result when they need it.',
      points: ['Review starts after clock-out', 'Managers and admins can read it', 'App hours sit next to clocked hours'],
      image: 'assets/home/manager-review.jpg',
      imageAlt: 'Manager pointing at hours on a laptop screen',
      reverse: true
    },
    {
      eyebrow: 'Time off and the week ahead',
      title: 'Shifts, PTO, and holidays live on the same calendar.',
      text: 'Employees can see which days they are assigned and which days are off. Approved time off and company holidays show up on one month view, so the week is easier to plan.',
      points: ['Assigned shifts for the week', 'PTO requests and approvals', 'Company holidays on the calendar'],
      image: 'assets/home/schedule-pto.jpg',
      imageAlt: 'Wall calendar and laptop used to plan shifts and days off',
      reverse: false
    }
  ];

  readonly highlights = [
    { value: 'Screen share', label: 'Clock-in covers the entire screen' },
    { value: 'After clock-out', label: 'Screen review runs in the background' },
    { value: 'One calendar', label: 'Shifts, PTO, and holidays together' },
    { value: 'Live status', label: 'See who is working right now' }
  ];

  readonly previewPeople = [
    { name: 'Alex Morgan', status: 'Working', tone: 'on' },
    { name: 'Priya Shah', status: 'On break', tone: 'break' },
    { name: 'Jordan Lee', status: 'Out', tone: '' }
  ];

  constructor() {
    inject(Title).setTitle('EmpTrack');
    const access = sessionStorage.getItem('accessToken') || localStorage.getItem('accessToken');
    const refresh = sessionStorage.getItem('refreshToken') || localStorage.getItem('refreshToken');
    if (!access && !refresh) return;
    this.authStore.restoreSession();
    if (this.authStore.isAuthenticated() || refresh) {
      this.router.navigateByUrl('/dashboard');
    }
  }

  ngAfterViewInit(): void {
    if (typeof window === 'undefined') return;

    const reduceMotion = window.matchMedia('(prefers-reduced-motion: reduce)').matches;
    if (!reduceMotion) {
      this.statusTimer = setInterval(() => {
        this.liveStatus.update(index => (index + 1) % this.previewPeople.length);
      }, 2600);
    }

    if (typeof IntersectionObserver === 'undefined') {
      document.querySelectorAll('.reveal').forEach(el => el.classList.add('is-visible'));
      return;
    }

    this.observer = new IntersectionObserver(
      entries => {
        for (const entry of entries) {
          if (!entry.isIntersecting) continue;
          entry.target.classList.add('is-visible');
          this.observer?.unobserve(entry.target);
        }
      },
      { threshold: 0.16, rootMargin: '0px 0px -48px 0px' }
    );

    document.querySelectorAll('.reveal').forEach(el => this.observer?.observe(el));
  }

  ngOnDestroy(): void {
    this.observer?.disconnect();
    if (this.statusTimer) clearInterval(this.statusTimer);
  }
}
