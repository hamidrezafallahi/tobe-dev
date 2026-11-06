import Link from "next/link";

import { getI18n } from "@lib/i18n/server";

/** Takes the place of the framework's page, which shows a status number in English. */
export default async function NotFound() {
  const { t } = await getI18n();
  return (
    <main className="wrap col gap-m" style={{ alignItems: "center", textAlign: "center", paddingBlock: 64 }}>
      <h1 className="h1">{t("errors.client.notFoundTitle")}</h1>
      <p className="lead">{t("errors.client.notFoundBody")}</p>
      <Link className="btn pri" href="/">
        {t("errors.client.boundaryHome")}
      </Link>
    </main>
  );
}
