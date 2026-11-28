import { HttpErrorResponse } from '@angular/common/http';
import { parseApiError } from './api-error';

describe('parseApiError', () => {
  it('parses RFC 7807 ValidationProblemDetails and camel-cases field keys', () => {
    const httpError = new HttpErrorResponse({
      status: 400,
      statusText: 'Bad Request',
      error: {
        title: 'One or more validation errors occurred.',
        status: 400,
        traceId: 'trace-123',
        errors: {
          GuestEmail: ['Enter a valid email address.'],
          CheckOut: ['Check-out date must be after check-in date.'],
        },
      },
    });

    const parsed = parseApiError(httpError);

    expect(parsed.status).toBe(400);
    expect(parsed.title).toBe('One or more validation errors occurred.');
    expect(parsed.traceId).toBe('trace-123');
    expect(parsed.fieldErrors['guestEmail']).toEqual(['Enter a valid email address.']);
    expect(parsed.fieldErrors['checkOut']).toEqual(['Check-out date must be after check-in date.']);
    expect(parsed.messages).toHaveLength(2);
  });

  it('parses RFC 7807 409 Conflict ProblemDetails', () => {
    const httpError = new HttpErrorResponse({
      status: 409,
      statusText: 'Conflict',
      error: {
        title: 'No rooms available',
        detail: "No 'Suite' rooms are available from 2027-01-10 to 2027-01-13.",
        status: 409,
        traceId: 'abc-999',
      },
    });

    const parsed = parseApiError(httpError);

    expect(parsed.status).toBe(409);
    expect(parsed.title).toBe('No rooms available');
    expect(parsed.detail).toContain("No 'Suite' rooms");
    expect(parsed.traceId).toBe('abc-999');
  });

  it('handles unreachable backend status 0', () => {
    const httpError = new HttpErrorResponse({
      status: 0,
      statusText: 'Unknown Error',
    });

    const parsed = parseApiError(httpError);

    expect(parsed.status).toBe(0);
    expect(parsed.title).toBe('Connection unavailable');
    expect(parsed.detail).toContain('5241');
  });
});
