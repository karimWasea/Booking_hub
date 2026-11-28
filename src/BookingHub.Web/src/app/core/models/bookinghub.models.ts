export interface HotelResponse {
  id: string;
  name: string;
  city: string;
  address: string;
  stars: number;
  description: string | null;
}

export interface HotelMutationRequest {
  name: string;
  city: string;
  address: string;
  stars: number;
  description: string | null;
}

export type CreateHotelRequest = HotelMutationRequest;
export type UpdateHotelRequest = HotelMutationRequest;

export interface RoomTypeResponse {
  id: string;
  hotelId: string;
  name: string;
  capacity: number;
  pricePerNight: number;
  count: number;
  currency?: string;
}

export interface CreateRoomTypeRequest {
  name: string;
  capacity: number;
  pricePerNight: number;
  count: number;
}

export interface ChangeRoomTypePriceRequest {
  pricePerNight: number;
}

export interface SearchHotelsQuery {
  city?: string;
  checkIn?: string;
  checkOut?: string;
  guests?: number;
  page?: number;
  pageSize?: number;
}

export interface AvailableRoomTypeResponse {
  id: string;
  name: string;
  capacity: number;
  pricePerNight: number;
  availableCount: number;
  totalPrice: number | null;
  currency?: string;
}

export interface HotelSearchItemResponse {
  id: string;
  name: string;
  city: string;
  address: string;
  stars: number;
  description: string | null;
  roomTypes: AvailableRoomTypeResponse[];
}

export interface PagedResponse<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
}

export type BookingStatus = 'Pending' | 'Confirmed' | 'Cancelled' | 'Completed';

export interface CreateBookingRequest {
  roomTypeId: string;
  guestName: string;
  guestEmail: string;
  checkIn: string;
  checkOut: string;
  guests: number;
}

export interface BookingResponse {
  id: string;
  hotelId: string;
  hotelName: string;
  roomTypeId: string;
  roomTypeName: string;
  guestName: string;
  guestEmail: string;
  checkIn: string;
  checkOut: string;
  nights: number;
  guests: number;
  totalPrice: number;
  currency?: string;
  cancellationFee?: number | null;
  status: BookingStatus;
  createdAtUtc: string;
  confirmedAtUtc?: string | null;
  cancelledAtUtc: string | null;
  completedAtUtc?: string | null;
}

export interface ProblemDetails {
  type?: string;
  title?: string;
  status?: number;
  detail?: string;
  instance?: string;
  traceId?: string;
  errors?: Record<string, string[]>;
}

export interface ParsedApiError {
  status: number;
  title: string;
  detail: string;
  traceId?: string;
  fieldErrors: Record<string, string[]>;
  messages: string[];
}
