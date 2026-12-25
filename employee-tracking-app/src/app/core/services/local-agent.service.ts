import { Injectable } from '@angular/core';
import { environment } from '../../../environments/environment';

export interface LocalAgentStatus {
  running: boolean;
  signedIn: boolean;
  email?: string | null;
  employeeId?: string | null;
  deviceId?: string | null;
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

@Injectable({ providedIn: 'root' })
export class LocalAgentService {
  private readonly baseUrl = environment.localAgentUrl ?? 'http://127.0.0.1:47821';

  async status(): Promise<LocalAgentStatus | null> {
    try {
      const response = await fetch(`${this.baseUrl}/health`, { method: 'GET' });
      if (!response.ok) return null;
      return await response.json() as LocalAgentStatus;
    } catch {
      return null;
    }
  }

  async attest(challengeId: string, nonce: string, employeeId: string): Promise<LocalAgentProof> {
    const response = await fetch(`${this.baseUrl}/attest`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ challengeId, nonce, employeeId })
    });
    const body = await response.json().catch(() => ({}));
    if (!response.ok) {
      throw new Error(body.error || 'EmpTrack Desktop could not sign this clock-in.');
    }
    return body as LocalAgentProof;
  }

  async sync(): Promise<void> {
    try {
      await fetch(`${this.baseUrl}/sync`, { method: 'POST' });
    } catch {
      // Clock-in already succeeded; the agent will pick up status on its next poll.
    }
  }
}
