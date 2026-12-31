import { Component, inject, OnInit, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { MatDialog } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import {
  CompanyAdminAccount, CompanyDetail, CompanyService, CompanyUserAccount
} from '../../../core/services/company.service';
import { AuthStore } from '../../../core/auth/auth.store';
import { apiErrorMessage } from '../../../core/http/api-error';
import { ConfirmDialogComponent } from '../../../shared/components/confirm-dialog/confirm-dialog.component';
import { LoadingSkeletonComponent } from '../../../shared/components/loading-skeleton/loading-skeleton.component';

@Component({
  selector: 'app-company-detail',
  standalone: true,
  imports: [CommonModule, ReactiveFormsModule, RouterLink, MatIconModule, LoadingSkeletonComponent],
  templateUrl: './company-detail.component.html',
  styleUrl: './company-detail.component.scss'
})
export class CompanyDetailComponent implements OnInit {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly fb = inject(FormBuilder);
  private readonly companiesApi = inject(CompanyService);
  private readonly store = inject(AuthStore);
  private readonly dialog = inject(MatDialog);

  loading = signal(true);
  saving = signal(false);
  company = signal<CompanyDetail | null>(null);
  errorMsg = signal<string | null>(null);
  formError = signal<string | null>(null);
  showAdminForm = signal(false);

  adminForm = this.fb.nonNullable.group({
    firstName: ['', Validators.required],
    lastName: ['', Validators.required],
    email: ['', [Validators.required, Validators.email]],
    password: ['', [Validators.required, Validators.minLength(8)]]
  });

  ngOnInit(): void { this.load(); }

  load(): void {
    const id = this.route.snapshot.paramMap.get('id');
    if (!id) {
      this.router.navigate(['/companies']);
      return;
    }
    this.loading.set(true);
    this.errorMsg.set(null);
    this.companiesApi.getCompany(id).subscribe({
      next: company => { this.company.set(company); this.loading.set(false); },
      error: err => { this.errorMsg.set(apiErrorMessage(err, 'Could not load this company.')); this.loading.set(false); }
    });
  }

  checkClass(status: string): string {
    if (status === 'ok') return 'badge-green';
    if (status === 'warn') return 'badge-yellow';
    return 'badge-red';
  }

  statusClass(status: string): string {
    if (status === 'Active') return 'badge-green';
    if (status === 'Suspended') return 'badge-yellow';
    return 'badge-red';
  }

  openAdmin(): void {
    this.adminForm.reset();
    this.formError.set(null);
    this.showAdminForm.set(true);
  }

  saveAdmin(): void {
    const company = this.company();
    if (!company) return;
    if (this.adminForm.invalid) { this.adminForm.markAllAsTouched(); return; }
    this.formError.set(null);
    this.saving.set(true);
    this.companiesApi.addAdmin(company.id, this.adminForm.getRawValue()).subscribe({
      next: () => { this.saving.set(false); this.showAdminForm.set(false); this.load(); },
      error: err => { this.saving.set(false); this.formError.set(apiErrorMessage(err, 'Could not add this company admin.')); }
    });
  }

  toggleStatus(): void {
    const company = this.company();
    if (!company) return;
    const suspend = company.isActive;
    const ref = this.dialog.open(ConfirmDialogComponent, {
      data: {
        title: suspend ? 'Suspend company' : 'Activate company',
        message: suspend
          ? `People in ${company.name} will not be able to sign in until you activate the company again.`
          : `People in ${company.name} will be able to sign in again.`,
        confirmLabel: suspend ? 'Suspend' : 'Activate',
        confirmColor: suspend ? 'warn' : 'primary'
      }
    });
    ref.afterClosed().subscribe(confirmed => {
      if (!confirmed) return;
      this.companiesApi.setCompanyStatus(company.id, !company.isActive).subscribe({
        next: () => this.load(),
        error: err => this.errorMsg.set(apiErrorMessage(err, 'Could not update this company.'))
      });
    });
  }

  removeAdmin(admin: CompanyAdminAccount): void {
    const company = this.company();
    if (!company) return;
    const ref = this.dialog.open(ConfirmDialogComponent, {
      data: {
        title: 'Remove admin',
        message: `${admin.fullName || admin.email} will lose access to ${company.name}. You can add this email again later.`,
        confirmLabel: 'Remove admin',
        confirmColor: 'warn'
      }
    });
    ref.afterClosed().subscribe(confirmed => {
      if (!confirmed) return;
      this.companiesApi.removeAdmin(company.id, admin.userId).subscribe({
        next: () => this.load(),
        error: err => this.errorMsg.set(apiErrorMessage(err, 'Could not remove this admin.'))
      });
    });
  }

  viewAs(user: CompanyUserAccount): void {
    if (user.accountStatus === 'Deleted') return;
    this.companiesApi.startImpersonation(user.userId).subscribe({
      next: session => {
        this.store.startImpersonation(session);
        this.router.navigate(['/dashboard']);
      },
      error: err => this.errorMsg.set(apiErrorMessage(err, 'Could not open this account.'))
    });
  }
}
