import { Injectable, signal } from '@angular/core';
import { BookingResponse, BookingStatus } from '../models/bookinghub.models';

export interface RecentBookingSummary {
  id: string;
  hotelName: string;
  roomTypeName: string;
  checkIn: string;
  checkOut: string;
  totalPrice: number;
  status: BookingStatus;
}

const STORAGE_KEY = 'bookinghub.recentBookings.v1';
const MAX_RECENT = 8;

@Injectable({ providedIn: 'root' })
export class BookingHistoryService {
  readonly recent = signal<RecentBookingSummary[]>(this.loadInitial());

  record(booking: BookingResponse): void {
    const summary: RecentBookingSummary = {
      id: booking.id,
      hotelName: booking.hotelName,
      roomTypeName: booking.roomTypeName,
      checkIn: booking.checkIn,
      checkOut: booking.checkOut,
      totalPrice: booking.totalPrice,
      status: booking.status,
    };

    const next = [summary, ...this.recent().filter((item) => item.id !== booking.id)].slice(
      0,
      MAX_RECENT,
    );

    this.recent.set(next);
    this.save(next);
  }

  remove(id: string): void {
    const next = this.recent().filter((item) => item.id !== id);
    this.recent.set(next);
    this.save(next);
  }

  private loadInitial(): RecentBookingSummary[] {
    try {
      if (typeof localStorage === 'undefined') {
        return [];
      }
      const raw = localStorage.getItem(STORAGE_KEY);
      if (!raw) {
        return [];
      }
      const parsed: unknown = JSON.parse(raw);
      return Array.isArray(parsed) ? (parsed as RecentBookingSummary[]) : [];
    } catch {
      return [];
    }
  }

  private save(items: RecentBookingSummary[]): void {
    try {
      if (typeof localStorage === 'undefined') {
        return;
      }
      localStorage.setItem(STORAGE_KEY, JSON.stringify(items));
    } catch {
      // Ignore storage quota / privacy mode failures.
    }
  }
}
