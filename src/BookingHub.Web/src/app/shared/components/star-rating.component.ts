import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

@Component({
  selector: 'app-star-rating',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <span class="star-rating" [attr.aria-label]="stars() + ' out of 5 stars'">
      @for (index of indices; track index) {
        <svg
          class="star-icon"
          [class.star-filled]="index <= stars()"
          viewBox="0 0 20 20"
          aria-hidden="true"
        >
          <path
            d="M10 1.6l2.47 5.01 5.53.8-4 3.9.94 5.5L10 14.21l-4.94 2.6.94-5.5-4-3.9 5.53-.8L10 1.6z"
          />
        </svg>
      }
      @if (showLabel()) {
        <span class="star-label">{{ label() }}</span>
      }
    </span>
  `,
  styles: `
    .star-rating {
      display: inline-flex;
      align-items: center;
      gap: 2px;
      vertical-align: middle;
    }

    .star-icon {
      width: 15px;
      height: 15px;
      fill: var(--border-strong);
      flex-shrink: 0;
    }

    .star-icon.star-filled {
      fill: var(--accent-gold);
    }

    .star-label {
      margin-left: 6px;
      font-size: 0.78rem;
      font-weight: 600;
      color: var(--ink-muted);
    }
  `,
})
export class StarRatingComponent {
  readonly stars = input.required<number>();
  readonly showLabel = input(false);
  readonly indices = [1, 2, 3, 4, 5] as const;
  readonly label = computed(() => `${this.stars()}-Star`);
}
