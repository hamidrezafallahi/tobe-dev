import NavBar from "@components/molecules/NavBar";

export default function PublicLayout({
  children,
}: {
  children: React.ReactNode;
}) {
  return (
    <div className="min-h-screen bg-[var(--color-surface)] text-[var(--color-ink)]">
      <NavBar />
      <main>{children}</main>
      <footer className="mt-16 border-t border-[var(--color-border)] py-8 text-center text-sm text-[var(--color-ink-muted)]">
        مؤسسه زبان · سامانه آموزش آنلاین
      </footer>
    </div>
  );
}
