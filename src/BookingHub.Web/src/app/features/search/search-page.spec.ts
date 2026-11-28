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
});
