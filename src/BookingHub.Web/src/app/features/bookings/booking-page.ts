import { CurrencyPipe, DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { parseApiError } from '../../core/http/api-error';
import { BookingResponse, ParsedApiError } from '../../core/models/bookinghub.models';
import { BookingHistoryService } from '../../core/services/booking-history.service';
import { BookingsApiService } from '../../core/services/bookings-api.service';
import { ErrorBannerComponent } from '../../shared/components/error-banner.component';

@Component({
  selector: 'app-booking-page',
  standalone: true,
  imports: [CurrencyPipe, DatePipe, ReactiveFormsModule, RouterLink, ErrorBannerComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './booking-page.html',
  styleUrl: './booking-page.css',
})
export class BookingPage {
  private readonly fb = inject(FormBuilder);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly bookingsApi = inject(BookingsApiService);
  protected readonly bookingHistory = inject(BookingHistoryService);

  readonly lookupForm = this.fb.nonNullable.group({
    bookingId: ['', [Validators.required]],
  });

  readonly booking = signal<BookingResponse | null>(null);
  readonly loading = signal(false);
  readonly cancelling = signal(false);
  readonly confirmingCancel = signal(false);
  readonly copied = signal(false);
  readonly apiError = signal<ParsedApiError | null>(null);
  readonly cancelSuccess = signal(false);

  constructor() {
    this.route.paramMap.pipe(takeUntilDestroyed()).subscribe((params) => {
      const id = params.get('id')?.trim() ?? '';
      if (id) {
        this.lookupForm.patchValue({ bookingId: id }, { emitEvent: false });
        this.loadBooking(id);
      } else {
        this.booking.set(null);
        this.apiError.set(null);
        this.confirmingCancel.set(false);
        this.cancelSuccess.set(false);
      }
    });
  }

  onLookupSubmit(): void {
    if (this.lookupForm.invalid) {
      this.lookupForm.markAllAsTouched();
      return;
    }

    const id = this.lookupForm.controls.bookingId.value.trim();
    if (!id) {
      return;
    }

    if (this.route.snapshot.paramMap.get('id') === id) {
      this.loadBooking(id);
    } else {
      void this.router.navigate(['/bookings', id]);
    }
  }

  selectRecent(id: string): void {
    void this.router.navigate(['/bookings', id]);
  }

  requestCancel(): void {
    this.confirmingCancel.set(true);
    this.apiError.set(null);
  }

  abortCancel(): void {
    this.confirmingCancel.set(false);
  }

  confirmCancel(): void {
    const current = this.booking();
    if (!current) {
      return;
    }

    this.cancelling.set(true);
    this.apiError.set(null);
    this.cancelSuccess.set(false);

    this.bookingsApi.cancel(current.id).subscribe({
      next: (updated) => {
        this.cancelling.set(false);
        this.confirmingCancel.set(false);
        this.booking.set(updated);
        this.bookingHistory.record(updated);
        this.cancelSuccess.set(true);
      },
      error: (err) => {
        this.cancelling.set(false);
        this.confirmingCancel.set(false);
        this.apiError.set(parseApiError(err, 'Unable to cancel booking'));
      },
    });
  }

  async copyId(id: string): Promise<void> {
    try {
      await navigator.clipboard.writeText(id);
      this.copied.set(true);
      setTimeout(() => this.copied.set(false), 1800);
    } catch {
      this.copied.set(false);
    }
  }

  private loadBooking(id: string): void {
    this.loading.set(true);
    this.apiError.set(null);
    this.confirmingCancel.set(false);
    this.cancelSuccess.set(false);

    this.bookingsApi.getById(id).subscribe({
      next: (found) => {
        this.booking.set(found);
        this.bookingHistory.record(found);
        this.loading.set(false);
      },
      error: (err) => {
        this.booking.set(null);
        this.loading.set(false);
        this.apiError.set(parseApiError(err, 'Unable to load booking'));
      },
    });
  }
}
