import { Injectable } from '@angular/core';
import { environment } from '../../../environments/environment';

export interface LocalAgentStatus {
  running: boolean;
  signedIn: boolean;
  sameAccount?: boolean;
  registered?: boolean;
  clockStatus?: string;
  canTrack?: boolean;
}

export interface LocalAgentProof {
  deviceId: string;
  challengeId: string;
  nonce: string;
  signedAt: string;
  signature: string;
}

export interface LocalClockOutProof {
  deviceId: string;
  signedAt: string;
  signature: string;
}

const LOCAL_HEADERS = {
  'Content-Type': 'application/json',
  'X-EmpTrack-Local': '1'
};

@Injectable({ providedIn: 'root' })
export class LocalAgentService {
  private readonly baseUrl = environment.localAgentUrl ?? 'http://127.0.0.1:47821';

  async status(employeeId?: string | null): Promise<LocalAgentStatus | null> {
    const timeout = new AbortController();
    const timer = setTimeout(() => timeout.abort(), 1500);
    try {
      const query = employeeId ? `?employeeId=${encodeURIComponent(employeeId)}` : '';
      const response = await fetch(`${this.baseUrl}/health${query}`, {
        method: 'GET',
        headers: { 'X-EmpTrack-Local': '1' },
        signal: timeout.signal
      });
      if (!response.ok) return null;
      return await response.json() as LocalAgentStatus;
    } catch {
      return null;
    } finally {
      clearTimeout(timer);
    }
  }

  async attest(challengeId: string, nonce: string, employeeId: string): Promise<LocalAgentProof> {
    const response = await fetch(`${this.baseUrl}/attest`, {
      method: 'POST',
      headers: LOCAL_HEADERS,
      body: JSON.stringify({ challengeId, nonce, employeeId })
    });
    const body = await response.json().catch(() => ({}));
    if (!response.ok) {
      throw new Error(body.error || 'EmpTrack Desktop could not sign this clock-in.');
    }
    return body as LocalAgentProof;
  }

  async clockOutProof(employeeId: string): Promise<LocalClockOutProof> {
    const response = await fetch(`${this.baseUrl}/clock-out`, {
      method: 'POST',
      headers: LOCAL_HEADERS,
      body: JSON.stringify({ employeeId })
    });
    const body = await response.json().catch(() => ({}));
    if (!response.ok) {
      throw new Error(body.error || 'EmpTrack Desktop could not sign this clock-out.');
    }
    return body as LocalClockOutProof;
  }

  async sync(): Promise<void> {
    try {
      await fetch(`${this.baseUrl}/sync`, {
        method: 'POST',
        headers: { 'X-EmpTrack-Local': '1' }
      });
    } catch {
      // Clock-in already succeeded; the agent will pick up status on its next poll.
    }
  }
}
