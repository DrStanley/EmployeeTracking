import { Component, inject, OnInit, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { MatIconModule } from '@angular/material/icon';
import { ApplicationCheck, CompanyAccount, CompanyService } from '../../../core/services/company.service';
import { apiErrorMessage } from '../../../core/http/api-error';
import { EmptyStateComponent } from '../../../shared/components/empty-state/empty-state.component';
import { LoadingSkeletonComponent } from '../../../shared/components/loading-skeleton/loading-skeleton.component';

@Component({
  selector: 'app-companies',
  standalone: true,
  imports: [CommonModule, ReactiveFormsModule, RouterLink, MatIconModule, EmptyStateComponent, LoadingSkeletonComponent],
  templateUrl: './companies.component.html',
  styleUrl: './companies.component.scss'
})
export class CompaniesComponent implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly companiesApi = inject(CompanyService);

  loading = signal(true);
  companies = signal<CompanyAccount[]>([]);
  checks = signal<ApplicationCheck[]>([]);
  errorMsg = signal<string | null>(null);
  formError = signal<string | null>(null);
  showCompanyForm = signal(false);

  companyForm = this.fb.nonNullable.group({
    name: ['', [Validators.required, Validators.minLength(2)]]
  });

  ngOnInit(): void { this.load(); }

  load(): void {
    this.loading.set(true);
    this.errorMsg.set(null);
    this.companiesApi.getChecks().subscribe({
      next: rows => this.checks.set(rows),
      error: () => this.checks.set([])
    });
    this.companiesApi.getCompanies().subscribe({
      next: rows => { this.companies.set(rows); this.loading.set(false); },
      error: err => { this.errorMsg.set(apiErrorMessage(err, 'Could not load companies.')); this.loading.set(false); }
    });
  }

  openCreate(): void {
    this.companyForm.reset({ name: '' });
    this.formError.set(null);
    this.showCompanyForm.set(true);
  }

  saveCompany(): void {
    if (this.companyForm.invalid) { this.companyForm.markAllAsTouched(); return; }
    this.formError.set(null);
    this.companiesApi.createCompany(this.companyForm.controls.name.value.trim()).subscribe({
      next: () => { this.showCompanyForm.set(false); this.load(); },
      error: err => this.formError.set(apiErrorMessage(err, 'Could not create this company.'))
    });
  }

  checkClass(status: string): string {
    if (status === 'ok') return 'badge-green';
    if (status === 'warn') return 'badge-yellow';
    return 'badge-red';
  }
}
