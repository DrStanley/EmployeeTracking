import { inject, Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';

export interface CompanyAccount {
  id: string;
  name: string;
  isActive: boolean;
  createdAt: string;
  employeeCount: number;
  adminCount: number;
  userCount: number;
}

export interface CompanyAdminAccount {
  userId: string;
  companyId: string;
  email: string;
  fullName: string;
  accountStatus: string;
}

export interface CompanyUserAccount {
  userId: string;
  companyId: string;
  email: string;
  fullName: string;
  role: string;
  accountStatus: string;
}

export interface CompanyCheck {
  name: string;
  status: 'ok' | 'warn' | 'fail' | string;
  detail: string;
}

export interface CompanyDetail extends CompanyAccount {
  activeEmployeeCount: number;
  suspendedEmployeeCount: number;
  admins: CompanyAdminAccount[];
  users: CompanyUserAccount[];
  checks: CompanyCheck[];
}

export interface ApplicationCheck {
  name: string;
  status: 'ok' | 'warn' | 'fail' | string;
  detail: string;
}

export interface AddCompanyAdminRequest {
  firstName: string;
  lastName: string;
  email: string;
  password: string;
}

export interface ImpersonationSession {
  userId: string;
  email: string;
  fullName: string;
  employeeId: string;
  companyId: string;
  companyName: string;
  roles: string[];
  accountStatus: string;
}

@Injectable({ providedIn: 'root' })
export class CompanyService {
  private readonly http = inject(HttpClient);
  private readonly base = `${environment.apiUrl}/super-admin`;

  getCompanies(): Observable<CompanyAccount[]> {
    return this.http.get<CompanyAccount[]>(`${this.base}/companies`);
  }

  getCompany(companyId: string): Observable<CompanyDetail> {
    return this.http.get<CompanyDetail>(`${this.base}/companies/${companyId}`);
  }

  getChecks(): Observable<ApplicationCheck[]> {
    return this.http.get<ApplicationCheck[]>(`${this.base}/checks`);
  }

  createCompany(name: string): Observable<CompanyAccount> {
    return this.http.post<CompanyAccount>(`${this.base}/companies`, { name });
  }

  setCompanyStatus(companyId: string, isActive: boolean): Observable<CompanyAccount> {
    return this.http.post<CompanyAccount>(`${this.base}/companies/${companyId}/status`, { isActive });
  }

  addAdmin(companyId: string, body: AddCompanyAdminRequest): Observable<CompanyAdminAccount> {
    return this.http.post<CompanyAdminAccount>(`${this.base}/companies/${companyId}/admins`, body);
  }

  removeAdmin(companyId: string, userId: string): Observable<CompanyAdminAccount> {
    return this.http.delete<CompanyAdminAccount>(`${this.base}/companies/${companyId}/admins/${userId}`);
  }

  startImpersonation(userId: string): Observable<ImpersonationSession> {
    return this.http.post<ImpersonationSession>(`${this.base}/impersonate`, { userId });
  }
}
