import Link from "next/link";

import { getI18n } from "@lib/i18n/server";

/** Takes the place of the framework's page, which shows a status number in English. */
export default async function NotFound() {
  const { t } = await getI18n();
  return (
    <main className="mx-auto w-full max-w-[1240px] px-4 sm:px-7 desktop:px-10 flex flex-col gap-4" style={{ alignItems: "center", textAlign: "center", paddingBlock: 64 }}>
      <h1 className="h1">{t("errors.client.notFoundTitle")}</h1>
      <p className="lead">{t("errors.client.notFoundBody")}</p>
      <Link className="btn pri" href="/">
        {t("errors.client.boundaryHome")}
      </Link>
    </main>
  );
}
