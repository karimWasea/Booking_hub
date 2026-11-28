import { CurrencyPipe } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  OnInit,
  computed,
  inject,
  signal,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { EMPTY, Subject, Subscription, catchError, switchMap } from 'rxjs';
import { parseApiError } from '../../core/http/api-error';
import {
  AvailableRoomTypeResponse,
  BookingResponse,
  HotelSearchItemResponse,
  ParsedApiError,
} from '../../core/models/bookinghub.models';
import { BookingHistoryService } from '../../core/services/booking-history.service';
import { BookingsApiService } from '../../core/services/bookings-api.service';
import { HotelsApiService } from '../../core/services/hotels-api.service';
import {
  addDaysIso,
  calculateNights,
  calculateWeekendAwareTotal,
  countWeekendNights,
  todayUtcIso,
} from '../../core/utils/date.utils';
import { nonBlankValidator } from '../../core/utils/form.validators';
import { ErrorBannerComponent } from '../../shared/components/error-banner.component';
import { StarRatingComponent } from '../../shared/components/star-rating.component';

interface SelectedRoomContext {
  hotel: HotelSearchItemResponse;
  roomType: AvailableRoomTypeResponse;
}

@Component({
  selector: 'app-search-page',
  standalone: true,
  imports: [
    CurrencyPipe,
    ReactiveFormsModule,
    RouterLink,
    ErrorBannerComponent,
    StarRatingComponent,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './search-page.html',
  styleUrl: './search-page.css',
})
export class SearchPage implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly destroyRef = inject(DestroyRef);
  private readonly hotelsApi = inject(HotelsApiService);
  private readonly bookingsApi = inject(BookingsApiService);
  private readonly bookingHistory = inject(BookingHistoryService);

  private readonly searchTrigger$ = new Subject<number>();
  private bookingSubmitSub: Subscription | null = null;

  readonly quickCities = ['', 'Cairo', 'Alexandria', 'Sharm El Sheikh'] as const;
  readonly todayIso = todayUtcIso();

  readonly searchForm = this.fb.nonNullable.group({
    city: [''],
    checkIn: [addDaysIso(this.todayIso, 1)],
    checkOut: [addDaysIso(this.todayIso, 4)],
    guests: [2, [Validators.min(1), Validators.max(20)]],
    pageSize: [5],
  });

  readonly bookingForm = this.fb.nonNullable.group({
    guestName: ['', [nonBlankValidator, Validators.maxLength(200)]],
    guestEmail: ['', [nonBlankValidator, Validators.email, Validators.maxLength(254)]],
    checkIn: [addDaysIso(this.todayIso, 1), [Validators.required]],
    checkOut: [addDaysIso(this.todayIso, 4), [Validators.required]],
    guests: [2, [Validators.required, Validators.min(1), Validators.max(20)]],
  });

  readonly loading = signal(false);
  readonly searchError = signal<ParsedApiError | null>(null);
  readonly items = signal<HotelSearchItemResponse[]>([]);
  readonly page = signal(1);
  readonly pageSize = signal(5);
  readonly totalCount = signal(0);
  readonly totalPages = signal(0);
  readonly activeCityChip = signal('');

  readonly selectedRoom = signal<SelectedRoomContext | null>(null);
  readonly bookingSubmitting = signal(false);
  readonly bookingError = signal<ParsedApiError | null>(null);
  readonly confirmedBooking = signal<BookingResponse | null>(null);
  readonly modalDates = signal<{ checkIn: string; checkOut: string }>({
    checkIn: addDaysIso(this.todayIso, 1),
    checkOut: addDaysIso(this.todayIso, 4),
  });
  private readonly searchCheckInSignal = signal(addDaysIso(this.todayIso, 1));
  private readonly searchDatesSignal = signal<{ checkIn: string; checkOut: string }>({
    checkIn: addDaysIso(this.todayIso, 1),
    checkOut: addDaysIso(this.todayIso, 4),
  });

  readonly activeNights = computed(() => {
    const { checkIn, checkOut } = this.searchDatesSignal();
    return calculateNights(checkIn, checkOut);
  });

  readonly activeWeekendNights = computed(() => {
    const { checkIn, checkOut } = this.searchDatesSignal();
    return countWeekendNights(checkIn, checkOut);
  });

  readonly minSearchCheckOut = computed(() => {
    const checkIn = this.searchCheckInSignal().trim();
    return checkIn ? addDaysIso(checkIn, 1) : this.todayIso;
  });

  readonly minModalCheckOut = computed(() => {
    const checkIn = this.modalDates().checkIn.trim();
    return checkIn ? addDaysIso(checkIn, 1) : this.todayIso;
  });

  readonly modalNights = computed(() => {
    const { checkIn, checkOut } = this.modalDates();
    return calculateNights(checkIn, checkOut);
  });

  readonly modalWeekendNights = computed(() => {
    const { checkIn, checkOut } = this.modalDates();
    return countWeekendNights(checkIn, checkOut);
  });

  readonly estimatedTotalPrice = computed(() => {
    const selected = this.selectedRoom();
    if (!selected) {
      return 0;
    }
    const { checkIn, checkOut } = this.modalDates();
    return calculateWeekendAwareTotal(checkIn, checkOut, selected.roomType.pricePerNight);
  });

  constructor() {
    this.destroyRef.onDestroy(() => {
      this.bookingSubmitSub?.unsubscribe();
    });

    this.searchForm.controls.checkIn.valueChanges
      .pipe(takeUntilDestroyed())
      .subscribe((checkIn) => {
        this.searchCheckInSignal.set(checkIn);
      });

    this.bookingForm.controls.checkIn.valueChanges
      .pipe(takeUntilDestroyed())
      .subscribe((checkIn) => {
        this.modalDates.update((prev) => ({ ...prev, checkIn }));
      });

    this.bookingForm.controls.checkOut.valueChanges
      .pipe(takeUntilDestroyed())
      .subscribe((checkOut) => {
        this.modalDates.update((prev) => ({ ...prev, checkOut }));
      });

    this.searchTrigger$
      .pipe(
        switchMap((targetPage) => {
          const raw = this.searchForm.getRawValue();
          const checkIn = raw.checkIn.trim();
          const checkOut = raw.checkOut.trim();
          const guestsRaw = raw.guests as number | string | null | undefined;
          const guests =
            guestsRaw !== null && guestsRaw !== undefined && String(guestsRaw).trim() !== ''
              ? Number(guestsRaw)
              : undefined;

          this.loading.set(true);
          this.searchError.set(null);
          this.searchDatesSignal.set({ checkIn, checkOut });

          return this.hotelsApi
            .search({
              city: raw.city.trim() || undefined,
              checkIn: checkIn || undefined,
              checkOut: checkOut || undefined,
              guests,
              page: targetPage,
              pageSize: Number(raw.pageSize) || 5,
            })
            .pipe(
              catchError((err) => {
                this.loading.set(false);
                this.searchError.set(parseApiError(err, 'Hotel search failed'));
                return EMPTY;
              }),
            );
        }),
        takeUntilDestroyed(),
      )
      .subscribe((res) => {
        this.items.set(res.items);
        this.page.set(res.page);
        this.pageSize.set(res.pageSize);
        this.totalCount.set(res.totalCount);
        this.totalPages.set(res.totalPages);
        this.loading.set(false);
      });
  }

  ngOnInit(): void {
    this.runSearch(1);
  }

  selectCity(city: string): void {
    this.activeCityChip.set(city);
    this.searchForm.patchValue({ city });
    this.runSearch(1);
  }

  clearDates(): void {
    this.searchForm.patchValue({ checkIn: '', checkOut: '' });
    this.runSearch(1);
  }

  applySampleDates(): void {
    this.searchForm.patchValue({
      checkIn: addDaysIso(this.todayIso, 1),
      checkOut: addDaysIso(this.todayIso, 4),
    });
    this.runSearch(1);
  }

  onSearchSubmit(): void {
    if (this.searchForm.invalid) {
      this.searchForm.markAllAsTouched();
      return;
    }

    this.activeCityChip.set(this.searchForm.controls.city.value.trim());
    this.runSearch(1);
  }

  goToPage(targetPage: number): void {
    if (targetPage < 1 || (this.totalPages() > 0 && targetPage > this.totalPages())) {
      return;
    }
    this.runSearch(targetPage);
  }

  openBookingModal(hotel: HotelSearchItemResponse, roomType: AvailableRoomTypeResponse): void {
    this.bookingSubmitSub?.unsubscribe();
    this.bookingSubmitSub = null;

    const raw = this.searchForm.getRawValue();
    const fallbackCheckIn = addDaysIso(this.todayIso, 1);
    const fallbackCheckOut = addDaysIso(this.todayIso, 4);
    const checkIn = raw.checkIn && raw.checkOut ? raw.checkIn : fallbackCheckIn;
    const checkOut = raw.checkIn && raw.checkOut ? raw.checkOut : fallbackCheckOut;
    const guests = Math.min(Math.max(1, raw.guests || 1), roomType.capacity);

    this.selectedRoom.set({ hotel, roomType });
    this.confirmedBooking.set(null);
    this.bookingError.set(null);
    this.bookingSubmitting.set(false);

    this.bookingForm.controls.guests.setValidators([
      Validators.required,
      Validators.min(1),
      Validators.max(roomType.capacity),
    ]);
    this.bookingForm.reset({
      guestName: '',
      guestEmail: '',
      checkIn,
      checkOut,
      guests,
    });
    this.bookingForm.controls.guests.updateValueAndValidity({ emitEvent: false });
    this.modalDates.set({ checkIn, checkOut });
  }

  closeBookingModal(): void {
    this.bookingSubmitSub?.unsubscribe();
    this.bookingSubmitSub = null;
    this.selectedRoom.set(null);
    this.confirmedBooking.set(null);
    this.bookingError.set(null);
    this.bookingSubmitting.set(false);
  }

  submitBooking(): void {
    const context = this.selectedRoom();
    if (!context || this.bookingSubmitting()) {
      return;
    }

    if (this.bookingForm.invalid) {
      this.bookingForm.markAllAsTouched();
      return;
    }

    const raw = this.bookingForm.getRawValue();
    this.bookingSubmitting.set(true);
    this.bookingError.set(null);

    this.bookingSubmitSub?.unsubscribe();
    this.bookingSubmitSub = this.bookingsApi
      .create({
        roomTypeId: context.roomType.id,
        guestName: raw.guestName.trim(),
        guestEmail: raw.guestEmail.trim(),
        checkIn: raw.checkIn,
        checkOut: raw.checkOut,
        guests: Number(raw.guests),
      })
      .subscribe({
        next: (booking) => {
          this.bookingSubmitSub = null;
          this.bookingSubmitting.set(false);
          this.confirmedBooking.set(booking);
          this.bookingHistory.record(booking);
          this.runSearch(this.page());
        },
        error: (err) => {
          this.bookingSubmitSub = null;
          this.bookingSubmitting.set(false);
          this.bookingError.set(parseApiError(err, 'Unable to complete booking'));
        },
      });
  }

  getSearchFieldError(fieldName: string): string | null {
    const control = this.searchForm.get(fieldName);
    if (control && control.touched && control.invalid) {
      if (control.hasError('min')) {
        return 'Must be at least 1.';
      }
      if (control.hasError('max')) {
        return 'Cannot exceed 20.';
      }
    }
    return null;
  }

  getModalFieldError(fieldName: string): string | null {
    const control = this.bookingForm.get(fieldName);
    if (control && control.touched && control.invalid) {
      if (control.hasError('required')) {
        return 'This field is required.';
      }
      if (control.hasError('email')) {
        return 'Enter a valid email address.';
      }
      if (control.hasError('min')) {
        return 'Value is below the allowed minimum.';
      }
      if (control.hasError('max')) {
        return 'Value exceeds the allowed maximum.';
      }
      if (control.hasError('maxlength')) {
        return 'Exceeds maximum allowed length.';
      }
    }

    const serverErrors = this.bookingError()?.fieldErrors[fieldName];
    return serverErrors && serverErrors.length > 0 ? serverErrors[0] : null;
  }

  private runSearch(targetPage: number): void {
    this.searchTrigger$.next(targetPage);
  }
}
