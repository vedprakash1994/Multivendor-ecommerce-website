import { CurrencyPipe } from '@angular/common';
import { Component, inject, signal } from '@angular/core';
import { FormControl, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { finalize } from 'rxjs';
import { AssistantAnswer } from './assistant.models';
import { AssistantService } from './assistant.service';

@Component({
  selector: 'app-assistant',
  standalone: true,
  imports: [CurrencyPipe, ReactiveFormsModule, RouterLink],
  templateUrl: './assistant.component.html',
  styleUrl: './assistant.component.scss'
})
export class AssistantComponent {
  private readonly assistant = inject(AssistantService);

  readonly examples = [
    'How big is the demo ceramic mug?',
    'How many days do I have to return an item?',
    'Can I cancel my order?',
    'How do I start selling on Marketlane?'
  ];
  readonly question = new FormControl('', { nonNullable: true, validators: [Validators.minLength(3), Validators.maxLength(300)] });
  readonly asking = signal(false);
  readonly result = signal<AssistantAnswer | null>(null);
  readonly error = signal('');

  ask(text?: string): void {
    if (text) this.question.setValue(text);
    const question = this.question.value.trim();
    if (question.length < 3 || this.question.invalid || this.asking()) return;
    this.error.set('');
    this.asking.set(true);
    this.assistant.ask(question).pipe(finalize(() => this.asking.set(false))).subscribe({
      next: answer => this.result.set(answer),
      error: error => {
        this.result.set(null);
        this.error.set(error.status === 429 ? 'Too many questions in a minute. Please wait a moment.'
          : error.status === 503 ? 'The assistant is not available right now. Please use the search on the shop page.'
          : 'Something went wrong. Please try again.');
      }
    });
  }
}
