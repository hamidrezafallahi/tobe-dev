"use client";

import { socialLinks } from "@components/site/contact";
import { Icon, cx } from "@components/ui/kit";
import { useI18n } from "@lib/i18n/useI18n";

/** Round icon links to the institute's social pages; renders nothing until an address is configured. */
export default function SocialLinks({ className }: { className?: string }) {
  const { t } = useI18n();
  if (!socialLinks.length) return null;
  return (
    <div className={cx("social", className)}>
      {socialLinks.map((s) => (
        <a key={s.key} href={s.href} target="_blank" rel="noopener noreferrer" aria-label={t(`social.${s.key}`)} title={t(`social.${s.key}`)}>
          <Icon name={s.key} />
        </a>
      ))}
    </div>
  );
}
