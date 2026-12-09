export interface ContentLanguage {
  id: number;
  name: string;
}

export const ENGLISH_LANGUAGE_ID = 1;
export const ENGLISH_LANGUAGE: ContentLanguage = { id: ENGLISH_LANGUAGE_ID, name: "English" };

export function languageName(languages: readonly ContentLanguage[], id?: number): string | undefined {
  return languages.find((language) => language.id === (id ?? ENGLISH_LANGUAGE_ID))?.name;
}
