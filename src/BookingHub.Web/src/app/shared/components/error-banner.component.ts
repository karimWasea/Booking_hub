import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { ParsedApiError } from '../../core/models/bookinghub.models';

@Component({
  selector: 'app-error-banner',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (error(); as err) {
      <div class="problem-banner" role="alert">
        <div class="problem-header">
          <div class="problem-title-row">
            @if (err.status > 0) {
              <span class="status-chip">HTTP {{ err.status }}</span>
            }
            <strong>{{ err.title }}</strong>
          </div>
          @if (dismissible()) {
            <button
              type="button"
              class="btn-icon"
              aria-label="Dismiss message"
              (click)="dismiss.emit()"
            >
              ×
            </button>
          }
        </div>
        @if (err.detail) {
          <p class="problem-detail">{{ err.detail }}</p>
        }
        @if (extraMessages().length > 0) {
          <ul class="problem-list">
            @for (msg of extraMessages(); track msg) {
              <li>{{ msg }}</li>
            }
          </ul>
        }
        @if (err.traceId) {
          <p class="problem-trace">Trace ID: <code>{{ err.traceId }}</code></p>
        }
      </div>
    }
  `,
  styles: `
    .problem-banner {
      background: var(--danger-soft);
      border: 1px solid var(--danger-border);
      border-left: 4px solid var(--danger);
      border-radius: var(--radius-md);
      padding: 0.9rem 1rem;
      color: var(--danger-ink);
      display: grid;
      gap: 0.35rem;
    }

    .problem-header {
      display: flex;
      justify-content: space-between;
      align-items: center;
      gap: 0.75rem;
    }

    .problem-title-row {
      display: flex;
      align-items: center;
      gap: 0.5rem;
      flex-wrap: wrap;
    }

    .status-chip {
      font-size: 0.72rem;
      font-weight: 700;
      letter-spacing: 0.04em;
      padding: 0.12rem 0.45rem;
      border-radius: 999px;
      background: rgba(180, 35, 24, 0.14);
      color: var(--danger-ink);
    }

    .problem-detail {
      margin: 0;
      font-size: 0.9rem;
      line-height: 1.45;
    }

    .problem-list {
      margin: 0.2rem 0 0;
      padding-left: 1.2rem;
      font-size: 0.87rem;
      display: grid;
      gap: 0.18rem;
    }

    .problem-trace {
      margin: 0.2rem 0 0;
      font-size: 0.76rem;
      color: var(--ink-muted);
    }

    .btn-icon {
      border: none;
      background: transparent;
      color: inherit;
      font-size: 1.25rem;
      line-height: 1;
      cursor: pointer;
      padding: 0.1rem 0.35rem;
      border-radius: var(--radius-sm);
    }

    .btn-icon:hover {
      background: rgba(0, 0, 0, 0.06);
    }
  `,
})
export class ErrorBannerComponent {
  readonly error = input<ParsedApiError | null>(null);
  readonly dismissible = input(false);
  readonly dismiss = output<void>();

  readonly extraMessages = computed(() => {
    const err = this.error();
    if (!err) {
      return [];
    }
    return err.messages.filter((msg) => msg !== err.detail);
  });
}
