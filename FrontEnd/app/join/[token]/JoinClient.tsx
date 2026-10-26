"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useEffect, useRef, useState } from "react";

import { Icon } from "@components/ui/kit";
import { useAction } from "@lib/useApi";
import { useAppSelector } from "@store/index";
import { useAuthReady } from "@store/provider";

/** Public class link: sign in if needed, get a pass for the session, then go to the normal pre-join screen. */
export default function JoinClient({ token }: { token: string }) {
  const router = useRouter();
  const ready = useAuthReady();
  const signedIn = useAppSelector((s) => s.auth.isAuthenticated);
  const { run } = useAction();
  const [error, setError] = useState<string | null>(null);
  const started = useRef(false);

  useEffect(() => {
    if (!ready || started.current) return;
    if (!signedIn) {
      router.replace(`/login?next=${encodeURIComponent(`/join/${token}`)}`);
      return;
    }
    started.current = true;
    void (async () => {
      const r = await run<{ sessionId: number }>(`LiveSessions/public/${encodeURIComponent(token)}/join`, "POST", {}, undefined, { silent: true });
      if (r.ok && r.data?.sessionId) router.replace(`/classroom/${r.data.sessionId}`);
      else
        setError(
          r.status === 404
            ? "این لینک کلاس دیگر فعال نیست؛ ممکن است استاد آن را غیرفعال کرده یا کلاس تمام شده باشد."
            : r.status === 403
              ? "با این حساب نمی‌توانید وارد کلاس زنده شوید."
              : r.error || "ورود به کلاس ممکن نشد. دوباره تلاش کنید."
        );
    })();
  }, [ready, signedIn, token, router, run]);

  return (
    <main style={{ minHeight: "100dvh", display: "grid", placeItems: "center", background: "var(--paper)", padding: 20 }}>
      <div className="card col gap-m" style={{ maxWidth: 480, width: "100%", alignItems: "center", textAlign: "center", padding: "36px 28px" }}>
        <span className={error ? "ico l warn" : "ico l"} style={{ width: 64, height: 64, borderRadius: "50%" }}>
          <Icon name={error ? "alert" : "video"} size="l" />
        </span>
        <h1 className="h2">{error ? "ورود به کلاس ممکن نشد" : "در حال ورود به کلاس…"}</h1>
        <p className="mut">{error ?? "چند لحظه صبر کنید؛ به صفحهٔ آماده‌سازی کلاس می‌روید."}</p>
        {error ? (
          <Link className="btn pri block" href="/dashboard">
            بازگشت به داشبورد
          </Link>
        ) : null}
      </div>
    </main>
  );
}
