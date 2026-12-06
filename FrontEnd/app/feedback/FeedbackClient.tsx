"use client";

import { useState, type FormEvent } from "react";

import { Field, Icon, cx } from "@components/ui/kit";
import { browserApiBaseUrl } from "@lib/api";
import { errorText, failureFromRtk, failureFromRtkError, type ApiFailure } from "@lib/errors";
import { useI18n } from "@lib/i18n/useI18n";

const MESSAGE_MIN = 3;
const MESSAGE_MAX = 2000;

/**
 * Sent with a plain fetch and no cookies, not through the shared API client: that one attaches the session, so the
 * API would see who is signed in and could write their user id in an error log.
 */
async function sendAnonymously(message: string, website: string): Promise<ApiFailure | null> {
  try {
    const res = await fetch(`${browserApiBaseUrl}/SiteFeedback`, {
      method: "POST",
      credentials: "omit",
      referrerPolicy: "no-referrer",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ message, website: website || null }),
    });
    const body = await res.json().catch(() => undefined);
    return res.ok ? failureFromRtk({ data: body }) : failureFromRtk({ error: { status: res.status, data: body } });
  } catch {
    return failureFromRtkError({ status: "FETCH_ERROR" });
  }
}

/** The whole form is one text box: no name, no contact details. Lands in /dashboard/feedback. */
export default function FeedbackClient() {
  const { t, num } = useI18n();
  const [message, setMessage] = useState("");
  /** Honeypot: hidden from people; bots tend to fill it. */
  const [website, setWebsite] = useState("");
  const [tooShort, setTooShort] = useState(false);
  const [serverError, setServerError] = useState("");
  const [sending, setSending] = useState(false);
  const [done, setDone] = useState(false);

  async function submit(e: FormEvent) {
    e.preventDefault();
    setServerError("");
    const text = message.trim();
    if (text.length < MESSAGE_MIN) {
      setTooShort(true);
      document.getElementById("fb-message")?.focus();
      return;
    }
    setSending(true);
    const failure = await sendAnonymously(text, website);
    setSending(false);
    if (failure) {
      setServerError(errorText(failure));
      return;
    }
    setMessage("");
    setDone(true);
  }

  if (done) {
    return (
      <div className="card raise flex flex-col gap-6" style={{ alignItems: "center", textAlign: "center", paddingBlock: 36 }} role="status">
        <span className="ico l ok" style={{ width: 72, height: 72, borderRadius: "50%" }}>
          <Icon name="check" size="xl" />
        </span>
        <h2 className="h1">{t("feedbackPage.doneH")}</h2>
        <p className="lead" style={{ textAlign: "center" }}>
          {t("feedbackPage.doneText")}
        </p>
        <button type="button" className="btn sec" onClick={() => setDone(false)}>
          {t("feedbackPage.another")}
        </button>
      </div>
    );
  }

  return (
    <form className="card raise flex flex-col gap-6" onSubmit={(e) => void submit(e)} noValidate>
      <Field
        label={t("feedbackPage.message")}
        htmlFor="fb-message"
        error={tooShort ? t("feedbackPage.errShort", { min: num(MESSAGE_MIN) }) : undefined}
        hint={t("feedbackPage.count", { count: message.length, max: MESSAGE_MAX })}
      >
        <textarea
          id="fb-message"
          className={cx("inp", tooShort && "err")}
          rows={8}
          maxLength={MESSAGE_MAX}
          autoComplete="off"
          placeholder={t("feedbackPage.placeholder")}
          value={message}
          aria-invalid={tooShort}
          onChange={(e) => {
            setMessage(e.target.value);
            if (tooShort) setTooShort(false);
          }}
        />
      </Field>
      <div aria-hidden="true" style={{ position: "absolute", width: 1, height: 1, overflow: "hidden", clip: "rect(0 0 0 0)" }}>
        <label htmlFor="fb-website">Website</label>
        <input id="fb-website" type="text" tabIndex={-1} autoComplete="off" value={website} onChange={(e) => setWebsite(e.target.value)} />
      </div>
      <div className="note">
        <Icon name="shield" />
        <span className="sm">{t("feedbackPage.privacy")}</span>
      </div>
      {serverError ? (
        <div className="note bad" role="alert">
          <Icon name="alert" />
          <span className="sm">{serverError}</span>
        </div>
      ) : null}
      <button type="submit" className="btn pri lg m-block" style={{ alignSelf: "flex-end" }} disabled={sending}>
        {sending ? t("common.sending") : t("feedbackPage.send")}
      </button>
    </form>
  );
}
