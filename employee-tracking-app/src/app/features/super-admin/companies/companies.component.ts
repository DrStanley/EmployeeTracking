import { Component, inject, OnInit, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatIconModule } from '@angular/material/icon';
import { CompanyAccount, CompanyService } from '../../../core/services/company.service';
import { apiErrorMessage } from '../../../core/http/api-error';
import { EmptyStateComponent } from '../../../shared/components/empty-state/empty-state.component';
import { LoadingSkeletonComponent } from '../../../shared/components/loading-skeleton/loading-skeleton.component';

@Component({
  selector: 'app-companies',
  standalone: true,
  imports: [CommonModule, ReactiveFormsModule, MatIconModule, EmptyStateComponent, LoadingSkeletonComponent],
  templateUrl: './companies.component.html',
  styleUrl: './companies.component.scss'
})
export class CompaniesComponent implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly companiesApi = inject(CompanyService);

  loading = signal(true);
  companies = signal<CompanyAccount[]>([]);
  errorMsg = signal<string | null>(null);
  formError = signal<string | null>(null);
  showCompanyForm = signal(false);
  adminCompany = signal<CompanyAccount | null>(null);

  companyForm = this.fb.nonNullable.group({
    name: ['', [Validators.required, Validators.minLength(2)]]
  });

  adminForm = this.fb.nonNullable.group({
    firstName: ['', Validators.required],
    lastName: ['', Validators.required],
    email: ['', [Validators.required, Validators.email]],
    password: ['', [Validators.required, Validators.minLength(8)]]
  });

  ngOnInit(): void { this.load(); }

  load(): void {
    this.loading.set(true);
    this.errorMsg.set(null);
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

  openAdmin(company: CompanyAccount): void {
    this.adminForm.reset();
    this.formError.set(null);
    this.adminCompany.set(company);
  }

  saveAdmin(): void {
    const company = this.adminCompany();
    if (!company) return;
    if (this.adminForm.invalid) { this.adminForm.markAllAsTouched(); return; }
    this.formError.set(null);
    this.companiesApi.addAdmin(company.id, this.adminForm.getRawValue()).subscribe({
      next: () => { this.adminCompany.set(null); },
      error: err => this.formError.set(apiErrorMessage(err, 'Could not add this company admin.'))
    });
  }
}
