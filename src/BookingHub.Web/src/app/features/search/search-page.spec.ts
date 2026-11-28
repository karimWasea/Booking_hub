import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { SearchPage } from './search-page';

describe('SearchPage', () => {
  let httpMock: HttpTestingController;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [SearchPage],
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()],
    }).compileComponents();

    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('loads search results and reserves a selected room', async () => {
    const fixture = TestBed.createComponent(SearchPage);
    const component = fixture.componentInstance;
    fixture.detectChanges();

    const initialSearch = httpMock.expectOne((r) => r.url === '/api/hotels/search');
    initialSearch.flush({
      items: [
        {
          id: 'hotel-1',
          name: 'Nile Horizon Hotel',
          city: 'Cairo',
          address: '10 Corniche St',
          stars: 5,
          description: 'Overlooking the Nile.',
          roomTypes: [
            {
              id: 'rt-double',
              name: 'Double',
              capacity: 2,
              pricePerNight: 150,
              availableCount: 4,
              totalPrice: 450,
            },
          ],
        },
      ],
      page: 1,
      pageSize: 5,
      totalCount: 1,
      totalPages: 1,
    });

    await fixture.whenStable();
    const element = fixture.nativeElement as HTMLElement;
    expect(element.textContent).toContain('Nile Horizon Hotel');
    expect(element.textContent).toContain('4 left');

    const hotel = component.items()[0];
    component.openBookingModal(hotel, hotel.roomTypes[0]);
    component.bookingForm.patchValue({
      guestName: 'Karim Naser',
      guestEmail: 'karim@example.com',
      checkIn: '2027-01-10',
      checkOut: '2027-01-13',
      guests: 2,
    });
    component.submitBooking();

    const createBookingReq = httpMock.expectOne('/api/bookings');
    expect(createBookingReq.request.method).toBe('POST');
    createBookingReq.flush({
      id: 'booking-123',
      hotelId: 'hotel-1',
      hotelName: 'Nile Horizon Hotel',
      roomTypeId: 'rt-double',
      roomTypeName: 'Double',
      guestName: 'Karim Naser',
      guestEmail: 'karim@example.com',
      checkIn: '2027-01-10',
      checkOut: '2027-01-13',
      nights: 3,
      guests: 2,
      totalPrice: 450,
      status: 'Confirmed',
      createdAtUtc: '2027-01-01T00:00:00Z',
      cancelledAtUtc: null,
    });

    const refreshSearch = httpMock.expectOne((r) => r.url === '/api/hotels/search');
    refreshSearch.flush({
      items: [
        {
          ...hotel,
          roomTypes: [{ ...hotel.roomTypes[0], availableCount: 3 }],
        },
      ],
      page: 1,
      pageSize: 5,
      totalCount: 1,
      totalPages: 1,
    });

    expect(component.confirmedBooking()?.id).toBe('booking-123');
    expect(component.items()[0].roomTypes[0].availableCount).toBe(3);
  });

  it('cancels stale search requests when switching cities and enforces room capacity in booking modal', () => {
    const fixture = TestBed.createComponent(SearchPage);
    const component = fixture.componentInstance;
    fixture.detectChanges();

    const firstReq = httpMock.expectOne((r) => r.url === '/api/hotels/search');
    component.selectCity('Cairo');
    expect(firstReq.cancelled).toBe(true);

    const secondReq = httpMock.expectOne(
      (r) => r.url === '/api/hotels/search' && r.params.get('city') === 'Cairo',
    );
    secondReq.flush({
      items: [
        {
          id: 'hotel-1',
          name: 'Cairo Stay',
          city: 'Cairo',
          address: '1 Nile Rd',
          stars: 4,
          description: null,
          roomTypes: [
            {
              id: 'rt-single',
              name: 'Single',
              capacity: 1,
              pricePerNight: 90,
              availableCount: 2,
              totalPrice: 270,
            },
          ],
        },
      ],
      page: 1,
      pageSize: 5,
      totalCount: 1,
      totalPages: 1,
    });

    const hotel = component.items()[0];
    component.openBookingModal(hotel, hotel.roomTypes[0]);
    component.bookingForm.patchValue({
      guestName: 'Karim Naser',
      guestEmail: 'karim@example.com',
      guests: 2,
    });

    expect(component.bookingForm.controls.guests.invalid).toBe(true);
    component.submitBooking();
    httpMock.expectNone('/api/bookings');
  });

  it('cancels an in-flight booking request if the modal is closed', () => {
    const fixture = TestBed.createComponent(SearchPage);
    const component = fixture.componentInstance;
    fixture.detectChanges();

    httpMock.expectOne((r) => r.url === '/api/hotels/search').flush({
      items: [
        {
          id: 'hotel-1',
          name: 'Nile Horizon Hotel',
          city: 'Cairo',
          address: '10 Corniche St',
          stars: 5,
          description: null,
          roomTypes: [
            {
              id: 'rt-double',
              name: 'Double',
              capacity: 2,
              pricePerNight: 150,
              availableCount: 2,
              totalPrice: 450,
            },
          ],
        },
      ],
      page: 1,
      pageSize: 5,
      totalCount: 1,
      totalPages: 1,
    });

    const hotel = component.items()[0];
    component.openBookingModal(hotel, hotel.roomTypes[0]);
    component.bookingForm.patchValue({
      guestName: 'Karim Naser',
      guestEmail: 'karim@example.com',
      checkIn: '2027-01-10',
      checkOut: '2027-01-13',
      guests: 2,
    });
    component.submitBooking();

    const createReq = httpMock.expectOne('/api/bookings');
    component.closeBookingModal();
    expect(createReq.cancelled).toBe(true);
    expect(component.selectedRoom()).toBeNull();
  });

  it('computes weekend-aware modal quote and shows weekend surcharge note for Fri/Sat stays', async () => {
    const fixture = TestBed.createComponent(SearchPage);
    const component = fixture.componentInstance;
    fixture.detectChanges();

    httpMock.expectOne((r) => r.url === '/api/hotels/search').flush({
      items: [
        {
          id: 'hotel-1',
          name: 'Nile Horizon Hotel',
          city: 'Cairo',
          address: '10 Corniche St',
          stars: 5,
          description: null,
          roomTypes: [
            {
              id: 'rt-double',
              name: 'Double',
              capacity: 2,
              pricePerNight: 150,
              availableCount: 3,
              totalPrice: 510,
              currency: 'USD',
            },
          ],
        },
      ],
      page: 1,
      pageSize: 5,
      totalCount: 1,
      totalPages: 1,
    });

    await fixture.whenStable();
    const element = fixture.nativeElement as HTMLElement;
    expect(element.textContent).toContain('optimistic concurrency');
    expect(element.textContent).toContain('xmin');

    const hotel = component.items()[0];
    component.openBookingModal(hotel, hotel.roomTypes[0]);

    // Thu 2027-01-07 ($150) + Fri 2027-01-08 ($180) + Sat 2027-01-09 ($180) = $510
    component.bookingForm.patchValue({
      checkIn: '2027-01-07',
      checkOut: '2027-01-10',
    });
    fixture.detectChanges();

    expect(component.modalWeekendNights()).toBe(2);
    expect(component.estimatedTotalPrice()).toBe(510);
    expect(element.textContent).toContain('Includes +20% Fri/Sat weekend rate');
    expect(element.textContent).toContain('$510.00');

    // Sun 2027-01-10 to Wed 2027-01-13 -> 0 weekend nights -> $450
    component.bookingForm.patchValue({
      checkIn: '2027-01-10',
      checkOut: '2027-01-13',
    });
    fixture.detectChanges();

    expect(component.modalWeekendNights()).toBe(0);
    expect(component.estimatedTotalPrice()).toBe(450);
    expect(element.textContent).not.toContain('Includes +20% Fri/Sat weekend rate');
  });
});
