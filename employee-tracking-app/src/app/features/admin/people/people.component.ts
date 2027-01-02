import { Component, inject, OnInit, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatIconModule } from '@angular/material/icon';
import { AdminService } from '../../../core/services/admin.service';
import { PersonAccount } from '../../../core/models/admin.models';
import { apiErrorMessage } from '../../../core/http/api-error';
import { EmptyStateComponent } from '../../../shared/components/empty-state/empty-state.component';
import { LoadingSkeletonComponent } from '../../../shared/components/loading-skeleton/loading-skeleton.component';

@Component({
  selector: 'app-people',
  standalone: true,
  imports: [CommonModule, FormsModule, ReactiveFormsModule, MatIconModule, EmptyStateComponent, LoadingSkeletonComponent],
  templateUrl: './people.component.html',
  styleUrl: './people.component.scss'
})
export class PeopleComponent implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly admin = inject(AdminService);

  loading = signal(true);
  people = signal<PersonAccount[]>([]);
  showForm = signal(false);
  savingId = signal<string | null>(null);
  errorMsg = signal<string | null>(null);
  formError = signal<string | null>(null);
  suspendTarget = signal<PersonAccount | null>(null);
  suspendSelect: HTMLSelectElement | null = null;

  form = this.fb.nonNullable.group({
    firstName: ['', Validators.required],
    lastName: ['', Validators.required],
    email: ['', [Validators.required, Validators.email]],
    password: ['', [Validators.required, Validators.minLength(8)]],
    employeeNumber: ['', Validators.required],
    jobTitle: ['', Validators.required],
    hireDate: [this.todayIso(), Validators.required],
    role: this.fb.nonNullable.control<'Employee' | 'Manager'>('Employee', Validators.required),
    managerId: ['']
  });

  suspendForm = this.fb.nonNullable.group({
    days: this.fb.nonNullable.control(7, [Validators.required, Validators.min(1), Validators.max(365)]),
    customUntil: ['']
  });

  ngOnInit(): void { this.load(); }

  load(): void {
    this.loading.set(true);
    this.errorMsg.set(null);
    this.admin.getPeople().subscribe({
      next: rows => { this.people.set(rows); this.loading.set(false); },
      error: err => { this.errorMsg.set(apiErrorMessage(err, 'Could not load people.')); this.loading.set(false); }
    });
  }

  managers(): PersonAccount[] {
    return this.people().filter(person => person.role === 'Manager' && person.accountStatus === 'Active');
  }

  openCreate(): void {
    this.form.reset({ role: 'Employee', hireDate: this.todayIso(), managerId: this.defaultManagerId() });
    this.formError.set(null);
    this.showForm.set(true);
  }

  defaultManagerId(): string {
    const managers = this.managers();
    return managers.length === 1 ? managers[0].employeeId : '';
  }

  todayIso(): string {
    const today = new Date();
    const month = String(today.getMonth() + 1).padStart(2, '0');
    const day = String(today.getDate()).padStart(2, '0');
    return `${today.getFullYear()}-${month}-${day}`;
  }

  hireDateValue(person: PersonAccount): string {
    return person.hireDate ? person.hireDate.slice(0, 10) : '';
  }

  saveHireDate(person: PersonAccount, hireDate: string): void {
    if (!hireDate || hireDate === this.hireDateValue(person)) return;
    this.savingId.set(person.userId);
    this.admin.setPersonHireDate(person.userId, hireDate).subscribe({
      next: () => { this.savingId.set(null); this.load(); },
      error: err => {
        this.savingId.set(null);
        this.errorMsg.set(apiErrorMessage(err, 'Could not update the hire date.'));
        this.load();
      }
    });
  }

  save(): void {
    if (this.form.invalid) { this.form.markAllAsTouched(); return; }
    this.formError.set(null);
    const v = this.form.getRawValue();
    this.admin.addPerson({
      ...v,
      managerId: v.managerId || null
    }).subscribe({
      next: () => { this.showForm.set(false); this.load(); },
      error: err => this.formError.set(apiErrorMessage(err, 'Could not add this person.'))
    });
  }

  saveManager(person: PersonAccount, managerId: string): void {
    const next = managerId || null;
    if ((person.managerId || '').toLowerCase() === (next || '').toLowerCase()) return;
    this.savingId.set(person.userId);
    this.errorMsg.set(null);
    this.admin.setPersonManager(person.userId, next).subscribe({
      next: updated => {
        this.people.update(rows => rows.map(row => row.userId === updated.userId ? updated : row));
        this.savingId.set(null);
      },
      error: err => {
        this.errorMsg.set(apiErrorMessage(err, 'Could not assign that manager.'));
        this.savingId.set(null);
        this.load();
      }
    });
  }

  saveStatus(person: PersonAccount, accountStatus: string, select: HTMLSelectElement): void {
    if (person.isAdmin || accountStatus === person.accountStatus) return;
    const name = person.fullName || person.email;
    if (accountStatus === 'Suspended') {
      this.suspendSelect = select;
      this.suspendForm.reset({ days: 7, customUntil: '' });
      this.suspendTarget.set(person);
      return;
    }
    if (accountStatus === 'Deleted' && !confirm(`Delete ${name}? They cannot sign in, and this email stays reserved.`)) {
      select.value = person.accountStatus;
      return;
    }
    this.applyStatus(person, accountStatus, null, select);
  }

  cancelSuspend(): void {
    const person = this.suspendTarget();
    if (person && this.suspendSelect) this.suspendSelect.value = person.accountStatus;
    this.suspendTarget.set(null);
    this.suspendSelect = null;
  }

  confirmSuspend(): void {
    const person = this.suspendTarget();
    if (!person) return;
    const until = this.suspensionEnd();
    if (!until) {
      this.errorMsg.set('Choose a suspension period that ends in the future.');
      return;
    }
    this.applyStatus(person, 'Suspended', until.toISOString(), this.suspendSelect);
    this.suspendTarget.set(null);
    this.suspendSelect = null;
  }

  suspendedLabel(person: PersonAccount): string {
    if (person.accountStatus !== 'Suspended') return '';
    if (!person.suspendedUntil) return 'Suspended';
    return `Until ${new Date(person.suspendedUntil).toLocaleString()}`;
  }

  saveRole(person: PersonAccount, role: string): void {
    if (person.isAdmin || role === person.role) return;
    this.savingId.set(person.userId);
    this.errorMsg.set(null);
    this.admin.setPersonRole(person.userId, role).subscribe({
      next: updated => {
        this.people.update(rows => rows.map(row => row.userId === updated.userId ? updated : row));
        this.savingId.set(null);
      },
      error: err => {
        this.errorMsg.set(apiErrorMessage(err, 'Could not change that role.'));
        this.savingId.set(null);
        this.load();
      }
    });
  }

  private applyStatus(
    person: PersonAccount,
    accountStatus: string,
    suspendedUntil: string | null,
    select: HTMLSelectElement | null
  ): void {
    this.savingId.set(person.userId);
    this.errorMsg.set(null);
    this.admin.setPersonStatus(person.userId, accountStatus, suspendedUntil).subscribe({
      next: updated => {
        this.people.update(rows => rows.map(row => row.userId === updated.userId ? updated : row));
        this.savingId.set(null);
      },
      error: err => {
        this.errorMsg.set(apiErrorMessage(err, 'Could not change that status.'));
        this.savingId.set(null);
        if (select) select.value = person.accountStatus;
        this.load();
      }
    });
  }

  private suspensionEnd(): Date | null {
    const custom = this.suspendForm.controls.customUntil.value;
    if (custom) {
      const until = new Date(custom);
      return until.getTime() > Date.now() ? until : null;
    }
    const days = Number(this.suspendForm.controls.days.value);
    if (!Number.isFinite(days) || days < 1 || days > 365) return null;
    return new Date(Date.now() + days * 24 * 60 * 60 * 1000);
  }
}
