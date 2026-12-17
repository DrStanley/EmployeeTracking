import { HttpErrorResponse } from '@angular/common/http';

const DATABASE_MESSAGE =
  'Database unavailable. The service is running, but it cannot connect to the database.';
const API_UNAVAILABLE_MESSAGE =
  'API unavailable. The service is not responding.';

export function apiErrorMessage(error: unknown, fallback = 'Something went wrong.'): string {
  const status = error instanceof HttpErrorResponse ? error.status : 0;
  const body = error instanceof HttpErrorResponse ? error.error : error;
  const raw = rawText(body);

  if (isDatabaseFailure(body, raw)) return DATABASE_MESSAGE;

  const hosting = hostingMessage(raw);
  if (hosting) return hosting;

  if (isUnreachable(status) && !isProblem(body)) return API_UNAVAILABLE_MESSAGE;

  const parsed = parseBody(body);
  if (!parsed) return isUnreachable(status) ? API_UNAVAILABLE_MESSAGE : fallback;

  if (typeof parsed === 'string') {
    if (looksLikeMarkup(parsed)) return hostingMessage(parsed) ?? fallback;
    const clean = clamp(plainText(parsed));
    return clean || fallback;
  }

  const detail = text(parsed.detail) ?? text(parsed.Detail);
  if (detail && !looksLikeMarkup(detail)) return clamp(detail);

  const fieldErrors = messages(parsed.errors ?? parsed.Errors ?? parsed.extensions?.errors);
  if (fieldErrors) return clamp(fieldErrors);

  const title = text(parsed.title) ?? text(parsed.Title);
  if (title && !looksLikeMarkup(title)) return clamp(title);

  return isUnreachable(status) ? API_UNAVAILABLE_MESSAGE : fallback;
}

function isDatabaseFailure(body: unknown, raw: string): boolean {
  const parsed = parseBody(body);
  if (parsed && typeof parsed === 'object') {
    const code = text(parsed.code) ?? text(parsed.Code);
    if (code === 'database_unavailable') return true;
  }

  return /sqlexception|cannot open database|network-related or instance-specific|establishing a connection to sql|pre-login handshake|login failed for user|database unavailable|transient failure/i
    .test(raw);
}

function hostingMessage(raw: string): string | null {
  if (!raw) return null;
  const compact = raw.replace(/\s+/g, ' ');
  const azureCode = compact.match(/HTTP Error\s+(500\.\d{2})/i)?.[1]
    ?? (looksLikeMarkup(raw) ? compact.match(/\b(500\.(?:30|31|32|33|34|35|36|37))\b/)?.[1] : undefined);

  if (azureCode === '500.30' || /asp\.net core app failed to start|ancm failed to start/i.test(compact)) {
    return 'API failed to start (Azure 500.30). The app stopped during startup, before it could respond.';
  }
  if (azureCode) {
    return `API failed to start (Azure ${azureCode}). The server could not keep the app running.`;
  }
  if (looksLikeMarkup(raw)) {
    return 'API error. The server returned an error page instead of a normal response.';
  }
  return null;
}

function isUnreachable(status: number): boolean {
  return status === 0 || status === 502 || status === 503 || status === 504;
}

function isProblem(body: unknown): boolean {
  const parsed = parseBody(body);
  if (!parsed || typeof parsed !== 'object') return false;
  return !!(
    text(parsed.detail) || text(parsed.Detail)
    || text(parsed.title) || text(parsed.Title)
    || parsed.errors || parsed.Errors
  );
}

function rawText(body: unknown): string {
  if (typeof body === 'string') return body;
  if (!body || typeof body !== 'object') return '';
  const record = body as Record<string, unknown>;
  return [record['text'], record['code'], record['Code'], record['title'], record['Title'], record['detail'], record['Detail'], record['message']]
    .filter((part): part is string => typeof part === 'string')
    .join(' ');
}

function parseBody(body: unknown): any {
  if (typeof body !== 'string') return body;
  const trimmed = body.trim();
  if (!trimmed) return null;
  try {
    return JSON.parse(trimmed);
  } catch {
    return trimmed;
  }
}

function looksLikeMarkup(value: string): boolean {
  return /<!doctype|<html\b|<head\b|<body\b|<style\b/i.test(value);
}

function plainText(value: string): string {
  return value
    .replace(/<[^>]+>/g, ' ')
    .replace(/&nbsp;/gi, ' ')
    .replace(/&lt;/gi, '<')
    .replace(/&gt;/gi, '>')
    .replace(/&amp;/gi, '&')
    .replace(/\s+/g, ' ')
    .trim();
}

function text(value: unknown): string | null {
  return typeof value === 'string' && value.trim() ? value.trim() : null;
}

function clamp(value: string): string {
  const clean = value.trim().replace(/\s+/g, ' ');
  return clean.length > 220 ? `${clean.slice(0, 217)}…` : clean;
}

function messages(errors: unknown): string | null {
  if (!errors || typeof errors !== 'object') return null;
  const lines = Object.values(errors as Record<string, unknown>)
    .flatMap(value => Array.isArray(value) ? value : [value])
    .map(text)
    .filter((line): line is string => !!line);
  return lines.length ? lines.join(' ') : null;
}
