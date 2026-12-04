import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { API_URL } from './config';
import {
  Dashboard,
  Expense,
  ExpenseFilter,
  ExpenseInput,
  ExpenseList,
  ParsedExpense,
  Profile,
  SystemInfo,
  UpdateProfileBody,
  AuthResponse,
} from './models';

/** Turns a filter object into query-string parameters, skipping empty values. */
export function filterParams(filter: ExpenseFilter, extra: Record<string, string | number> = {}): HttpParams {
  let params = new HttpParams();
  for (const [key, value] of Object.entries({ ...filter, ...extra })) {
    if (value !== undefined && value !== null && String(value).trim() !== '') {
      params = params.set(key, String(value).trim());
    }
  }
  return params;
}

/** One place for every call to the .NET API, so components never build URLs themselves. */
@Injectable({ providedIn: 'root' })
export class ApiService {
  private readonly http = inject(HttpClient);

  systemInfo() {
    return this.http.get<SystemInfo>(`${API_URL}/system/info`);
  }

  listExpenses(filter: ExpenseFilter, page: number, pageSize = 10) {
    return this.http.get<ExpenseList>(`${API_URL}/expenses`, { params: filterParams(filter, { page, pageSize }) });
  }

  createExpense(body: ExpenseInput) {
    return this.http.post<Expense>(`${API_URL}/expenses`, body);
  }

  updateExpense(id: number, body: ExpenseInput) {
    return this.http.put<Expense>(`${API_URL}/expenses/${id}`, body);
  }

  deleteExpense(id: number) {
    return this.http.delete<void>(`${API_URL}/expenses/${id}`);
  }

  /** AI "quick add": text in, suggested fields out. Nothing is saved yet. */
  parseExpense(text: string, today: string) {
    return this.http.post<ParsedExpense>(`${API_URL}/expenses/parse`, { text, today });
  }

  /** The CSV comes back as a file (a "blob") so the browser can save it. */
  exportCsv(filter: ExpenseFilter) {
    return this.http.get(`${API_URL}/expenses/export`, { params: filterParams(filter), responseType: 'blob' });
  }

  dashboard(month: string) {
    return this.http.get<Dashboard>(`${API_URL}/dashboard`, { params: { month } });
  }

  setBudget(monthlyBudget: number | null) {
    return this.http.put<{ monthlyBudget: number | null }>(`${API_URL}/budget`, { monthlyBudget });
  }

  getProfile() {
    return this.http.get<Profile>(`${API_URL}/profile`);
  }

  updateProfile(body: UpdateProfileBody) {
    return this.http.put<AuthResponse>(`${API_URL}/profile`, body);
  }
}
