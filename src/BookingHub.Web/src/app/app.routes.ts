import { Routes } from '@angular/router';
import { adminGuard } from './core/guards/admin.guard';

export const routes: Routes = [
  {
    path: '',
    title: 'Explore & Book · BookingHub',
    loadComponent: () =>
      import('./features/search/search-page').then((m) => m.SearchPage),
  },
  {
    path: 'login',
    title: 'Sign In · BookingHub',
    loadComponent: () =>
      import('./features/login/login-page').then((m) => m.LoginPage),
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
    canActivate: [adminGuard],
    loadComponent: () =>
      import('./features/admin/admin-page').then((m) => m.AdminPage),
  },
  {
    path: '**',
    redirectTo: '',
  },
];
