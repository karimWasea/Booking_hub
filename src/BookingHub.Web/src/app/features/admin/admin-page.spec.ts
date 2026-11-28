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
});
