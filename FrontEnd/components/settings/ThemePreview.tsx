import { Icon } from "@components/ui/kit";
import { previewVars } from "@lib/theme";
import type { ThemeColorKey, ThemePalette } from "@models/siteContent";

function Card({ level, title, when, seats, tone }: { level: string; title: string; when: string; seats: string; tone: "ok" | "wa" }) {
  return (
    <div className="tp-card" data-c="surfaceColor borderColor">
      <span className="row between">
        <span className="tp-lv" data-c="infoColor">
          {level}
        </span>
        <span className={`tp-pill ${tone}`} data-c={tone === "ok" ? "successColor" : "warningColor"}>
          {seats}
        </span>
      </span>
      <b data-c="secondaryColor">{title}</b>
      <span className="tp-mut" data-c="textMutedColor">
        {when}
      </span>
      <span className="tp-bar" data-c="surfaceMutedColor">
        <i data-c="primaryColor" />
      </span>
      <span className="tp-link" data-c="primaryColor">
        جزئیات دوره
        <Icon name="arrowL" size="s" />
      </span>
    </div>
  );
}

/**
 * A miniature of the public site painted with `palette` (scoped CSS variables, so the panel around it never
 * changes). Elements carry data-c with the colours they use; `focus` outlines the uses of one colour.
 */
export default function ThemePreview({
  palette,
  mobile = false,
  thumb = false,
  focus,
}: {
  palette: ThemePalette;
  mobile?: boolean;
  thumb?: boolean;
  focus?: ThemeColorKey | null;
}) {
  return (
    <div className={`tpv${mobile ? " m" : ""}${thumb ? " thumb" : ""}`} style={previewVars(palette)} data-focus={focus ?? undefined} aria-hidden="true">
      <div className="tp-top" data-c="surfaceColor borderColor">
        <span className="tp-logo">
          <i data-c="secondaryColor highlightColor">t</i>
          <b data-c="secondaryColor">tobe</b>
        </span>
        <span className="tp-nav" data-c="textColor">
          <span>دوره‌ها</span>
          <span>اساتید</span>
          <span>برنامهٔ کلاس‌ها</span>
        </span>
        <span className="tp-btn" data-c="primaryColor">
          تعیین سطح رایگان
        </span>
        {mobile ? (
          <span className="tp-menu" data-c="textColor">
            <Icon name="menu" size="s" />
          </span>
        ) : null}
      </div>
      <div className="tp-hero" data-c="surfaceColor">
        <span className="tp-eye" data-c="primaryColor">
          کلاس زندهٔ آنلاین
        </span>
        <b className="tp-h" data-c="secondaryColor">
          زبان را در گروه‌های کوچک یاد بگیرید
        </b>
        <span className="tp-lead" data-c="textMutedColor">
          کلاس‌های حداکثر ۱۰ نفره، با تعیین سطح رایگان
        </span>
        <span className="row gap-xs">
          <span className="tp-btn" data-c="primaryColor">
            درخواست تعیین سطح
          </span>
          <span className="tp-btn o" data-c="secondaryColor borderColor">
            دوره‌ها
          </span>
        </span>
      </div>
      <div className="tp-body" data-c="neutralColor">
        <Card level="B1" title="انگلیسی عمومی ۳" when="شنبه و دوشنبه · ۱۸:۰۰" seats="۲ جای خالی" tone="ok" />
        {mobile ? null : <Card level="A2" title="انگلیسی عمومی ۲" when="یکشنبه و سه‌شنبه · ۱۰:۰۰" seats="۱ جای خالی" tone="wa" />}
        <div className="tp-note" data-c="infoColor">
          <Icon name="info" size="s" />
          ثبت‌نام ترم زمستان آغاز شد
        </div>
        <div className="tp-alerts">
          <span className="tp-pill ok" data-c="successColor">
            پرداخت شد
          </span>
          <span className="tp-pill er" data-c="errorColor">
            معوق
          </span>
          <span className="tp-pill wa" data-c="warningColor">
            در انتظار
          </span>
          <span className="tp-pill in" data-c="infoColor">
            اطلاع
          </span>
        </div>
      </div>
      <div className="tp-foot" data-c="secondaryColor">
        <span className="tp-dot" data-c="highlightColor" />
        tobe · کالج زبان
        <span className="ms-auto">© ۱۴۰۵</span>
      </div>
    </div>
  );
}
