import "@/css/styles.css";
import { createRoot } from "react-dom/client";
import { FormattedText } from "@/shared/ui/formatted-text";
import { PortalI18nContext } from "@/shared/lib/portal-i18n-context";
import {
  setCurrentPortalLanguage,
  translateText,
} from "@/shared/lib/i18n-core";
import { loadMessages } from "@/shared/lib/i18n/messages";
import { review } from "../reader-example";

const params = new URL(location.href).searchParams;
const language = params.get("language") ?? "en-US";
const isRtl = language === "ar-SA";
const direction = isRtl ? "rtl" : "ltr";
document.documentElement.lang = language;
document.documentElement.dir = direction;
document.documentElement.classList.toggle("dark", params.has("dark"));
await loadMessages(language);
setCurrentPortalLanguage(language);
createRoot(document.getElementById("root")!).render(
  <PortalI18nContext.Provider
    value={{
      language,
      direction,
      isRtl,
      t: translateText,
      setLanguage: () => {},
    }}
  >
    <main className="mx-auto max-w-3xl p-3">
      <article className="rounded-xl border bg-card p-4">
        <FormattedText
          text={(window as Window & { synthetic?: string }).synthetic ?? review}
        />
      </article>
    </main>
  </PortalI18nContext.Provider>,
);
