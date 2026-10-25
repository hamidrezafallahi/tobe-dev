tobe — redesign: wireframes and prototype
==========================================

1) index.html  — the interactive prototype (one self-contained file)
   Unzip first, then double-click index.html (Chrome, Edge or Firefox).
   Do not open it from inside the zip preview.
   Toolbar: Desktop / Tablet / Mobile / All 3, Rotate (tablet landscape),
   Prototype / Wireframe, Fit / 100%, UX notes. Click inside screens to navigate.
   Fonts load from Google Fonts, so an internet connection makes it look right.

2) screens/  — every screen as a PNG image
   screens/prototype/desktop   1440 px wide (full page height)
   screens/prototype/tablet    834 px wide, exported at 2x
   screens/prototype/mobile    390 px wide, exported at 2x
   screens/wireframe/...       the same three sizes in wireframe style
   67 screens x 3 sizes x 2 styles = 402 images.
   File names are numbered in site order: 01-home, 02-courses, ... 67-features.

3) source/  — editable source
   shell.html, screens.css (design system), core.js, p-public.js, p-class.js,
   p-learn.js, p-staff.js.
   node build.js   -> rebuilds index.html
   node export.js <outDir> [screenId ...]
                   -> re-exports the PNGs (all, or only the listed screens; needs
                      Edge or Chrome, and Playwright from FrontEnd/node_modules
                      when run inside the repo)
