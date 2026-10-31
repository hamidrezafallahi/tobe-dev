"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { FormEvent, useEffect, useRef, useState } from "react";

import { Field, Icon } from "@components/ui/kit";
import { useAction } from "@lib/useApi";
import { clearSession, setSession } from "@store/authSlice";
import { useAppDispatch, useAppSelector } from "@store/index";
import { useAuthReady } from "@store/provider";

const NAME_MAX = 60;

const LINK_GONE = "این لینک کلاس دیگر فعال نیست؛ ممکن است استاد آن را غیرفعال کرده یا کلاس تمام شده باشد.";

/**
 * Public class link. Signed in: get a pass for the session and go to the normal pre-join screen.
 * Not signed in: enter as a guest with just a name, or sign in first.
 */
export default function JoinClient({ token }: { token: string }) {
  const router = useRouter();
  const dispatch = useAppDispatch();
  const ready = useAuthReady();
  const signedIn = useAppSelector((s) => s.auth.isAuthenticated);
  const isGuest = useAppSelector((s) => s.auth.role === "Guest");
  const { run } = useAction();
  const [error, setError] = useState<string | null>(null);
  const [asGuest, setAsGuest] = useState(false);
  const [name, setName] = useState("");
  const [busy, setBusy] = useState(false);
  const started = useRef(false);

  useEffect(() => {
    if (!ready || started.current) return;
    if (!signedIn) {
      setAsGuest(true);
      return;
    }
    started.current = true;
    void (async () => {
      const r = await run<{ sessionId: number }>(`LiveSessions/public/${encodeURIComponent(token)}/join`, "POST", {}, undefined, { silent: true });
      if (r.ok && r.data?.sessionId) router.replace(`/classroom/${r.data.sessionId}`);
      else if (r.status === 401) {
        // The saved session had already ended: offer guest entry or sign-in like any visitor.
        dispatch(clearSession());
        setAsGuest(true);
      } else
        setError(
          r.status === 404
            ? LINK_GONE
            : r.status === 403
              ? "با این حساب نمی‌توانید وارد کلاس زنده شوید."
              : r.error || "ورود به کلاس ممکن نشد. دوباره تلاش کنید."
        );
    })();
  }, [ready, signedIn, token, router, run, dispatch]);

  async function joinAsGuest(e: FormEvent) {
    e.preventDefault();
    const fullName = name.trim();
    if (!fullName) return;
    setBusy(true);
    setError(null);
    try {
      const res = await fetch("/auth/guest-join", {
        method: "POST",
        credentials: "include",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ token, fullName }),
      });
      const data = (await res.json().catch(() => ({}))) as {
        isSuccess?: boolean;
        data?: { sessionId?: number; userId?: string; fullName?: string };
      };
      if (!res.ok || !data.isSuccess || !data.data?.sessionId) {
        setError(
          res.status === 404
            ? LINK_GONE
            : res.status === 403
              ? "ورود به این کلاس فعلاً قفل است؛ از استاد بخواهید قفل را باز کند و دوباره تلاش کنید."
              : res.status === 429
                ? "تعداد تلاش‌ها زیاد است؛ یک دقیقه بعد دوباره تلاش کنید."
                : "ورود به کلاس ممکن نشد. دوباره تلاش کنید."
        );
        return;
      }
      dispatch(
        setSession({
          role: "Guest",
          user: { id: String(data.data.userId ?? ""), fullName: data.data.fullName || fullName, email: "", role: "Guest" },
        })
      );
      router.replace(`/classroom/${data.data.sessionId}`);
    } catch {
      setError("ارتباط با سرور برقرار نشد. اتصال اینترنت را بررسی کنید.");
    } finally {
      setBusy(false);
    }
  }

  const loginHref = `/login?next=${encodeURIComponent(`/join/${token}`)}`;
  // A guest's own error still leaves the form, so they can try again once the teacher unlocks the room.
  const showForm = asGuest;
  const title = showForm ? "ورود به کلاس زنده" : error ? "ورود به کلاس ممکن نشد" : "در حال ورود به کلاس…";

  return (
    <main style={{ minHeight: "100dvh", display: "grid", placeItems: "center", background: "var(--paper)", padding: 20 }}>
      <div className="card col gap-m" style={{ maxWidth: 480, width: "100%", alignItems: "center", textAlign: "center", padding: "36px 28px" }}>
        <span className={error && !showForm ? "ico l warn" : "ico l"} style={{ width: 64, height: 64, borderRadius: "50%" }}>
          <Icon name={error && !showForm ? "alert" : "video"} size="l" />
        </span>
        <h1 className="h2">{title}</h1>
        {showForm ? (
          <>
            <p className="mut">برای ورود فقط نامتان را بنویسید؛ استاد و هم‌کلاسی‌ها این نام را می‌بینند.</p>
            {error ? (
              <div className="note bad" role="alert" style={{ width: "100%", textAlign: "start" }}>
                <Icon name="alert" />
                <span className="sm">{error}</span>
              </div>
            ) : null}
            <form className="col gap-m" style={{ width: "100%", textAlign: "start" }} onSubmit={(e) => void joinAsGuest(e)}>
              <Field label="نام شما" htmlFor="guest-name">
                <input
                  id="guest-name"
                  className="inp"
                  name="name"
                  autoComplete="name"
                  placeholder="مثلاً سارا محمدی"
                  maxLength={NAME_MAX}
                  value={name}
                  onChange={(e) => setName(e.target.value)}
                  required
                  autoFocus
                />
              </Field>
              <button type="submit" className="btn pri block" disabled={busy || !name.trim()}>
                <Icon name="video" size="s" />
                {busy ? "در حال ورود…" : "ورود به‌عنوان مهمان"}
              </button>
            </form>
            <p className="sm mut">
              حساب کاربری دارید؟{" "}
              <Link className="lnk" href={loginHref}>
                وارد شوید
              </Link>
            </p>
          </>
        ) : (
          <>
            <p className="mut">{error ?? "چند لحظه صبر کنید؛ به صفحهٔ آماده‌سازی کلاس می‌روید."}</p>
            {error ? (
              <Link className="btn pri block" href={isGuest ? "/" : "/dashboard"}>
                {isGuest ? "بازگشت به سایت" : "بازگشت به داشبورد"}
              </Link>
            ) : null}
          </>
        )}
      </div>
    </main>
  );
}
