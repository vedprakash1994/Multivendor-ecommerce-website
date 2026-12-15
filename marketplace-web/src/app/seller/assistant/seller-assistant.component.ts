import { Component, inject, signal } from '@angular/core';
import { FormControl, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { finalize } from 'rxjs';
import { ProposedAction, SellerAgentReply, SellerAgentService } from './seller-agent.service';

type ProposalState = 'pending' | 'applying' | 'applied' | 'dismissed' | 'failed';

@Component({
  selector: 'app-seller-assistant',
  standalone: true,
  imports: [ReactiveFormsModule, RouterLink],
  templateUrl: './seller-assistant.component.html'
})
export class SellerAssistantComponent {
  private readonly agent = inject(SellerAgentService);

  readonly examples = [
    'Which products are running low on stock?',
    'Which orders do I still need to ship?',
    'What sold best in the last 30 days?',
    'Hide every product that is sold out.'
  ];
  readonly message = new FormControl('', { nonNullable: true, validators: [Validators.minLength(2), Validators.maxLength(500)] });
  readonly asking = signal(false);
  readonly reply = signal<SellerAgentReply | null>(null);
  readonly error = signal('');
  readonly states = signal<Record<number, { state: ProposalState; message?: string }>>({});

  ask(text?: string): void {
    if (text) this.message.setValue(text);
    const message = this.message.value.trim();
    if (message.length < 2 || this.message.invalid || this.asking()) return;
    this.error.set('');
    this.asking.set(true);
    this.agent.ask(message).pipe(finalize(() => this.asking.set(false))).subscribe({
      next: reply => { this.reply.set(reply); this.states.set({}); },
      error: error => {
        this.reply.set(null);
        this.error.set(error.status === 429 ? 'Too many requests in a minute. Please wait a moment.'
          : error.status === 503 ? 'The assistant is not available right now.'
          : error.status === 403 ? 'You need an approved shop to use the assistant.'
          : 'Something went wrong. Please try again.');
      }
    });
  }

  describe(action: ProposedAction): string {
    switch (action.kind) {
      case 'set_stock': return `Stock ${action.before} → ${action.after}`;
      case 'set_price': return `Price ${action.before} → ${action.after}`;
      case 'hide': return 'Hide from the shop';
      default: return 'Show in the shop';
    }
  }

  stateOf(index: number): ProposalState { return this.states()[index]?.state ?? 'pending'; }
  messageOf(index: number): string | undefined { return this.states()[index]?.message; }

  approve(index: number, action: ProposedAction): void {
    this.setState(index, 'applying');
    this.agent.apply(action).subscribe({
      next: () => this.setState(index, 'applied'),
      error: error => this.setState(index, 'failed', error.error?.detail ?? error.error?.title ?? 'Could not apply this change.')
    });
  }

  dismiss(index: number): void { this.setState(index, 'dismissed'); }

  private setState(index: number, state: ProposalState, message?: string): void {
    this.states.update(all => ({ ...all, [index]: { state, message } }));
  }
}
