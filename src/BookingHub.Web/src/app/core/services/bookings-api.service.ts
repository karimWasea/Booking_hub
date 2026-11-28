import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { BookingResponse, CreateBookingRequest } from '../models/bookinghub.models';

@Injectable({ providedIn: 'root' })
export class BookingsApiService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = '/api/bookings';

  getById(id: string): Observable<BookingResponse> {
    return this.http.get<BookingResponse>(`${this.baseUrl}/${encodeURIComponent(id)}`);
  }

  create(request: CreateBookingRequest): Observable<BookingResponse> {
    return this.http.post<BookingResponse>(this.baseUrl, request);
  }

  cancel(id: string): Observable<BookingResponse> {
    return this.http.post<BookingResponse>(`${this.baseUrl}/${encodeURIComponent(id)}/cancel`, {});
  }

  complete(id: string): Observable<BookingResponse> {
    return this.http.post<BookingResponse>(
      `${this.baseUrl}/${encodeURIComponent(id)}/complete`,
      {},
    );
  }
}
