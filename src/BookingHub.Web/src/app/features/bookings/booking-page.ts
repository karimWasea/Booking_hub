import { CurrencyPipe, DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { EMPTY, Subject, catchError, map, merge, switchMap } from 'rxjs';
import { parseApiError } from '../../core/http/api-error';
import { BookingResponse, BookingStatus, ParsedApiError } from '../../core/models/bookinghub.models';
import { BookingHistoryService } from '../../core/services/booking-history.service';
import { BookingsApiService } from '../../core/services/bookings-api.service';
import { nonBlankValidator } from '../../core/utils/form.validators';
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
  private readonly destroyRef = inject(DestroyRef);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly bookingsApi = inject(BookingsApiService);
  protected readonly bookingHistory = inject(BookingHistoryService);

  private readonly reloadTrigger$ = new Subject<string>();
  private copyTimeoutId: ReturnType<typeof setTimeout> | null = null;

  readonly lookupForm = this.fb.nonNullable.group({
    bookingId: ['', [nonBlankValidator]],
  });

  readonly booking = signal<BookingResponse | null>(null);
  readonly loading = signal(false);
  readonly cancelling = signal(false);
  readonly completing = signal(false);
  readonly confirmingCancel = signal(false);
  readonly copied = signal(false);
  readonly apiError = signal<ParsedApiError | null>(null);
  readonly cancelSuccess = signal(false);
  readonly completeSuccess = signal(false);

  constructor() {
    this.destroyRef.onDestroy(() => {
      if (this.copyTimeoutId !== null) {
        clearTimeout(this.copyTimeoutId);
      }
    });

    merge(
      this.route.paramMap.pipe(map((params) => params.get('id')?.trim() ?? '')),
      this.reloadTrigger$,
    )
      .pipe(
        switchMap((id) => {
          if (!id) {
            this.booking.set(null);
            this.loading.set(false);
            this.apiError.set(null);
            this.confirmingCancel.set(false);
            this.cancelSuccess.set(false);
            this.completeSuccess.set(false);
            return EMPTY;
          }

          this.lookupForm.patchValue({ bookingId: id }, { emitEvent: false });
          this.loading.set(true);
          this.apiError.set(null);
          this.confirmingCancel.set(false);
          this.cancelSuccess.set(false);
          this.completeSuccess.set(false);

          return this.bookingsApi.getById(id).pipe(
            catchError((err) => {
              this.booking.set(null);
              this.loading.set(false);
              this.apiError.set(parseApiError(err, 'Unable to load booking'));
              return EMPTY;
            }),
          );
        }),
        takeUntilDestroyed(),
      )
      .subscribe((found) => {
        this.booking.set(found);
        this.bookingHistory.record(found);
        this.loading.set(false);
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
      this.reloadTrigger$.next(id);
    } else {
      void this.router.navigate(['/bookings', id]);
    }
  }

  selectRecent(id: string): void {
    void this.router.navigate(['/bookings', id]);
  }

  statusBadgeClass(status: BookingStatus): string {
    switch (status) {
      case 'Pending':
        return 'badge-warm';
      case 'Confirmed':
        return 'badge-teal';
      case 'Completed':
        return 'badge-completed';
      case 'Cancelled':
        return 'badge-danger';
    }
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
    if (!current || this.cancelling() || this.completing()) {
      return;
    }

    this.cancelling.set(true);
    this.apiError.set(null);
    this.cancelSuccess.set(false);
    this.completeSuccess.set(false);

    this.bookingsApi
      .cancel(current.id)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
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

  markCompleted(): void {
    const current = this.booking();
    if (!current || this.completing() || this.cancelling()) {
      return;
    }

    this.completing.set(true);
    this.confirmingCancel.set(false);
    this.apiError.set(null);
    this.cancelSuccess.set(false);
    this.completeSuccess.set(false);

    this.bookingsApi
      .complete(current.id)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (updated) => {
          this.completing.set(false);
          this.booking.set(updated);
          this.bookingHistory.record(updated);
          this.completeSuccess.set(true);
        },
        error: (err) => {
          this.completing.set(false);
          this.apiError.set(parseApiError(err, 'Unable to complete booking'));
        },
      });
  }

  async copyId(id: string): Promise<void> {
    try {
      await navigator.clipboard.writeText(id);
      this.copied.set(true);
      if (this.copyTimeoutId !== null) {
        clearTimeout(this.copyTimeoutId);
      }
      this.copyTimeoutId = setTimeout(() => {
        this.copied.set(false);
        this.copyTimeoutId = null;
      }, 1800);
    } catch {
      this.copied.set(false);
    }
  }
}
