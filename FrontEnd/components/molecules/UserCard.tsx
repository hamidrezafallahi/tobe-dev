import Avatar from "@components/atoms/Avatar";
import Badge from "@components/atoms/Badge";
import type { AuthUser } from "@models/index";

export default function UserCard({
  user,
  actions,
}: {
  user: AuthUser;
  actions?: React.ReactNode;
}) {
  return (
    <div className="flex items-center justify-between gap-3 rounded-xl border border-[var(--color-border)] bg-white p-4">
      <div className="flex items-center gap-3">
        <Avatar name={user.fullName} />
        <div>
          <p className="font-medium text-[var(--color-ink)]">{user.fullName}</p>
          <p className="text-sm text-[var(--color-ink-muted)]">{user.email}</p>
        </div>
      </div>
      <div className="flex items-center gap-2">
        <Badge tone="navy">{user.role}</Badge>
        {actions}
      </div>
    </div>
  );
}
