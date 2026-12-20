import enUsMessages from "./locales/en-US.json";

export type TranslationDictionary = typeof enUsMessages;
export const defaultMessages = enUsMessages;
export const messagesByLanguage: Record<string, TranslationDictionary> = {
  "en-US": defaultMessages,
};

const catalogs = import.meta.glob<TranslationDictionary>(
  ["./locales/*.json", "!./locales/en-US.json"],
  { import: "default" },
);

export async function loadMessages(language: string) {
  const load = catalogs["./locales/" + language + ".json"];
  if (!messagesByLanguage[language] && load) {
    messagesByLanguage[language] = await load();
  }
  return language;
}
