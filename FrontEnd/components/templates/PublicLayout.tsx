"use client";

import NavBar from "@components/molecules/NavBar";
import { siteName } from "@lib/api";
import { useI18n } from "@lib/i18n/useI18n";

export default function PublicLayout({
  children,
}: {
  children: React.ReactNode;
}) {
  const { t } = useI18n();
  return (
    <div className="min-h-screen bg-[var(--color-surface)] text-[var(--color-ink)]">
      <NavBar />
      <main>{children}</main>
      <footer className="mt-16 border-t border-[var(--color-border)] py-8 text-center text-sm text-[var(--color-ink-muted)]">
        {siteName} · {t("footer.tagline")}
      </footer>
    </div>
  );
}
