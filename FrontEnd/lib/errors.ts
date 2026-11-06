import { readStoredLocale, type Locale } from "@lib/i18n/locale";
import { lookupMessage, messages, translate, type MessageVars } from "@lib/i18n/messages";

/*
 * The one path every failed call goes through. Each client turns its failure into an ApiFailure, and errorText()
 * turns that into a sentence in the visitor's language. An ApiFailure keeps no server text on purpose: the API's
 * `error` field is for developers, so nothing here can show raw or untranslated text. See docs/error-handling.md.
 */

type Values = Record<string, string | number>;

export type FieldProblem = { field: string; rule: string; args?: Values | null };

export type ApiFailure = {
  /** "server" means the API or a proxy answered; the others mean no usable answer arrived. */
  kind: "server" | "network" | "timeout" | "aborted";
  status?: number;
  /** Key in lib/i18n/dict/errors.ts. */
  code?: string;
  args?: Values | null;
  fieldErrors?: FieldProblem[] | null;
  traceId?: string | null;
};

type Envelope = {
  code?: string | null;
  args?: Values | null;
  fieldErrors?: FieldProblem[] | null;
  traceId?: string | null;
  statusCode?: number;
};

export const NETWORK_FAILURE: ApiFailure = { kind: "network" };
export const ABORTED_FAILURE: ApiFailure = { kind: "aborted" };

/** The envelope of a failed answer; any other body (an nginx page, say) is told apart by its status alone. */
export function failureOf(status: number | undefined, body?: unknown): ApiFailure {
  const envelope = body && typeof body === "object" ? (body as Envelope) : {};
  return {
    kind: "server",
    status: status ?? envelope.statusCode,
    code: envelope.code ?? undefined,
    args: envelope.args,
    fieldErrors: envelope.fieldErrors,
    traceId: envelope.traceId,
  };
}

/** A fetch Response that was not ok, or an ok one whose envelope says it failed. */
export async function failureFromResponse(res: Response): Promise<ApiFailure> {
  return failureOf(res.status, await res.clone().json().catch(() => null));
}

/** An RTK Query error object, as thrown by unwrap() or found on a query result. */
export function failureFromRtkError(error: unknown): ApiFailure {
  const e = (error ?? {}) as { status?: number | string; originalStatus?: number; data?: unknown };
  if (e.status === "TIMEOUT_ERROR") return { kind: "timeout" };
  // An answer that is not JSON: the status of the page a proxy sent instead.
  if (e.status === "PARSING_ERROR") return failureOf(e.originalStatus);
  return typeof e.status === "number" ? failureOf(e.status, e.data) : NETWORK_FAILURE;
}

/** The failure in an RTK Query mutation or query result; null when it succeeded. */
export function failureFromRtk(result: { data?: { isSuccess?: boolean } | null; error?: unknown }): ApiFailure | null {
  if (result.error) return failureFromRtkError(result.error);
  return result.data && !result.data.isSuccess ? failureOf(undefined, result.data) : null;
}

/**
 * What a rejected SignalR invoke means. The hub sends the API's envelope as JSON after "HubException: "; a client
 * that is cut off rejects with its own text, which never reaches the user.
 */
export function failureFromHub(error: unknown): ApiFailure {
  const message = error instanceof Error ? error.message : String(error ?? "");
  const start = message.indexOf("HubException: ");
  if (start < 0) return NETWORK_FAILURE;
  try {
    const envelope = JSON.parse(message.slice(start + "HubException: ".length)) as Envelope;
    return failureOf(envelope.statusCode, envelope);
  } catch {
    return failureOf(500);
  }
}

/** The dictionary key for a failure that has no code of its own, or one this build does not know. */
function keyForStatus(status: number | undefined): string {
  switch (status) {
    case 400:
    case 422:
      return "bad_request";
    case 401:
      return "unauthorized";
    case 403:
      return "forbidden";
    case 404:
      return "not_found";
    case 408:
      return "request_timeout";
    case 409:
      return "conflict";
    case 413:
      return "payload_too_large";
    case 415:
      return "unsupported_media_type";
    case 429:
      return "too_many_requests";
    case 502:
    case 503:
    case 504:
      return "service_unavailable";
    default:
      return "unexpected";
  }
}

function hasKey(locale: Locale, code: string | undefined): code is string {
  return Boolean(code) && lookupMessage(messages[locale], `errors.${code}`) !== undefined;
}

function fieldSentence(problem: FieldProblem, locale: Locale): string {
  const label = lookupMessage(messages[locale], `errors.fields.${problem.field}`) ?? translate(locale, "errors.client.field");
  const rule = lookupMessage(messages[locale], `errors.rules.${problem.rule}`) ? problem.rule : "invalid";
  return translate(locale, `errors.rules.${rule}`, { ...(problem.args ?? {}), field: label });
}

function sentence(failure: ApiFailure, locale: Locale): string {
  if (failure.kind !== "server") return translate(locale, `errors.client.${failure.kind}`);
  if (failure.fieldErrors?.length) return fieldSentence(failure.fieldErrors[0], locale);
  const key = hasKey(locale, failure.code) ? failure.code : keyForStatus(failure.status);
  return translate(locale, `errors.${key}`, (failure.args ?? undefined) as MessageVars | undefined);
}

/** A failure the person cannot fix, whose reference lets support find it in the log. */
export function isUnexpected(failure: ApiFailure): boolean {
  return failure.kind === "server" && (failure.status === undefined || failure.status >= 500);
}

/** The sentence to show for a failure, with its reference when the failure was unexpected. */
export function errorText(failure: ApiFailure, locale: Locale = readStoredLocale()): string {
  const text = sentence(failure, locale);
  return failure.traceId && isUnexpected(failure)
    ? `${text} ${translate(locale, "errors.client.tracePrefix", { id: failure.traceId })}`
    : text;
}

/** For codes stored on a record (a failed SMS, a failed backup); `fallback` covers values from before there were codes. */
export function codeText(code: string | null | undefined, fallback: string, locale: Locale = readStoredLocale()): string {
  return translate(locale, hasKey(locale, code ?? undefined) ? `errors.${code}` : fallback);
}
