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
import { EMPTY, Subject, catchError, switchMap } from 'rxjs';
import { parseApiError } from '../../core/http/api-error';
import {
  HotelResponse,
  ParsedApiError,
  RoomTypeResponse,
} from '../../core/models/bookinghub.models';
import { HotelsApiService } from '../../core/services/hotels-api.service';
import { nonBlankValidator } from '../../core/utils/form.validators';
import { ErrorBannerComponent } from '../../shared/components/error-banner.component';
import { StarRatingComponent } from '../../shared/components/star-rating.component';

@Component({
  selector: 'app-admin-page',
  standalone: true,
  imports: [CurrencyPipe, ReactiveFormsModule, ErrorBannerComponent, StarRatingComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './admin-page.html',
  styleUrl: './admin-page.css',
})
export class AdminPage implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly destroyRef = inject(DestroyRef);
  private readonly hotelsApi = inject(HotelsApiService);

  private readonly roomTypesTrigger$ = new Subject<string | null>();

  readonly hotels = signal<HotelResponse[]>([]);
  readonly filterText = signal('');
  readonly loadingHotels = signal(false);
  readonly hotelsError = signal<ParsedApiError | null>(null);

  readonly selectedHotelId = signal<string | null>(null);
  readonly isCreatingNew = signal(false);
  readonly savingHotel = signal(false);
  readonly deletingHotel = signal(false);
  readonly confirmingDelete = signal(false);
  readonly hotelActionError = signal<ParsedApiError | null>(null);
  readonly hotelSuccessMessage = signal<string | null>(null);

  readonly roomTypes = signal<RoomTypeResponse[]>([]);
  readonly loadingRoomTypes = signal(false);
  readonly addingRoomType = signal(false);
  readonly editingPriceRoomTypeId = signal<string | null>(null);
  readonly savingRoomTypePrice = signal(false);
  readonly roomTypeError = signal<ParsedApiError | null>(null);
  readonly roomTypeSuccess = signal<string | null>(null);

  readonly filteredHotels = computed(() => {
    const q = this.filterText().trim().toLowerCase();
    if (!q) {
      return this.hotels();
    }
    return this.hotels().filter(
      (h) => h.name.toLowerCase().includes(q) || h.city.toLowerCase().includes(q),
    );
  });

  readonly selectedHotel = computed(() => {
    const id = this.selectedHotelId();
    if (!id) {
      return null;
    }
    return this.hotels().find((h) => h.id === id) ?? null;
  });

  readonly hotelForm = this.fb.nonNullable.group({
    name: ['', [nonBlankValidator, Validators.maxLength(200)]],
    city: ['', [nonBlankValidator, Validators.maxLength(100)]],
    address: ['', [nonBlankValidator, Validators.maxLength(300)]],
    stars: [4, [Validators.required, Validators.min(1), Validators.max(5)]],
    description: ['', [Validators.maxLength(2000)]],
  });

  readonly roomTypeForm = this.fb.nonNullable.group({
    name: ['', [nonBlankValidator, Validators.maxLength(100)]],
    capacity: [2, [Validators.required, Validators.min(1), Validators.max(20)]],
    pricePerNight: [120, [Validators.required, Validators.min(0.01), Validators.max(1_000_000)]],
    count: [5, [Validators.required, Validators.min(1), Validators.max(10_000)]],
  });

  readonly editPriceControl = this.fb.nonNullable.control(0.01, [
    Validators.required,
    Validators.min(0.01),
    Validators.max(1_000_000),
  ]);

  constructor() {
    this.roomTypesTrigger$
      .pipe(
        switchMap((hotelId) => {
          if (!hotelId) {
            this.roomTypes.set([]);
            this.loadingRoomTypes.set(false);
            return EMPTY;
          }

          this.loadingRoomTypes.set(true);
          this.roomTypeError.set(null);

          return this.hotelsApi.getRoomTypes(hotelId).pipe(
            catchError((err) => {
              this.loadingRoomTypes.set(false);
              this.roomTypeError.set(parseApiError(err, 'Failed to load room types'));
              return EMPTY;
            }),
          );
        }),
        takeUntilDestroyed(),
      )
      .subscribe((roomTypes) => {
        this.roomTypes.set(roomTypes);
        this.loadingRoomTypes.set(false);
      });
  }

  ngOnInit(): void {
    this.loadHotels();
  }

  onFilterChange(value: string): void {
    this.filterText.set(value);
  }

  startCreateHotel(): void {
    this.isCreatingNew.set(true);
    this.selectedHotelId.set(null);
    this.roomTypesTrigger$.next(null);
    this.confirmingDelete.set(false);
    this.editingPriceRoomTypeId.set(null);
    this.savingRoomTypePrice.set(false);
    this.hotelActionError.set(null);
    this.hotelSuccessMessage.set(null);
    this.roomTypeError.set(null);
    this.roomTypeSuccess.set(null);

    this.hotelForm.reset({
      name: '',
      city: '',
      address: '',
      stars: 4,
      description: '',
    });
  }

  selectHotel(hotel: HotelResponse): void {
    this.isCreatingNew.set(false);
    this.selectedHotelId.set(hotel.id);
    this.confirmingDelete.set(false);
    this.editingPriceRoomTypeId.set(null);
    this.savingRoomTypePrice.set(false);
    this.hotelActionError.set(null);
    this.hotelSuccessMessage.set(null);
    this.roomTypeError.set(null);
    this.roomTypeSuccess.set(null);

    this.hotelForm.reset({
      name: hotel.name,
      city: hotel.city,
      address: hotel.address,
      stars: hotel.stars,
      description: hotel.description ?? '',
    });

    this.roomTypesTrigger$.next(hotel.id);
  }

  saveHotel(): void {
    if (this.savingHotel()) {
      return;
    }

    if (this.hotelForm.invalid) {
      this.hotelForm.markAllAsTouched();
      return;
    }

    const raw = this.hotelForm.getRawValue();
    const payload = {
      name: raw.name.trim(),
      city: raw.city.trim(),
      address: raw.address.trim(),
      stars: Number(raw.stars),
      description: raw.description.trim() ? raw.description.trim() : null,
    };

    this.savingHotel.set(true);
    this.hotelActionError.set(null);
    this.hotelSuccessMessage.set(null);

    if (this.isCreatingNew()) {
      this.hotelsApi
        .create(payload)
        .pipe(takeUntilDestroyed(this.destroyRef))
        .subscribe({
          next: (created) => {
            this.savingHotel.set(false);
            this.hotels.update((list) =>
              [...list, created].sort((a, b) => a.name.localeCompare(b.name)),
            );
            this.selectHotel(created);
            this.hotelSuccessMessage.set(`Created hotel "${created.name}". Now add room types below.`);
          },
          error: (err) => {
            this.savingHotel.set(false);
            this.hotelActionError.set(parseApiError(err, 'Failed to create hotel'));
          },
        });
      return;
    }

    const id = this.selectedHotelId();
    if (!id) {
      this.savingHotel.set(false);
      return;
    }

    this.hotelsApi
      .update(id, payload)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (updated) => {
          this.savingHotel.set(false);
          this.hotels.update((list) =>
            list
              .map((h) => (h.id === updated.id ? updated : h))
              .sort((a, b) => a.name.localeCompare(b.name)),
          );
          this.hotelForm.reset({
            name: updated.name,
            city: updated.city,
            address: updated.address,
            stars: updated.stars,
            description: updated.description ?? '',
          });
          this.hotelSuccessMessage.set(`Saved updates to "${updated.name}".`);
        },
        error: (err) => {
          this.savingHotel.set(false);
          this.hotelActionError.set(parseApiError(err, 'Failed to update hotel'));
        },
      });
  }

  requestDeleteHotel(): void {
    this.confirmingDelete.set(true);
    this.hotelActionError.set(null);
  }

  cancelDeleteHotel(): void {
    this.confirmingDelete.set(false);
  }

  confirmDeleteHotel(): void {
    const hotel = this.selectedHotel();
    if (!hotel || this.deletingHotel()) {
      return;
    }

    this.deletingHotel.set(true);
    this.hotelActionError.set(null);
    this.hotelSuccessMessage.set(null);

    this.hotelsApi
      .delete(hotel.id)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.deletingHotel.set(false);
          this.confirmingDelete.set(false);
          const remaining = this.hotels().filter((h) => h.id !== hotel.id);
          this.hotels.set(remaining);
          if (remaining.length > 0) {
            this.selectHotel(remaining[0]);
          } else {
            this.startCreateHotel();
          }
          this.hotelSuccessMessage.set(`Deleted hotel "${hotel.name}".`);
        },
        error: (err) => {
          this.deletingHotel.set(false);
          this.confirmingDelete.set(false);
          this.hotelActionError.set(parseApiError(err, 'Unable to delete hotel'));
        },
      });
  }

  addRoomType(): void {
    const hotelId = this.selectedHotelId();
    if (!hotelId || this.addingRoomType()) {
      return;
    }

    if (this.roomTypeForm.invalid) {
      this.roomTypeForm.markAllAsTouched();
      return;
    }

    const raw = this.roomTypeForm.getRawValue();
    this.addingRoomType.set(true);
    this.roomTypeError.set(null);
    this.roomTypeSuccess.set(null);

    this.hotelsApi
      .createRoomType(hotelId, {
        name: raw.name.trim(),
        capacity: Number(raw.capacity),
        pricePerNight: Number(raw.pricePerNight),
        count: Number(raw.count),
      })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (created) => {
          this.addingRoomType.set(false);
          if (this.selectedHotelId() === hotelId) {
            this.roomTypes.update((list) =>
              [...list, created].sort(
                (a, b) => a.pricePerNight - b.pricePerNight || a.name.localeCompare(b.name),
              ),
            );
          }
          this.roomTypeForm.reset({
            name: '',
            capacity: 2,
            pricePerNight: 120,
            count: 5,
          });
          this.roomTypeSuccess.set(`Added room type "${created.name}".`);
        },
        error: (err) => {
          this.addingRoomType.set(false);
          this.roomTypeError.set(parseApiError(err, 'Unable to add room type'));
        },
      });
  }

  startEditRoomTypePrice(roomType: RoomTypeResponse): void {
    this.editingPriceRoomTypeId.set(roomType.id);
    this.editPriceControl.reset(roomType.pricePerNight);
    this.roomTypeError.set(null);
    this.roomTypeSuccess.set(null);
  }

  cancelEditRoomTypePrice(): void {
    this.editingPriceRoomTypeId.set(null);
    this.savingRoomTypePrice.set(false);
  }

  saveRoomTypePrice(roomType: RoomTypeResponse): void {
    const hotelId = this.selectedHotelId();
    if (
      !hotelId ||
      this.savingRoomTypePrice() ||
      this.editingPriceRoomTypeId() !== roomType.id
    ) {
      return;
    }

    const nextPrice = Number(this.editPriceControl.value);
    if (this.editPriceControl.invalid || !Number.isFinite(nextPrice) || nextPrice < 0.01) {
      this.editPriceControl.markAsTouched();
      return;
    }

    this.savingRoomTypePrice.set(true);
    this.roomTypeError.set(null);
    this.roomTypeSuccess.set(null);

    this.hotelsApi
      .changeRoomTypePrice(hotelId, roomType.id, nextPrice)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (updated) => {
          this.savingRoomTypePrice.set(false);
          this.editingPriceRoomTypeId.set(null);
          if (this.selectedHotelId() === hotelId) {
            this.roomTypes.update((list) =>
              list
                .map((item) => (item.id === updated.id ? updated : item))
                .sort((a, b) => a.pricePerNight - b.pricePerNight || a.name.localeCompare(b.name)),
            );
          }
          this.roomTypeSuccess.set(
            `Updated "${updated.name}" rate to $${updated.pricePerNight.toFixed(2)} / night.`,
          );
        },
        error: (err) => {
          this.savingRoomTypePrice.set(false);
          this.roomTypeError.set(parseApiError(err, 'Unable to update room type price'));
        },
      });
  }

  getHotelFieldError(fieldName: string): string | null {
    const control = this.hotelForm.get(fieldName);
    if (control && control.touched && control.invalid) {
      if (control.hasError('required')) {
        return 'This field is required.';
      }
      if (control.hasError('min') || control.hasError('max')) {
        return 'Value is outside the allowed range.';
      }
      if (control.hasError('maxlength')) {
        return 'Exceeds maximum allowed length.';
      }
    }

    const serverErrors = this.hotelActionError()?.fieldErrors[fieldName];
    return serverErrors && serverErrors.length > 0 ? serverErrors[0] : null;
  }

  getRoomTypeFieldError(fieldName: string): string | null {
    const control = this.roomTypeForm.get(fieldName);
    if (control && control.touched && control.invalid) {
      if (control.hasError('required')) {
        return 'Required.';
      }
      if (control.hasError('min') || control.hasError('max')) {
        return 'Out of range.';
      }
      if (control.hasError('maxlength')) {
        return 'Too long.';
      }
    }

    const serverErrors = this.roomTypeError()?.fieldErrors[fieldName];
    return serverErrors && serverErrors.length > 0 ? serverErrors[0] : null;
  }

  private loadHotels(): void {
    this.loadingHotels.set(true);
    this.hotelsError.set(null);

    this.hotelsApi
      .getAll()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (hotels) => {
          this.hotels.set(hotels);
          this.loadingHotels.set(false);
          if (hotels.length > 0 && !this.selectedHotelId() && !this.isCreatingNew()) {
            this.selectHotel(hotels[0]);
          } else if (hotels.length === 0) {
            this.startCreateHotel();
          }
        },
        error: (err) => {
          this.loadingHotels.set(false);
          this.hotelsError.set(parseApiError(err, 'Failed to load hotels'));
        },
      });
  }
}
