"use client";

import { usePathname } from "next/navigation";
import { useEffect, useState } from "react";

import Icon from "@components/ui/Icon";
import { useI18n } from "@lib/i18n/useI18n";

const SCROLL_THRESHOLD_PX = 100;

function dashboardScrollArea() {
  return document.querySelector<HTMLElement>("[data-dashboard-scroll]");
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
      setVisible(mobile.matches && scrollTop >= SCROLL_THRESHOLD_PX);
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
      className="fixed end-4 bottom-[calc(16px+env(safe-area-inset-bottom))] z-35 grid size-11 cursor-pointer place-items-center rounded-full bg-(--teal) text-white shadow-(--sh) hover:bg-(--teal-7) [body:has([data-mobile-cta])_&]:bottom-[calc(84px+env(safe-area-inset-bottom))] [body:has([data-dashboard-dock])_&]:bottom-[calc(84px+env(safe-area-inset-bottom))]"
      aria-label={t("common.backToTop")}
      onClick={scrollToTop}
    >
      <Icon name="chevU" />
    </button>
  );
}
