import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { AdminPage } from './admin-page';

describe('AdminPage', () => {
  let httpMock: HttpTestingController;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [AdminPage],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    }).compileComponents();

    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('loads hotels and displays room types for the first hotel', async () => {
    const fixture = TestBed.createComponent(AdminPage);
    const component = fixture.componentInstance;
    fixture.detectChanges();

    const hotelsReq = httpMock.expectOne('/api/hotels');
    hotelsReq.flush([
      {
        id: 'hotel-1',
        name: 'Red Sea Mirage',
        city: 'Sharm El Sheikh',
        address: '8 Naama Bay',
        stars: 5,
        description: 'Coral reef bay.',
      },
    ]);

    const roomTypesReq = httpMock.expectOne('/api/hotels/hotel-1/room-types');
    roomTypesReq.flush([
      {
        id: 'rt-1',
        hotelId: 'hotel-1',
        name: 'Double',
        capacity: 2,
        pricePerNight: 180,
        count: 6,
      },
    ]);

    await fixture.whenStable();
    expect(component.selectedHotel()?.name).toBe('Red Sea Mirage');
    expect(component.roomTypes()).toHaveLength(1);
    expect((fixture.nativeElement as HTMLElement).textContent).toContain('Red Sea Mirage');
  });

  it('shows 409 Conflict ProblemDetails when deleting a hotel with bookings', async () => {
    const fixture = TestBed.createComponent(AdminPage);
    const component = fixture.componentInstance;
    fixture.detectChanges();

    httpMock.expectOne('/api/hotels').flush([
      {
        id: 'hotel-1',
        name: 'Cairo Citadel Inn',
        city: 'Cairo',
        address: '12 Salah Salem',
        stars: 4,
        description: null,
      },
    ]);
    httpMock.expectOne('/api/hotels/hotel-1/room-types').flush([]);
    await fixture.whenStable();

    component.requestDeleteHotel();
    component.confirmDeleteHotel();

    const deleteReq = httpMock.expectOne('/api/hotels/hotel-1');
    expect(deleteReq.request.method).toBe('DELETE');
    deleteReq.flush(
      {
        title: 'Hotel has bookings',
        detail: 'Cannot delete a hotel that has existing bookings.',
        status: 409,
      },
      { status: 409, statusText: 'Conflict' },
    );

    expect(component.hotelActionError()?.status).toBe(409);
    expect(component.hotelActionError()?.detail).toContain('existing bookings');
    expect(component.hotels()).toHaveLength(1);
  });

  it('cancels stale room-types requests when switching hotels quickly', () => {
    const fixture = TestBed.createComponent(AdminPage);
    const component = fixture.componentInstance;
    fixture.detectChanges();

    const hotels = [
      {
        id: 'hotel-1',
        name: 'Hotel A',
        city: 'Cairo',
        address: '1 A St',
        stars: 4,
        description: null,
      },
      {
        id: 'hotel-2',
        name: 'Hotel B',
        city: 'Alexandria',
        address: '2 B St',
        stars: 5,
        description: null,
      },
    ];
    httpMock.expectOne('/api/hotels').flush(hotels);

    const firstRoomTypesReq = httpMock.expectOne('/api/hotels/hotel-1/room-types');
    component.selectHotel(hotels[1]);
    expect(firstRoomTypesReq.cancelled).toBe(true);

    const secondRoomTypesReq = httpMock.expectOne('/api/hotels/hotel-2/room-types');
    secondRoomTypesReq.flush([
      {
        id: 'rt-b',
        hotelId: 'hotel-2',
        name: 'Sea Suite',
        capacity: 4,
        pricePerNight: 300,
        count: 3,
      },
    ]);

    expect(component.selectedHotelId()).toBe('hotel-2');
    expect(component.roomTypes().map((rt) => rt.name)).toEqual(['Sea Suite']);
  });

  it('updates room type nightly price inline via PATCH /room-types/{id}/price', async () => {
    const fixture = TestBed.createComponent(AdminPage);
    const component = fixture.componentInstance;
    fixture.detectChanges();

    httpMock.expectOne('/api/hotels').flush([
      {
        id: 'hotel-1',
        name: 'Red Sea Mirage',
        city: 'Sharm El Sheikh',
        address: '8 Naama Bay',
        stars: 5,
        description: 'Coral reef bay.',
      },
    ]);

    httpMock.expectOne('/api/hotels/hotel-1/room-types').flush([
      {
        id: 'rt-1',
        hotelId: 'hotel-1',
        name: 'Double',
        capacity: 2,
        pricePerNight: 180,
        count: 6,
        currency: 'USD',
      },
      {
        id: 'rt-2',
        hotelId: 'hotel-1',
        name: 'Suite',
        capacity: 4,
        pricePerNight: 250,
        count: 2,
        currency: 'USD',
      },
    ]);

    await fixture.whenStable();
    const roomType = component.roomTypes()[0];
    component.startEditRoomTypePrice(roomType);
    expect(component.editingPriceRoomTypeId()).toBe('rt-1');
    expect(component.editPriceControl.value).toBe(180);

    component.editPriceControl.setValue(310);
    component.saveRoomTypePrice(roomType);

    const patchReq = httpMock.expectOne('/api/hotels/hotel-1/room-types/rt-1/price');
    expect(patchReq.request.method).toBe('PATCH');
    expect(patchReq.request.body).toEqual({ pricePerNight: 310 });

    patchReq.flush({
      id: 'rt-1',
      hotelId: 'hotel-1',
      name: 'Double',
      capacity: 2,
      pricePerNight: 310,
      count: 6,
      currency: 'USD',
    });

    expect(component.editingPriceRoomTypeId()).toBeNull();
    expect(component.roomTypes().map((rt) => rt.name)).toEqual(['Suite', 'Double']);
    expect(component.roomTypes().find((rt) => rt.id === 'rt-1')?.pricePerNight).toBe(310);
    expect(component.roomTypeSuccess()).toContain('$310.00');
  });

  it('rejects invalid inline price edits without calling the API', async () => {
    const fixture = TestBed.createComponent(AdminPage);
    const component = fixture.componentInstance;
    fixture.detectChanges();

    httpMock.expectOne('/api/hotels').flush([
      {
        id: 'hotel-1',
        name: 'Red Sea Mirage',
        city: 'Sharm El Sheikh',
        address: '8 Naama Bay',
        stars: 5,
        description: null,
      },
    ]);
    httpMock.expectOne('/api/hotels/hotel-1/room-types').flush([
      {
        id: 'rt-1',
        hotelId: 'hotel-1',
        name: 'Double',
        capacity: 2,
        pricePerNight: 180,
        count: 6,
        currency: 'USD',
      },
    ]);

    await fixture.whenStable();
    const roomType = component.roomTypes()[0];
    component.startEditRoomTypePrice(roomType);
    component.editPriceControl.setValue(0);
    component.saveRoomTypePrice(roomType);

    httpMock.expectNone('/api/hotels/hotel-1/room-types/rt-1/price');
    expect(component.editPriceControl.invalid).toBe(true);

    component.cancelEditRoomTypePrice();
    expect(component.editingPriceRoomTypeId()).toBeNull();
  });
});
