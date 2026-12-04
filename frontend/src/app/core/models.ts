export type AiMode = 'gemini' | 'demo';

export interface AuthResponse {
  token: string;
  name: string;
  email: string;
}

export interface SystemInfo {
  aiMode: AiMode;
  categories: string[];
}

export interface Profile {
  name: string;
  email: string;
  createdAt: string;
  monthlyBudget: number | null;
}

export interface UpdateProfileBody {
  name: string;
  currentPassword?: string;
  newPassword?: string;
}

// ---------- Expenses ----------
/** `date` is a plain "yyyy-MM-dd" string (the API's DateOnly). */
export interface Expense {
  id: number;
  amount: number;
  category: string;
  description: string;
  date: string;
  createdByAi: boolean;
}

export interface ExpenseInput {
  amount: number;
  category: string;
  description: string;
  date: string;
  createdByAi: boolean;
}

export interface ExpenseList {
  items: Expense[];
  total: number;
  page: number;
  pageSize: number;
  /** Sum of every expense that matches the filter, not only the current page. */
  totalAmount: number;
}

export interface ExpenseFilter {
  category?: string;
  /** "yyyy-MM" */
  month?: string;
  search?: string;
}

export interface ParsedExpense {
  amount: number;
  category: string;
  description: string;
  date: string;
  aiMode: AiMode;
}

// ---------- Dashboard ----------
export type BudgetState = 'none' | 'ok' | 'warning' | 'over';

export interface BudgetStatus {
  amount: number | null;
  spent: number;
  remaining: number | null;
  percentUsed: number;
  status: BudgetState;
}

export interface CategoryTotal {
  category: string;
  total: number;
  count: number;
  percent: number;
}

export interface MonthTotal {
  /** "yyyy-MM" */
  month: string;
  total: number;
}

export interface Dashboard {
  month: string;
  total: number;
  expenseCount: number;
  previousMonthTotal: number;
  changePercent: number | null;
  topCategory: string | null;
  byCategory: CategoryTotal[];
  lastSixMonths: MonthTotal[];
  budget: BudgetStatus;
}
