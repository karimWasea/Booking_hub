import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, ParamMap, convertToParamMap, provideRouter } from '@angular/router';
import { BehaviorSubject } from 'rxjs';
import { BookingPage } from './booking-page';

describe('BookingPage', () => {
  let httpMock: HttpTestingController;
  let paramMap$: BehaviorSubject<ParamMap>;

  beforeEach(async () => {
    paramMap$ = new BehaviorSubject<ParamMap>(convertToParamMap({ id: 'booking-1' }));

    await TestBed.configureTestingModule({
      imports: [BookingPage],
      providers: [
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
        {
          provide: ActivatedRoute,
          useValue: {
            paramMap: paramMap$.asObservable(),
            get snapshot() {
              return { paramMap: paramMap$.value };
            },
          },
        },
      ],
    }).compileComponents();

    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('loads booking from route param and cancels after confirmation', async () => {
    const fixture = TestBed.createComponent(BookingPage);
    const component = fixture.componentInstance;
    fixture.detectChanges();

    const getReq = httpMock.expectOne('/api/bookings/booking-1');
    expect(getReq.request.method).toBe('GET');
    getReq.flush({
      id: 'booking-1',
      hotelId: 'h-1',
      hotelName: 'Alexandria Corniche Grand',
      roomTypeId: 'rt-1',
      roomTypeName: 'Suite',
      guestName: 'Amira Hassan',
      guestEmail: 'amira@example.com',
      checkIn: '2027-02-01',
      checkOut: '2027-02-04',
      nights: 3,
      guests: 2,
      totalPrice: 660,
      status: 'Confirmed',
      createdAtUtc: '2027-01-10T10:00:00Z',
      cancelledAtUtc: null,
    });

    await fixture.whenStable();
    expect(component.booking()?.status).toBe('Confirmed');

    component.requestCancel();
    expect(component.confirmingCancel()).toBe(true);
    component.confirmCancel();

    const cancelReq = httpMock.expectOne('/api/bookings/booking-1/cancel');
    expect(cancelReq.request.method).toBe('POST');
    cancelReq.flush({
      id: 'booking-1',
      hotelId: 'h-1',
      hotelName: 'Alexandria Corniche Grand',
      roomTypeId: 'rt-1',
      roomTypeName: 'Suite',
      guestName: 'Amira Hassan',
      guestEmail: 'amira@example.com',
      checkIn: '2027-02-01',
      checkOut: '2027-02-04',
      nights: 3,
      guests: 2,
      totalPrice: 660,
      status: 'Cancelled',
      createdAtUtc: '2027-01-10T10:00:00Z',
      cancelledAtUtc: '2027-01-11T09:00:00Z',
    });

    expect(component.booking()?.status).toBe('Cancelled');
    expect(component.cancelSuccess()).toBe(true);
  });

  it('cancels stale booking fetch when route id changes rapidly', () => {
    const fixture = TestBed.createComponent(BookingPage);
    const component = fixture.componentInstance;
    fixture.detectChanges();

    const firstReq = httpMock.expectOne('/api/bookings/booking-1');
    paramMap$.next(convertToParamMap({ id: 'booking-2' }));
    expect(firstReq.cancelled).toBe(true);

    const secondReq = httpMock.expectOne('/api/bookings/booking-2');
    secondReq.flush({
      id: 'booking-2',
      hotelId: 'h-2',
      hotelName: 'Nile Corniche Palace',
      roomTypeId: 'rt-2',
      roomTypeName: 'Double',
      guestName: 'Karim Naser',
      guestEmail: 'karim@example.com',
      checkIn: '2027-03-01',
      checkOut: '2027-03-03',
      nights: 2,
      guests: 2,
      totalPrice: 440,
      status: 'Confirmed',
      createdAtUtc: '2027-01-12T10:00:00Z',
      cancelledAtUtc: null,
    });

    expect(component.booking()?.id).toBe('booking-2');
  });
});
