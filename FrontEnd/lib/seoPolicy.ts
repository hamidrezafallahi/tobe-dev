// Read-only public SEO policy matching shared by metadata and sitemap generation.
export type SeoSetting = {
  id: number; routePath: string; matchPrefix: boolean; titleFa?: string | null; titleEn?: string | null;
  descriptionFa?: string | null; descriptionEn?: string | null; canonicalPath?: string | null;
  ogImageUrl?: string | null; robotsIndex: boolean; robotsFollow: boolean; isActive: boolean; priority: number;
};

export function decodedSeoPath(path: string) {
  try { return decodeURIComponent(path); } catch { return path; }
}

export function resolveSeoSetting(path: string, settings: SeoSetting[]) {
  path = decodedSeoPath(path);
  return settings.filter(s => s.isActive && (s.routePath === path ||
    s.matchPrefix && s.routePath !== "/" && path.startsWith(s.routePath + "/")))
    .sort((a, b) => b.priority - a.priority || b.routePath.length - a.routePath.length || a.id - b.id)[0];
}
