export interface AttendancePolicy {
  id: string;
  name: string;
  dailyOvertimeThresholdHours: number;
  weeklyOvertimeThresholdHours: number;
  overtimeMultiplier: number;
  hasPaidBreaks: boolean;
  paidBreakMinutes: number;
  unpaidBreakMinutes: number;
  ptoAccrualRatePerPayPeriod: number;
  maxPTOBalanceHours: number;
}

export interface OvertimeRule {
  id: string;
  attendancePolicyId: string;
  attendancePolicyName: string;
  dailyThresholdHours: number;
  weeklyThresholdHours: number;
  premiumMultiplier: number;
  hasDoubleTime: boolean;
  doubleTimeDailyThreshold: number;
}

export interface Shift {
  id: string;
  name: string;
  plannedStart: string;
  plannedEnd: string;
  gracePeriodMinutes: number;
  isActive: boolean;
}

export interface Holiday {
  id: string;
  name: string;
  date: string;
  isRecurringAnnually: boolean;
}

export interface PayPeriod {
  id: string;
  name: string;
  startDate: string;
  endDate: string;
  isLocked: boolean;
}

export interface PersonAccount {
  userId: string;
  employeeId: string;
  email: string;
  fullName: string;
  jobTitle: string;
  role: string;
  isAdmin: boolean;
  accountStatus: 'Active' | 'Suspended' | 'Deleted' | string;
  suspendedUntil?: string | null;
  hireDate?: string | null;
  managerId?: string | null;
  managerName?: string | null;
}

export interface AddPersonRequest {
  firstName: string;
  lastName: string;
  email: string;
  password: string;
  employeeNumber: string;
  jobTitle: string;
  role: 'Employee' | 'Manager';
  hireDate: string;
  managerId?: string | null;
}

export interface PTOAccrualSettings {
  attendancePolicyId: string;
  attendancePolicyName: string;
  accrualRatePerPayPeriod: number;
  maxBalanceHours: number;
  allowNegativeBalance: boolean;
  carryOverLimitHours: number;
}
