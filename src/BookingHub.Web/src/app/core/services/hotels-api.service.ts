import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import {
  ChangeRoomTypePriceRequest,
  CreateHotelRequest,
  CreateRoomTypeRequest,
  HotelResponse,
  HotelSearchItemResponse,
  PagedResponse,
  RoomTypeResponse,
  SearchHotelsQuery,
  UpdateHotelRequest,
} from '../models/bookinghub.models';

@Injectable({ providedIn: 'root' })
export class HotelsApiService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = '/api/hotels';

  getAll(): Observable<HotelResponse[]> {
    return this.http.get<HotelResponse[]>(this.baseUrl);
  }

  search(query: SearchHotelsQuery): Observable<PagedResponse<HotelSearchItemResponse>> {
    let params = new HttpParams();

    if (query.city && query.city.trim().length > 0) {
      params = params.set('city', query.city.trim());
    }
    if (query.checkIn) {
      params = params.set('checkIn', query.checkIn);
    }
    if (query.checkOut) {
      params = params.set('checkOut', query.checkOut);
    }
    if (query.guests !== undefined && query.guests !== null) {
      params = params.set('guests', String(query.guests));
    }
    if (query.page !== undefined && query.page !== null) {
      params = params.set('page', String(query.page));
    }
    if (query.pageSize !== undefined && query.pageSize !== null) {
      params = params.set('pageSize', String(query.pageSize));
    }

    return this.http.get<PagedResponse<HotelSearchItemResponse>>(`${this.baseUrl}/search`, {
      params,
    });
  }

  getById(id: string): Observable<HotelResponse> {
    return this.http.get<HotelResponse>(`${this.baseUrl}/${encodeURIComponent(id)}`);
  }

  create(request: CreateHotelRequest): Observable<HotelResponse> {
    return this.http.post<HotelResponse>(this.baseUrl, request);
  }

  update(id: string, request: UpdateHotelRequest): Observable<HotelResponse> {
    return this.http.put<HotelResponse>(`${this.baseUrl}/${encodeURIComponent(id)}`, request);
  }

  delete(id: string): Observable<void> {
    return this.http.delete<void>(`${this.baseUrl}/${encodeURIComponent(id)}`);
  }

  getRoomTypes(hotelId: string): Observable<RoomTypeResponse[]> {
    return this.http.get<RoomTypeResponse[]>(
      `${this.baseUrl}/${encodeURIComponent(hotelId)}/room-types`,
    );
  }

  createRoomType(hotelId: string, request: CreateRoomTypeRequest): Observable<RoomTypeResponse> {
    return this.http.post<RoomTypeResponse>(
      `${this.baseUrl}/${encodeURIComponent(hotelId)}/room-types`,
      request,
    );
  }

  changeRoomTypePrice(
    hotelId: string,
    roomTypeId: string,
    pricePerNight: number,
  ): Observable<RoomTypeResponse> {
    const request: ChangeRoomTypePriceRequest = { pricePerNight };
    return this.http.patch<RoomTypeResponse>(
      `${this.baseUrl}/${encodeURIComponent(hotelId)}/room-types/${encodeURIComponent(roomTypeId)}/price`,
      request,
    );
  }
}
