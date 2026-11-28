import { HttpErrorResponse } from '@angular/common/http';
import { ParsedApiError, ProblemDetails } from '../models/bookinghub.models';

function toCamelKey(key: string): string {
  if (!key) {
    return key;
  }
  return key.charAt(0).toLowerCase() + key.slice(1);
}

function isRecord(value: unknown): value is Record<string, unknown> {
  return typeof value === 'object' && value !== null && !Array.isArray(value);
}

function asString(value: unknown): string | undefined {
  return typeof value === 'string' && value.trim().length > 0 ? value : undefined;
}

export function parseApiError(error: unknown, fallbackTitle = 'Request failed'): ParsedApiError {
  if (!(error instanceof HttpErrorResponse)) {
    return {
      status: 0,
      title: fallbackTitle,
      detail: error instanceof Error ? error.message : 'An unexpected error occurred.',
      fieldErrors: {},
      messages: [error instanceof Error ? error.message : 'An unexpected error occurred.'],
    };
  }

  if (error.status === 0) {
    const detail =
      'Unable to reach BookingHub API. Confirm the backend server is running (port 5241 locally or 8081 with Docker Compose).';
    return {
      status: 0,
      title: 'Connection unavailable',
      detail,
      fieldErrors: {},
      messages: [detail],
    };
  }

  const body = error.error;
  const fieldErrors: Record<string, string[]> = {};
  const messages: string[] = [];

  if (isRecord(body)) {
    const problem = body as ProblemDetails;
    const rawErrors = problem['errors'];

    if (isRecord(rawErrors)) {
      for (const [rawKey, rawValue] of Object.entries(rawErrors)) {
        if (!Array.isArray(rawValue)) {
          continue;
        }
        const stringMessages = rawValue.filter(
          (item): item is string => typeof item === 'string' && item.trim().length > 0,
        );
        if (stringMessages.length > 0) {
          const normalizedKey = toCamelKey(rawKey);
          fieldErrors[normalizedKey] = stringMessages;
          for (const msg of stringMessages) {
            if (!messages.includes(msg)) {
              messages.push(msg);
            }
          }
        }
      }
    }

    const title = asString(problem['title']) ?? defaultTitleForStatus(error.status, fallbackTitle);
    const detail =
      asString(problem['detail']) ??
      (messages.length > 0 ? messages[0] : defaultDetailForStatus(error.status, error.message));
    const traceId = asString(problem['traceId']);

    if (messages.length === 0 && detail) {
      messages.push(detail);
    }

    return {
      status: error.status,
      title,
      detail,
      traceId,
      fieldErrors,
      messages,
    };
  }

  const textBody = typeof body === 'string' && body.trim().length > 0 ? body.trim() : undefined;
  const title = defaultTitleForStatus(error.status, fallbackTitle);
  const detail = textBody ?? defaultDetailForStatus(error.status, error.message);

  return {
    status: error.status,
    title,
    detail,
    fieldErrors,
    messages: [detail],
  };
}

function defaultTitleForStatus(status: number, fallback: string): string {
  switch (status) {
    case 400:
      return 'Please check your input';
    case 404:
      return 'Not found';
    case 409:
      return 'Conflict';
    case 500:
      return 'Server error';
    default:
      return fallback;
  }
}

function defaultDetailForStatus(status: number, fallbackMessage: string): string {
  switch (status) {
    case 404:
      return 'The requested resource could not be found.';
    case 409:
      return 'A concurrency or state conflict occurred. Please refresh and try again.';
    case 500:
      return 'An internal server error occurred. Please try again shortly.';
    default:
      return fallbackMessage || 'The server rejected this request.';
  }
}
