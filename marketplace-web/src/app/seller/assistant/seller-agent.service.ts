import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { apiBaseUrl } from '../../api.config';

export type ActionKind = 'set_stock' | 'set_price' | 'hide' | 'show';

export interface ProposedAction {
  kind: ActionKind;
  productId: string;
  productName: string;
  before: string;
  after: string;
  reason: string | null;
  warning: string | null;
}

export interface AgentStep { tool: string; arguments: string; outcome: string; }

export interface SellerAgentReply {
  message: string;
  proposals: ProposedAction[];
  steps: AgentStep[];
  notes: string[];
}

@Injectable({ providedIn: 'root' })
export class SellerAgentService {
  private readonly http = inject(HttpClient);

  ask(message: string): Observable<SellerAgentReply> {
    return this.http.post<SellerAgentReply>(`${apiBaseUrl}/seller/agent`, { message });
  }

  /** Applies ONE proposal the seller approved. The server re-checks ownership and that nothing changed since. */
  apply(action: ProposedAction): Observable<unknown> {
    const { kind, productId, before, after } = action;
    return this.http.post(`${apiBaseUrl}/seller/agent/apply`, { kind, productId, before, after });
  }
}
