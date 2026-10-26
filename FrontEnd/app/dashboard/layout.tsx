import { DashGate } from "@components/shell/DashShell";

export default function DashboardLayout({
  children,
}: Readonly<{
  children: React.ReactNode;
}>) {
  return <DashGate>{children}</DashGate>;
}
