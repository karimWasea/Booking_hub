import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { HotelsApiService } from './hotels-api.service';

describe('HotelsApiService', () => {
  let service: HotelsApiService;
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });

    service = TestBed.inject(HotelsApiService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('builds search query params omitting blank optional filters', () => {
    service
      .search({
        city: '  Cairo ',
        checkIn: '2027-01-10',
        checkOut: '2027-01-13',
        guests: 2,
        page: 1,
        pageSize: 5,
      })
      .subscribe();

    const req = httpMock.expectOne((r) => r.url === '/api/hotels/search');
    expect(req.request.method).toBe('GET');
    expect(req.request.params.get('city')).toBe('Cairo');
    expect(req.request.params.get('checkIn')).toBe('2027-01-10');
    expect(req.request.params.get('checkOut')).toBe('2027-01-13');
    expect(req.request.params.get('guests')).toBe('2');
    expect(req.request.params.get('page')).toBe('1');
    expect(req.request.params.get('pageSize')).toBe('5');

    req.flush({
      items: [],
      page: 1,
      pageSize: 5,
      totalCount: 0,
      totalPages: 0,
    });
  });

  it('sends room type creation payload with count property', () => {
    service
      .createRoomType('hotel-1', {
        name: 'Deluxe Suite',
        capacity: 4,
        pricePerNight: 220,
        count: 3,
      })
      .subscribe();

    const req = httpMock.expectOne('/api/hotels/hotel-1/room-types');
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({
      name: 'Deluxe Suite',
      capacity: 4,
      pricePerNight: 220,
      count: 3,
    });

    req.flush({
      id: 'rt-1',
      hotelId: 'hotel-1',
      name: 'Deluxe Suite',
      capacity: 4,
      pricePerNight: 220,
      count: 3,
      currency: 'USD',
    });
  });

  it('patches room type nightly price via changeRoomTypePrice', () => {
    let responsePrice = 0;
    service.changeRoomTypePrice('hotel-1', 'rt-1', 265.5).subscribe((rt) => {
      responsePrice = rt.pricePerNight;
    });

    const req = httpMock.expectOne('/api/hotels/hotel-1/room-types/rt-1/price');
    expect(req.request.method).toBe('PATCH');
    expect(req.request.body).toEqual({ pricePerNight: 265.5 });

    req.flush({
      id: 'rt-1',
      hotelId: 'hotel-1',
      name: 'Deluxe Suite',
      capacity: 4,
      pricePerNight: 265.5,
      count: 3,
      currency: 'USD',
    });

    expect(responsePrice).toBe(265.5);
  });
});
