import { Routes } from '@angular/router';

export const routes: Routes = [
  {
    path: '',
    title: 'Explore & Book · BookingHub',
    loadComponent: () =>
      import('./features/search/search-page').then((m) => m.SearchPage),
  },
  {
    path: 'bookings',
    title: 'My Booking · BookingHub',
    loadComponent: () =>
      import('./features/bookings/booking-page').then((m) => m.BookingPage),
  },
  {
    path: 'bookings/:id',
    title: 'Booking Details · BookingHub',
    loadComponent: () =>
      import('./features/bookings/booking-page').then((m) => m.BookingPage),
  },
  {
    path: 'admin',
    title: 'Admin Studio · BookingHub',
    loadComponent: () =>
      import('./features/admin/admin-page').then((m) => m.AdminPage),
  },
  {
    path: '**',
    redirectTo: '',
  },
];
