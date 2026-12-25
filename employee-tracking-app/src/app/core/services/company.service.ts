import { inject, Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';

export interface CompanyAccount {
  id: string;
  name: string;
  isActive: boolean;
  createdAt: string;
}

export interface CompanyAdminAccount {
  userId: string;
  companyId: string;
  email: string;
  fullName: string;
  accountStatus: string;
}

export interface AddCompanyAdminRequest {
  firstName: string;
  lastName: string;
  email: string;
  password: string;
}

@Injectable({ providedIn: 'root' })
export class CompanyService {
  private readonly http = inject(HttpClient);
  private readonly base = `${environment.apiUrl}/super-admin`;

  getCompanies(): Observable<CompanyAccount[]> {
    return this.http.get<CompanyAccount[]>(`${this.base}/companies`);
  }

  createCompany(name: string): Observable<CompanyAccount> {
    return this.http.post<CompanyAccount>(`${this.base}/companies`, { name });
  }

  addAdmin(companyId: string, body: AddCompanyAdminRequest): Observable<CompanyAdminAccount> {
    return this.http.post<CompanyAdminAccount>(`${this.base}/companies/${companyId}/admins`, body);
  }
}
