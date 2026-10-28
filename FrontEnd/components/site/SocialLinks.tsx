import { socialLinks } from "@components/site/contact";
import { Icon, cx } from "@components/ui/kit";

/** Round icon links to the institute's social pages; renders nothing until an address is configured. */
export default function SocialLinks({ className }: { className?: string }) {
  if (!socialLinks.length) return null;
  return (
    <div className={cx("social", className)}>
      {socialLinks.map((s) => (
        <a key={s.key} href={s.href} target="_blank" rel="noopener noreferrer" aria-label={s.label} title={s.label}>
          <Icon name={s.key} />
        </a>
      ))}
    </div>
  );
}
