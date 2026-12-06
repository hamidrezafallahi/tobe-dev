"use client";

import { usePathname } from "next/navigation";
import { useEffect, useState } from "react";

import Icon from "@components/ui/Icon";
import { useI18n } from "@lib/i18n/useI18n";

function dashboardScrollArea() {
  return document.querySelector<HTMLElement>(".dash .dbody");
}

export default function ScrollToTop() {
  const { t } = useI18n();
  const pathname = usePathname();
  const [visible, setVisible] = useState(false);

  useEffect(() => {
    const mobile = window.matchMedia("(max-width: 639px)");
    function updateVisibility() {
      const dashboard = dashboardScrollArea();
      const scrollTop = dashboard?.scrollTop ?? window.scrollY;
      setVisible(mobile.matches && scrollTop > window.innerHeight);
    }

    function onScroll(event: Event) {
      if (event.target === document || event.target === dashboardScrollArea()) {
        updateVisibility();
      }
    }

    const frame = window.requestAnimationFrame(updateVisibility);
    document.addEventListener("scroll", onScroll, { capture: true, passive: true });
    window.addEventListener("resize", updateVisibility);
    return () => {
      window.cancelAnimationFrame(frame);
      document.removeEventListener("scroll", onScroll, true);
      window.removeEventListener("resize", updateVisibility);
    };
  }, [pathname]);

  function scrollToTop() {
    const behavior = window.matchMedia("(prefers-reduced-motion: reduce)").matches ? "instant" : "smooth";
    (dashboardScrollArea() ?? window).scrollTo({ top: 0, behavior });
  }

  if (!visible) return null;

  return (
    <button
      type="button"
      className="btn pri ic m-only scroll-to-top"
      aria-label={t("common.backToTop")}
      onClick={scrollToTop}
    >
      <Icon name="chevU" />
    </button>
  );
}
