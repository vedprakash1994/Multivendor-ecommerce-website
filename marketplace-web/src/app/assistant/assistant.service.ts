import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { apiBaseUrl } from '../api.config';
import { AssistantAnswer } from './assistant.models';

@Injectable({ providedIn: 'root' })
export class AssistantService {
  private readonly http = inject(HttpClient);

  /** Asks the RAG assistant. The answer cites its sources as [1], [2] … */
  ask(question: string): Observable<AssistantAnswer> {
    return this.http.post<AssistantAnswer>(`${apiBaseUrl}/assistant/ask`, { question });
  }
}
