/* core.js — icons, helpers, sample data, page shells and the prototype viewer. */

/* ---------- icons (24px stroke) ---------- */
const I = {
  home:'<path d="M3 10.5 12 3l9 7.5"/><path d="M5 9.5V21h14V9.5"/><path d="M10 21v-6h4v6"/>',
  book:'<path d="M4 19.5A2.5 2.5 0 0 1 6.5 17H20V3H6.5A2.5 2.5 0 0 0 4 5.5z"/><path d="M4 19.5A2.5 2.5 0 0 0 6.5 22H20v-5"/>',
  users:'<circle cx="9" cy="8" r="3.5"/><path d="M2.5 20a6.5 6.5 0 0 1 13 0"/><path d="M16 4.6a3.5 3.5 0 0 1 0 6.8"/><path d="M18.5 14.5a6.5 6.5 0 0 1 3 5.5"/>',
  user:'<circle cx="12" cy="8" r="4"/><path d="M4 21a8 8 0 0 1 16 0"/>',
  cal:'<rect x="3" y="4.5" width="18" height="16.5" rx="2"/><path d="M3 9.5h18M8 2.5v4M16 2.5v4"/>',
  clock:'<circle cx="12" cy="12" r="9"/><path d="M12 7v5l3 2"/>',
  video:'<rect x="2.5" y="6" width="13" height="12" rx="2"/><path d="m15.5 10.5 6-3.5v10l-6-3.5"/>',
  videoOff:'<path d="M15.5 10.5l6-3.5v10l-3-1.75"/><path d="M10 6h3.5a2 2 0 0 1 2 2v3.5M15.5 15.5V16a2 2 0 0 1-2 2h-9a2 2 0 0 1-2-2V8a2 2 0 0 1 2-2h.5"/><path d="M3 3l18 18"/>',
  mic:'<rect x="9" y="2.5" width="6" height="12" rx="3"/><path d="M5 11a7 7 0 0 0 14 0M12 18v3.5"/>',
  micOff:'<path d="M15 10V5.5a3 3 0 0 0-5.7-1.3M9 9v2.5a3 3 0 0 0 4.6 2.5"/><path d="M19 11a7 7 0 0 1-1.2 3.9M5 11a7 7 0 0 0 10.8 5.9M12 18v3.5"/><path d="M3 3l18 18"/>',
  hand:'<path d="M18 11V6.5a1.5 1.5 0 0 0-3 0V11"/><path d="M15 10V4.5a1.5 1.5 0 0 0-3 0V10"/><path d="M12 10V5.5a1.5 1.5 0 0 0-3 0V12"/><path d="M18 9.5a1.5 1.5 0 0 1 3 0V14a8 8 0 0 1-8 8h-1a7 7 0 0 1-5.6-2.8L3.3 16a1.6 1.6 0 0 1 2.4-2.1L9 16.5V8"/>',
  chat:'<path d="M21 12a8 8 0 0 1-11.6 7.1L4 20.5l1.4-4.6A8 8 0 1 1 21 12z"/>',
  board:'<rect x="2.5" y="3.5" width="19" height="13" rx="1.5"/><path d="M8 21l4-4.5 4 4.5M7 12l3-3 2 2 4-4"/>',
  file:'<path d="M14 2.5H6.5a2 2 0 0 0-2 2v15a2 2 0 0 0 2 2h11a2 2 0 0 0 2-2V8z"/><path d="M14 2.5V8h5.5"/>',
  folder:'<path d="M3 6.5A1.5 1.5 0 0 1 4.5 5H9l2 2.5h8.5A1.5 1.5 0 0 1 21 9v9.5a1.5 1.5 0 0 1-1.5 1.5h-15A1.5 1.5 0 0 1 3 18.5z"/>',
  audio:'<path d="M9 18V5l11-2v13"/><circle cx="6" cy="18" r="3"/><circle cx="17" cy="16" r="3"/>',
  play:'<path d="M7 4.5v15l12-7.5z"/>',
  pause:'<path d="M8 5v14M16 5v14"/>',
  upload:'<path d="M12 15V3.5M7 8.5l5-5 5 5"/><path d="M4 15v4.5A1.5 1.5 0 0 0 5.5 21h13a1.5 1.5 0 0 0 1.5-1.5V15"/>',
  download:'<path d="M12 3.5V15M7 10l5 5 5-5"/><path d="M4 15v4.5A1.5 1.5 0 0 0 5.5 21h13a1.5 1.5 0 0 0 1.5-1.5V15"/>',
  search:'<circle cx="11" cy="11" r="7"/><path d="m20.5 20.5-4.5-4.5"/>',
  bell:'<path d="M6 9a6 6 0 0 1 12 0c0 6 2.5 8 2.5 8h-17S6 15 6 9z"/><path d="M10 20.5a2.2 2.2 0 0 0 4 0"/>',
  menu:'<path d="M3.5 6.5h17M3.5 12h17M3.5 17.5h17"/>',
  x:'<path d="M5.5 5.5l13 13M18.5 5.5l-13 13"/>',
  chevL:'<path d="m14.5 6-6 6 6 6"/>', chevR:'<path d="m9.5 6 6 6-6 6"/>', chevD:'<path d="m6 9.5 6 6 6-6"/>', chevU:'<path d="m6 14.5 6-6 6 6"/>',
  arrowL:'<path d="M19 12H5M11 6l-6 6 6 6"/>', arrowR:'<path d="M5 12h14M13 6l6 6-6 6"/>',
  check:'<path d="m4.5 12.5 5 5 10-11"/>',
  checkC:'<circle cx="12" cy="12" r="9"/><path d="m8 12.5 3 3 5.5-6"/>',
  alert:'<path d="M12 3.5 2.5 20h19z"/><path d="M12 10v4.5M12 17.5v.01"/>',
  info:'<circle cx="12" cy="12" r="9"/><path d="M12 11v5.5M12 7.5v.01"/>',
  star:'<path d="m12 3 2.7 5.6 6.1.8-4.5 4.2 1.1 6.1L12 16.8l-5.4 2.9 1.1-6.1-4.5-4.2 6.1-.8z"/>',
  sliders:'<path d="M4 6.5h9M17 6.5h3M4 17.5h3M11 17.5h9M4 12h13M21 12h-1"/><circle cx="15" cy="6.5" r="2"/><circle cx="9" cy="17.5" r="2"/><circle cx="18.5" cy="12" r="1.5"/>',
  logout:'<path d="M15 4.5h3.5A1.5 1.5 0 0 1 20 6v12a1.5 1.5 0 0 1-1.5 1.5H15"/><path d="M10 16.5 5.5 12 10 7.5M5.5 12H15"/>',
  grid:'<rect x="3.5" y="3.5" width="7" height="7" rx="1.5"/><rect x="13.5" y="3.5" width="7" height="7" rx="1.5"/><rect x="3.5" y="13.5" width="7" height="7" rx="1.5"/><rect x="13.5" y="13.5" width="7" height="7" rx="1.5"/>',
  spk:'<rect x="3" y="4" width="18" height="11" rx="1.5"/><rect x="3" y="17.5" width="5" height="3" rx=".8"/><rect x="9.5" y="17.5" width="5" height="3" rx=".8"/><rect x="16" y="17.5" width="5" height="3" rx=".8"/>',
  vol:'<path d="M4 9.5h3.5L12 5.5v13l-4.5-4H4z"/><path d="M15.5 9a4 4 0 0 1 0 6M18 6.5a7.5 7.5 0 0 1 0 11"/>',
  lock:'<rect x="4.5" y="10.5" width="15" height="10.5" rx="2"/><path d="M8 10.5V7a4 4 0 0 1 8 0v3.5"/>',
  unlock:'<rect x="4.5" y="10.5" width="15" height="10.5" rx="2"/><path d="M8 10.5V7a4 4 0 0 1 7.7-1.5"/>',
  door:'<path d="M5 21V4.5A1.5 1.5 0 0 1 6.5 3h11A1.5 1.5 0 0 1 19 4.5V21M3 21h18"/><path d="M15 12.5v.01"/>',
  split:'<rect x="3" y="3.5" width="7.5" height="7.5" rx="1.5"/><rect x="13.5" y="3.5" width="7.5" height="7.5" rx="1.5"/><rect x="8.25" y="13" width="7.5" height="7.5" rx="1.5"/>',
  more:'<circle cx="5" cy="12" r="1.2"/><circle cx="12" cy="12" r="1.2"/><circle cx="19" cy="12" r="1.2"/>',
  moreV:'<circle cx="12" cy="5" r="1.2"/><circle cx="12" cy="12" r="1.2"/><circle cx="12" cy="19" r="1.2"/>',
  plus:'<path d="M12 5v14M5 12h14"/>',
  edit:'<path d="M4 20h4L19 9l-4-4L4 16z"/><path d="m13.5 6.5 4 4"/>',
  trash:'<path d="M4 6.5h16M9 6.5V4h6v2.5M6.5 6.5l1 14h9l1-14"/>',
  filter:'<path d="M3.5 5h17l-6.5 8v6l-4 2v-8z"/>',
  globe:'<circle cx="12" cy="12" r="9"/><path d="M3 12h18M12 3a14 14 0 0 1 0 18M12 3a14 14 0 0 0 0 18"/>',
  award:'<circle cx="12" cy="9" r="6"/><path d="m8.5 14-1.5 7.5 5-3 5 3-1.5-7.5"/>',
  shield:'<path d="M12 3 4.5 6v6c0 4.5 3.2 7.8 7.5 9 4.3-1.2 7.5-4.5 7.5-9V6z"/><path d="m8.5 12 2.5 2.5 4.5-5"/>',
  card:'<rect x="2.5" y="5" width="19" height="14" rx="2"/><path d="M2.5 10h19M6.5 15h4"/>',
  receipt:'<path d="M5.5 3h13v18l-2.2-1.5-2.1 1.5-2.2-1.5-2.2 1.5-2.1-1.5L5.5 21z"/><path d="M9 8h6M9 12h6"/>',
  chart:'<path d="M4 20V10M10 20V4M16 20v-7M21 20H3"/>',
  trend:'<path d="m3 17 6-6 4 4 8-8"/><path d="M15 7h6v6"/>',
  list:'<path d="M8.5 6.5h12M8.5 12h12M8.5 17.5h12M4 6.5v.01M4 12v.01M4 17.5v.01"/>',
  layers:'<path d="m12 3 9 5-9 5-9-5z"/><path d="m3 13 9 5 9-5"/>',
  link:'<path d="M10 14a4 4 0 0 0 5.7 0l3-3a4 4 0 0 0-5.7-5.7l-1 1"/><path d="M14 10a4 4 0 0 0-5.7 0l-3 3a4 4 0 0 0 5.7 5.7l1-1"/>',
  ext:'<path d="M14 4h6v6M20 4l-9 9"/><path d="M18 14v5a1 1 0 0 1-1 1H5a1 1 0 0 1-1-1V7a1 1 0 0 1 1-1h5"/>',
  eye:'<path d="M2.5 12S6 5 12 5s9.5 7 9.5 7-3.5 7-9.5 7-9.5-7-9.5-7z"/><circle cx="12" cy="12" r="3"/>',
  eyeOff:'<path d="M10.6 5.1A9.7 9.7 0 0 1 12 5c6 0 9.5 7 9.5 7a16 16 0 0 1-2.4 3.2M6.6 6.6C3.9 8.4 2.5 12 2.5 12s3.5 7 9.5 7a9.4 9.4 0 0 0 5.4-1.6"/><path d="M9.9 9.9a3 3 0 0 0 4.2 4.2M3 3l18 18"/>',
  flag:'<path d="M5 21V4M5 4h11l-2 4 2 4H5"/>',
  signal:'<path d="M5 19v-3M10 19v-7M15 19V9M20 19V5"/>',
  cc:'<rect x="2.5" y="5" width="19" height="14" rx="2"/><path d="M10.5 10a2.5 2.5 0 1 0 0 4M17 10a2.5 2.5 0 1 0 0 4"/>',
  smile:'<circle cx="12" cy="12" r="9"/><path d="M8.5 14.5a4.5 4.5 0 0 0 7 0M9 9.5v.01M15 9.5v.01"/>',
  bookmark:'<path d="M6 3.5h12V21l-6-4-6 4z"/>',
  timer:'<circle cx="12" cy="13.5" r="7.5"/><path d="M12 9.5v4l2.5 1.5M9.5 2.5h5"/>',
  send:'<path d="M21 3 10 14"/><path d="m21 3-7 18-4-7-7-4z"/>',
  clip:'<path d="m20 11.5-8.4 8.4a5 5 0 0 1-7-7l8.4-8.4a3.3 3.3 0 0 1 4.7 4.7l-8.4 8.4a1.7 1.7 0 0 1-2.3-2.3l7.7-7.7"/>',
  cap:'<path d="m2 9 10-5 10 5-10 5z"/><path d="M6 11v5c3 2.5 9 2.5 12 0v-5M22 9v6"/>',
  pin:'<path d="M12 21s7-6.2 7-11.5A7 7 0 0 0 5 9.5C5 14.8 12 21 12 21z"/><circle cx="12" cy="9.5" r="2.5"/>',
  mail:'<rect x="2.5" y="5" width="19" height="14" rx="2"/><path d="m3 6.5 9 6.5 9-6.5"/>',
  phone:'<path d="M5 3.5h3.5l2 5-2.5 1.5a11 11 0 0 0 6 6l1.5-2.5 5 2V19a1.5 1.5 0 0 1-1.5 1.5A16.5 16.5 0 0 1 3.5 5 1.5 1.5 0 0 1 5 3.5z"/>',
  image:'<rect x="3" y="4" width="18" height="16" rx="2"/><circle cx="9" cy="9.5" r="1.8"/><path d="m21 16-5-5-9 9"/>',
  max:'<path d="M4 9V4h5M20 9V4h-5M4 15v5h5M20 15v5h-5"/>',
  rotate:'<path d="M20 12a8 8 0 1 1-2.3-5.7L20 8.5"/><path d="M20 3.5v5h-5"/>',
  share:'<rect x="2.5" y="4" width="19" height="12.5" rx="1.5"/><path d="M12 13V8M9.5 10.5 12 8l2.5 2.5M8 20.5h8"/>',
  rec:'<circle cx="12" cy="12" r="9"/><circle cx="12" cy="12" r="3.5"/>',
  note:'<path d="M5 3.5h10l4 4v13H5z"/><path d="M8.5 11h7M8.5 15h7M8.5 7h3"/>',
  target:'<circle cx="12" cy="12" r="9"/><circle cx="12" cy="12" r="5"/><circle cx="12" cy="12" r="1"/>',
  drag:'<path d="M9 5v.01M15 5v.01M9 12v.01M15 12v.01M9 19v.01M15 19v.01"/>',
  copy:'<rect x="8.5" y="8.5" width="12" height="12" rx="2"/><path d="M15.5 8.5V5a1.5 1.5 0 0 0-1.5-1.5H5A1.5 1.5 0 0 0 3.5 5v9A1.5 1.5 0 0 0 5 15.5h3.5"/>',
  words:'<path d="M4 5h8M8 3v2M5.5 5c1 4 3.5 6.5 6.5 7.5M10.5 5c-1 4-3.5 6.5-6.5 7.5"/><path d="m12.5 21 4-10 4 10M14 17.5h5"/>',
  key:'<circle cx="8" cy="15" r="4"/><path d="m11 12 9-9M17 6l3 3M15 8l2 2"/>',
  db:'<ellipse cx="12" cy="5.5" rx="8" ry="3"/><path d="M4 5.5v13c0 1.7 3.6 3 8 3s8-1.3 8-3v-13M4 12c0 1.7 3.6 3 8 3s8-1.3 8-3"/>',
  toggle:'<rect x="2.5" y="7" width="19" height="10" rx="5"/><circle cx="16.5" cy="12" r="2.8"/>',
  hist:'<path d="M3.5 12a8.5 8.5 0 1 0 2.5-6L3.5 8.5"/><path d="M3.5 3.5v5h5M12 7.5V12l3 2"/>',
  inbox:'<path d="M3 13.5 5.5 4.5h13l2.5 9V19a1.5 1.5 0 0 1-1.5 1.5h-15A1.5 1.5 0 0 1 3 19z"/><path d="M3 13.5h5l1.5 2.5h5l1.5-2.5h5"/>',
  quiz:'<circle cx="12" cy="12" r="9"/><path d="M9.5 9.5a2.5 2.5 0 1 1 3.5 2.3c-.7.3-1 .9-1 1.7v.5M12 17v.01"/>',
  route:'<circle cx="6" cy="19" r="2.5"/><circle cx="18" cy="5" r="2.5"/><path d="M8.5 19H16a3.5 3.5 0 0 0 0-7H8a3.5 3.5 0 0 1 0-7h7.5"/>',
  pen:'<path d="M4 20h4L19 9l-4-4L4 16z"/>',
  hilite:'<path d="m9 11-5 5v4h4l5-5"/><path d="m9 11 6-6 4 4-6 6z"/>',
  eraser:'<path d="m7 21-4-4L14 6l6 6-9 9zM21 21H7"/>',
  type:'<path d="M5 6V4.5h14V6M12 4.5v15M9 19.5h6"/>',
  shape:'<rect x="3.5" y="10" width="9" height="9.5" rx="1"/><circle cx="16" cy="8" r="4.5"/>',
  undo:'<path d="M9 14 4.5 9.5 9 5"/><path d="M4.5 9.5H15a5 5 0 0 1 0 10h-3"/>',
  zap:'<path d="M13 2.5 4.5 13.5H12l-1 8 8.5-11H12z"/>',
  wifi:'<path d="M2.5 8.5a14 14 0 0 1 19 0M5.5 12a9.5 9.5 0 0 1 13 0M8.5 15.5a5 5 0 0 1 7 0M12 19v.01"/>',
  repeat:'<path d="M17 2.5 20.5 6 17 9.5"/><path d="M3.5 11.5V10a4 4 0 0 1 4-4h13M7 21.5 3.5 18 7 14.5"/><path d="M20.5 12.5V14a4 4 0 0 1-4 4h-13"/>',
  slow:'<circle cx="12" cy="13" r="8"/><path d="M12 13 9 9.5M12 5V3"/>',
  bulb:'<path d="M9 18h6M10 21h4"/><path d="M12 3a6 6 0 0 0-3.5 10.9c.6.5 1 1.2 1 2.1h5c0-.9.4-1.6 1-2.1A6 6 0 0 0 12 3z"/>',
  clap:'<path d="M7 11 4.5 8.5a1.5 1.5 0 0 1 2-2L11 11"/><path d="m9 9-2-2a1.5 1.5 0 0 1 2-2l5.5 5.5"/><path d="M12 7.5 11 6.5a1.5 1.5 0 0 1 2-2l5 5a6 6 0 0 1-8.5 8.5L4 12.5a1.5 1.5 0 0 1 2-2l3 3"/>',
  sparkle:'<path d="M12 3c.6 4.2 2.8 6.4 7 7-4.2.6-6.4 2.8-7 7-.6-4.2-2.8-6.4-7-7 4.2-.6 6.4-2.8 7-7z"/>',
  monitor:'<rect x="2.5" y="4" width="19" height="12.5" rx="1.5"/><path d="M8 20.5h8M12 16.5v4"/>',
  megaphone:'<path d="M3.5 10v4a1 1 0 0 0 1 1h2.5l8.5 5V4L7 9H4.5a1 1 0 0 0-1 1z"/><path d="M7 15v4.5a1.5 1.5 0 0 0 3 0v-2.9"/><path d="M19 9.5a3.5 3.5 0 0 1 0 5"/>',
  palette:'<path d="M12 3a9 9 0 0 0 0 18c1 0 1.7-.7 1.7-1.6 0-.5-.2-.9-.5-1.2-.3-.3-.5-.7-.5-1.2 0-.9.8-1.7 1.7-1.7H16a5 5 0 0 0 5-5C21 6.4 17 3 12 3z"/><circle cx="7.5" cy="11.5" r="1.2"/><circle cx="10" cy="7.5" r="1.2"/><circle cx="14.5" cy="7.5" r="1.2"/>',
  faq:'<path d="M21 12a8 8 0 0 1-11.6 7.1L4 20.5l1.4-4.6A8 8 0 1 1 21 12z"/><path d="M10 9.6a2.1 2.1 0 1 1 3 1.9c-.6.3-1 .8-1 1.4v.3M12 15.6v.01"/>',
  camSwap:'<path d="M4 8.5A1.5 1.5 0 0 1 5.5 7h2l1.5-2h6l1.5 2h2A1.5 1.5 0 0 1 20 8.5v9a1.5 1.5 0 0 1-1.5 1.5h-13A1.5 1.5 0 0 1 4 17.5z"/><path d="M9 12.5a3 3 0 0 1 5.2-2M15 13.5a3 3 0 0 1-5.2 2"/>'
};
const ic = (n, c = '') => `<svg class="i ${c}" viewBox="0 0 24 24" aria-hidden="true">${I[n] || ''}</svg>`;

/* ---------- formatting ---------- */
const FD = '۰۱۲۳۴۵۶۷۸۹';
const fa = v => String(v).replace(/\d/g, d => FD[d]).replace(/\./g, '٫');
const faT = v => String(v).replace(/\d/g, d => FD[d]); // keeps ":" and "." for times/codes
const grp = n => fa(Math.round(n).toString().replace(/\B(?=(\d{3})+(?!\d))/g, '٬'));
const rial = n => `${grp(n)} <small>ریال</small>`;
const pct = n => `${fa(n)}٪`;
const esc = s => String(s).replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/"/g, '&quot;');

/* ---------- atoms ---------- */
const lvCls = l => /^C/.test(l) ? 'c' : /^B/.test(l) ? 'b' : /^Pre/.test(l) ? 'p' : 'a';
const lvl = (l, c = '') => `<span class="lvl ${lvCls(l)} ${c}">${l}</span>`;
const pill = (t, tone = '', dot = false) => `<span class="pill ${tone}">${dot ? '<span class="dot"></span>' : ''}${t}</span>`;
const avc = n => { let s = 0; for (const ch of n) s += ch.charCodeAt(0); return 'var(--av' + (1 + s % 5) + ')'; };
const av = (n, c = '') => `<span class="av ${c}" style="background:${avc(n)}" aria-hidden="true">${n.trim()[0]}</span>`;
const avs = (names, c = 's') => `<span class="avs">${names.map(n => av(n, c)).join('')}</span>`;
const stars = (r = 5) => `<span class="stars" aria-label="${fa(r)} از ۵">${[1, 2, 3, 4, 5].map(i => `<svg viewBox="0 0 24 24" class="${i > Math.round(r) ? 'o' : ''}"><path d="${'m12 3 2.7 5.6 6.1.8-4.5 4.2 1.1 6.1L12 16.8l-5.4 2.9 1.1-6.1-4.5-4.2 6.1-.8z'}"/></svg>`).join('')}</span>`;
const ph = (label, style = '', icon = 'image') => `<div class="ph" style="${style}"><span>${ic(icon, 's')}${label}</span></div>`;
const go = id => `href="#${id}"`;
const setA = s => `data-set="${s}"`;
const ui = (k, d) => (V.ui[k] === undefined || V.ui[k] === '' ? d : V.ui[k]);
const on = (cond) => cond ? ' on' : '';
const sw = (isOn, label = '') => `<span class="switch${on(isOn)}" role="switch" aria-checked="${isOn}" aria-label="${label}"></span>`;
const fld = (label, control, hint = '', opt = false) => `<label class="fld"><span class="lbl">${label}${opt ? ' <span class="opt">(اختیاری)</span>' : ''}</span>${control}${hint ? `<span class="hint">${hint}</span>` : ''}</label>`;
const inp = (ph = '', val = '', type = 'text', c = '') => `<input class="inp ${c}" type="${type}" placeholder="${esc(ph)}" value="${esc(val)}">`;
const sel = (opts, cur) => `<select class="inp">${opts.map(o => `<option${o === cur ? ' selected' : ''}>${o}</option>`).join('')}</select>`;
const area = (ph = '', val = '', rows = 4) => `<textarea class="inp" rows="${rows}" placeholder="${esc(ph)}">${val}</textarea>`;
const search = (p, c = '') => `<label class="inpw search ${c}"><span class="sr">${p}</span>${ic('search', 's')}<input class="inp" type="search" placeholder="${esc(p)}"></label>`;
const crumbs = items => `<nav class="crumbs" aria-label="مسیر">${items.map((it, i) => (i ? ic('chevL', 's') : '') + (it[1] ? `<a ${go(it[1])}>${it[0]}</a>` : `<span>${it[0]}</span>`)).join('')}</nav>`;
const head = (t, s = '', acts = '', o = {}) => `<div class="phd"${o.wf ? ` data-wf="${o.wf}"` : ''}><div class="col gap-xs grow" style="min-width:min(100%,300px)">${o.crumbs ? crumbs(o.crumbs) : ''}<h1 class="h1">${t}</h1>${s ? `<p class="mut">${s}</p>` : ''}</div>${acts ? `<div class="acts">${acts}</div>` : ''}</div>`;
const kpi = (l, v, d = '', icon = '', tone = '', dcls = '') => `<div class="kpi"><div class="k-l">${icon ? `<span class="ico ${tone}" style="width:30px;height:30px;border-radius:9px">${ic(icon, 's')}</span>` : ''}${l}</div><div class="k-v num">${v}</div>${d ? `<div class="k-d ${dcls}">${d}</div>` : ''}</div>`;
const bar = (v, c = '') => `<div class="bar ${c}" role="img" aria-label="${fa(v)} درصد"><i style="--v:${v}%"></i></div>`;
const ring = (v, label, c = '', col = '') => `<div class="ring ${c}" style="--v:${v}${col ? `;--rc:${col}` : ''}" role="img" aria-label="${fa(v)} درصد"><span>${label ?? pct(v)}</span></div>`;
const tabs = (items, cur, key) => `<div class="tabs" role="tablist">${items.map(([v, t, cnt]) => `<button type="button" role="tab" aria-selected="${v === cur}" class="${v === cur ? 'on' : ''}" ${key ? setA(key + '=' + v) : ''}>${t}${cnt !== undefined ? `<span class="cnt">${fa(cnt)}</span>` : ''}</button>`).join('')}</div>`;
const segc = (items, cur, key) => `<div class="seg" role="group">${items.map(([v, t]) => `<button type="button" aria-pressed="${v === cur}" class="${v === cur ? 'on' : ''}" ${key ? setA(key + '=' + v) : ''}>${t}</button>`).join('')}</div>`;
const chips = (items, cur, key, c = '') => `<div class="chips ${c}">${items.map(([v, t, n]) => `<button type="button" class="chip${on(v === cur)}" aria-pressed="${v === cur}" ${key ? setA(key + '=' + v) : ''}>${t}${n !== undefined ? ` <span class="c">${fa(n)}</span>` : ''}</button>`).join('')}</div>`;
const empty = (icon, t, s, act = '') => `<div class="empty"><span class="ico l">${ic(icon, 'l')}</span><div class="h3">${t}</div><p class="sm">${s}</p>${act}</div>`;
const toast = t => `<div class="toast" role="status">${ic('checkC', 's')}${t}</div>`;

/* table on wide screens, stacked cards on phones */
function tbl(cols, rows, o = {}) {
  const C = cols.map(c => typeof c === 'string' ? { h: c } : c);
  const th = C.map(c => `<th${c.e ? ' class="t-end"' : ''}>${c.h}</th>`).join('');
  const tr = rows.map(r => `<tr>${r.map((v, i) => `<td${C[i] && C[i].e ? ' class="t-end"' : ''}>${v}</td>`).join('')}</tr>`).join('');
  const cards = rows.map(r => {
    const body = [], foot = [];
    C.forEach((c, i) => { if (!i) return; if (!c.h) foot.push(r[i]); else if (!c.mh) body.push(`<div><dt>${c.h}</dt><dd>${r[i]}</dd></div>`); });
    return `<div class="mi"><div>${r[0]}</div>${body.length ? `<dl>${body.join('')}</dl>` : ''}${foot.length ? `<div class="mi-f">${foot.join('')}</div>` : ''}</div>`;
  }).join('');
  const wf = o.wf ? ` data-wf="${o.wf}"` : '';
  if (o.scroll) return `<div class="tbl-w"${wf}><table class="tbl" style="min-width:${o.scroll}px"><thead><tr>${th}</tr></thead><tbody>${tr}</tbody></table></div>`;
  return `<div class="tbl-w mcards"${wf}><table class="tbl"><thead><tr>${th}</tr></thead><tbody>${tr}</tbody></table></div><div class="mlist">${cards}</div>`;
}

/* ---------- sample data (examples, not real records) ---------- */
const D = {
  today: 'شنبه ۲۵ مهر ۱۴۰۵',
  term: 'پاییز ۱۴۰۵',
  courses: [
    { id: 'ge-a1', fa: 'انگلیسی عمومی ۱ · مبتدی', en: 'General English · Beginner', l: 'A1', lang: 'انگلیسی', s: 24, m: 90, cap: 10, fee: 32000000, open: 3, t: [0, 4] },
    { id: 'ge-a2', fa: 'انگلیسی عمومی ۲ · مقدماتی', en: 'General English · Elementary', l: 'A2', lang: 'انگلیسی', s: 24, m: 90, cap: 10, fee: 34000000, open: 2, t: [0, 4] },
    { id: 'ge-b1', fa: 'انگلیسی عمومی ۳ · متوسط', en: 'General English · Intermediate', l: 'B1', lang: 'انگلیسی', s: 24, m: 90, cap: 10, fee: 36000000, open: 2, t: [0, 4] },
    { id: 'ge-b2', fa: 'انگلیسی عمومی ۴ · فوق‌متوسط', en: 'General English · Upper-Intermediate', l: 'B2', lang: 'انگلیسی', s: 24, m: 90, cap: 10, fee: 38000000, open: 1, t: [1, 5] },
    { id: 'ielts', fa: 'آمادگی آیلتس آکادمیک', en: 'IELTS Academic Preparation', l: 'B2+', lang: 'انگلیسی', s: 20, m: 120, cap: 8, fee: 52000000, open: 1, t: [1] },
    { id: 'speak', fa: 'کلوپ مکالمه', en: 'Speaking Club', l: 'B1', lang: 'انگلیسی', s: 12, m: 60, cap: 8, fee: 18000000, open: 2, t: [4] },
    { id: 'kids', fa: 'انگلیسی کودکان', en: 'English for Kids', l: 'Pre-A1', lang: 'انگلیسی', s: 16, m: 60, cap: 6, fee: 24000000, open: 1, t: [2] },
    { id: 'de-a1', fa: 'آلمانی مبتدی', en: 'Deutsch · Anfänger', l: 'A1', lang: 'آلمانی', s: 24, m: 90, cap: 10, fee: 34000000, open: 0, t: [3] }
  ],
  teachers: [
    { n: 'مریم صالحی', lang: 'انگلیسی', lv: 'A1 – C1', y: 9, r: 4.9, rc: 86, modes: ['آنلاین', 'گروهی', 'خصوصی'], tag: 'انگلیسی عمومی و مکالمه' },
    { n: 'علی رضوانی', lang: 'انگلیسی', lv: 'B1 – C2', y: 12, r: 4.8, rc: 114, modes: ['آنلاین', 'خصوصی', 'نیمه‌خصوصی'], tag: 'آیلتس و نگارش آکادمیک' },
    { n: 'نگار امینی', lang: 'انگلیسی', lv: 'Pre-A1 – A2', y: 6, r: 5.0, rc: 42, modes: ['گروهی', 'آنلاین'], tag: 'کودکان و نوجوانان' },
    { n: 'حمید توکلی', lang: 'آلمانی', lv: 'A1 – B2', y: 8, r: 4.7, rc: 31, modes: ['آنلاین', 'گروهی'], tag: 'آلمانی عمومی' },
    { n: 'سپیده فرهمند', lang: 'انگلیسی', lv: 'A2 – B2', y: 5, r: 4.8, rc: 57, modes: ['آنلاین', 'گروهی', 'نیمه‌خصوصی'], tag: 'مکالمه و تلفظ' },
    { n: 'کاوه نیک‌پور', lang: 'انگلیسی', lv: 'B2 – C1', y: 10, r: 4.6, rc: 28, modes: ['خصوصی', 'آنلاین'], tag: 'انگلیسی تجاری' }
  ],
  st: ['نیما احمدی', 'سارا کریمی', 'مهسا رضایی', 'آرش محمدی', 'الهام شریفی', 'کیان صادقی', 'ترانه موسوی', 'پارسا نوری', 'رها جعفری', 'امیر حسینی', 'یاسمن قاسمی', 'بردیا اکبری'],
  cls: { code: 'B1-پاییز-۰۲', name: 'انگلیسی عمومی ۳ · متوسط', l: 'B1', t: 'مریم صالحی', when: 'شنبه و دوشنبه · ۱۸:۰۰ تا ۱۹:۳۰', n: 8, cap: 10, sess: 7, of: 24 },
  people: {
    student: { n: 'نیما احمدی', r: 'زبان‌آموز', ctx: 'پنل زبان‌آموز' },
    teacher: { n: 'مریم صالحی', r: 'استاد', ctx: 'پنل استاد' },
    staff: { n: 'لیلا مرادی', r: 'کارمند پذیرش', ctx: 'پنل کارمند' },
    director: { n: 'فرهاد کاظمی', r: 'مدیر آموزشگاه', ctx: 'پنل مدیر' },
    dev: { n: 'توسعه‌دهنده', r: 'Developer', ctx: 'ابزار فنی' }
  },
  /* site content managed from the panel: FAQ rows (question, answer, published) */
  faqs: [
    ['کلاس‌ها حضوری است یا آنلاین؟', 'همهٔ کلاس‌ها آنلاین و زنده‌اند: استاد و هم‌کلاسی‌ها را می‌بینید، با هم حرف می‌زنید و روی وایت‌برد کار می‌کنید. با کامپیوتر، تبلت یا گوشی می‌توانید وارد کلاس شوید.', 1],
    ['هر کلاس چند نفر است؟', 'حداکثر ۱۰ نفر. کلاس‌ها را کوچک نگه می‌داریم تا هر زبان‌آموز در هر جلسه فرصت صحبت کردن داشته باشد.', 1],
    ['سطح زبانم را نمی‌دانم؛ از کجا شروع کنم؟', 'درخواست تعیین سطح رایگان بدهید. همکاران ما تماس می‌گیرند و یک آزمون کوتاه شفاهی و کتبی هماهنگ می‌کنند؛ بعد کلاس هم‌سطح با ساعت مناسب شما پیشنهاد می‌شود.', 1],
    ['گواهی پایان دوره می‌دهید؟', 'بله. هر گواهی کد سریال دارد و هر کسی، مثلاً کارفرمای شما، می‌تواند آن را در صفحهٔ «استعلام گواهی» بررسی کند.', 1],
    ['برای کلاس آنلاین چه چیزهایی لازم است؟', 'اینترنت پایدار، یک مرورگر به‌روز (Chrome، Edge، Firefox یا Safari)، میکروفون و ترجیحاً هدفون. نصب برنامهٔ جداگانه لازم نیست.', 1],
    ['شهریه را چطور پرداخت کنم؟', 'پس از ثبت‌نام، فاکتور در پنل زبان‌آموز صادر می‌شود و همکاران پذیرش راه‌های پرداخت را اعلام می‌کنند.', 0],
    ['چه زبان‌هایی آموزش داده می‌شود؟', 'فهرست به‌روز دوره‌ها و سطح‌ها در صفحهٔ «دوره‌ها» است؛ کلاس‌های باز این ترم را هم در «برنامهٔ کلاس‌ها» ببینید.', 1]
  ],
  /* theme palettes: pr primary · se secondary (ink) · hi highlight · ne neutral (page) · su surface (cards) · sm muted surface · bo border · tx text · tm muted text · ok/er/wa/in status */
  themes: [
    { id: 1, n: 'tobe · پیش‌فرض', live: 1, p: { pr: '#0E7A70', se: '#0B2340', hi: '#3CC0AF', ne: '#F4F6F6', su: '#FFFFFF', sm: '#E8EEEF', bo: '#DAE2E4', tx: '#13202C', tm: '#526372', ok: '#067647', er: '#B42318', wa: '#A04A05', in: '#16395F' } },
    { id: 2, n: 'اقیانوسی', live: 0, p: { pr: '#1F6AA5', se: '#0E2A47', hi: '#5DB7E8', ne: '#F3F6F9', su: '#FFFFFF', sm: '#E6EDF3', bo: '#D6E0E8', tx: '#14212E', tm: '#4F6170', ok: '#16794C', er: '#B42318', wa: '#9A5000', in: '#2A4D7C' } },
    { id: 3, n: 'گرم و صمیمی', live: 0, p: { pr: '#A8492A', se: '#2A1B14', hi: '#E59A62', ne: '#F7F4F1', su: '#FFFFFF', sm: '#EFE8E2', bo: '#E3DAD2', tx: '#231915', tm: '#66574D', ok: '#2E7346', er: '#B42318', wa: '#94560B', in: '#36557A' } }
  ]
};
const course = id => D.courses.find(c => c.id === id) || D.courses[2];

/* ---------- registry ---------- */
const P = {}; const ORDER = [];
const GROUPS = ['Overview', 'Public site', 'Account', 'Live classroom', 'Student', 'Teacher', 'Staff & Director', 'Developer'];
function page(id, meta, fn) { P[id] = Object.assign({ id, render: fn }, meta); ORDER.push(id); }

/* ---------- public shell ---------- */
const PUBNAV = [['courses', 'دوره‌ها'], ['teachers', 'اساتید'], ['schedule', 'برنامهٔ کلاس‌ها'], ['placement', 'تعیین سطح'], ['grammar', 'گرامر', 'nx'], ['about', 'دربارهٔ ما', 'nx']];
const logo = (sub = 'کالج زبان') => `<a class="logo" ${go('home')} aria-label="tobe — خانه"><span class="mk">t</span><span class="wm"><b>tobe</b><span>${sub}</span></span></a>`;
function pubTop(active) {
  return `<header class="ptop" data-wf="Header · sticky, primary CTA always visible"><div class="wrap">
    ${logo()}
    <nav aria-label="ناوبری اصلی">${PUBNAV.map(([id, t, c]) => `<a ${go(id)} class="${c || ''}${active === id ? ' on' : ''}"${active === id ? ' aria-current="page"' : ''}>${t}</a>`).join('')}</nav>
    <div class="acts">
      <button type="button" class="langsw dt-x">${ic('globe', 's')}EN</button>
      <a class="btn ghost sm dt-x" ${go('login')}>ورود</a>
      <a class="btn pri sm dt-x" ${go('placement')}>تعیین سطح رایگان</a>
      <a class="btn ghost sm ic m-only" ${go('login')} aria-label="ورود">${ic('user')}</a>
      <button type="button" class="btn sec sm ic tm-only" ${setA('menu=1')} aria-label="منو">${ic('menu')}</button>
    </div></div></header>`;
}
function pubFoot() {
  const col = (t, items) => `<div class="col gap-s"><div class="h4" style="margin-bottom:6px">${t}</div>${items.map(([x, id]) => id ? `<a ${go(id)}>${x}</a>` : `<span>${x}</span>`).join('')}</div>`;
  return `<footer class="foot" data-wf="Footer"><div class="wrap"><div class="fcols">
    <div class="col gap-m">${logo('کالج زبان')}<p style="max-width:34ch">کلاس‌های زندهٔ زبان در گروه‌های حداکثر ۱۰ نفره، با تعیین سطح رایگان و گواهی قابل استعلام.</p></div>
    ${col('یادگیری', [['دوره‌ها', 'courses'], ['برنامهٔ کلاس‌ها', 'schedule'], ['گرامر', 'grammar'], ['کتابخانه', 'library']])}
    ${col('مؤسسه', [['دربارهٔ ما', 'about'], ['اساتید', 'teachers'], ['پرسش‌های پرتکرار', 'faq'], ['تماس با ما', 'contact'], ['استعلام گواهی', 'verify'], ['درخواست تعیین سطح', 'placement']])}
    ${col('تماس', [['[نشانی مؤسسه]'], ['[شمارهٔ تماس]'], ['[ایمیل پشتیبانی]']])}
  </div><div class="fbot"><span>© ۱۴۰۵ کالج زبان tobe</span><span>فارسی · English</span></div></div></footer>`;
}
function pubMenu() {
  if (ui('menu') !== '1') return '';
  return `<div class="ov" role="dialog" aria-label="منو"><div class="scrim" ${setA('menu=')}></div><div class="sheet">
    <div class="row between" style="margin-bottom:8px">${logo()}<button type="button" class="btn ghost sm ic" ${setA('menu=')} aria-label="بستن">${ic('x')}</button></div>
    <nav class="col gap-xs" aria-label="منوی موبایل">${[['home', 'خانه', 'home'], ['courses', 'دوره‌ها', 'book'], ['teachers', 'اساتید', 'users'], ['schedule', 'برنامهٔ کلاس‌ها', 'cal'], ['grammar', 'گرامر', 'note'], ['library', 'کتابخانه', 'folder'], ['about', 'دربارهٔ ما', 'info'], ['faq', 'پرسش‌های پرتکرار', 'faq'], ['contact', 'تماس با ما', 'mail'], ['verify', 'استعلام گواهی', 'shield']].map(([id, t, i]) => `<a ${go(id)} class="row" style="height:50px;padding-inline:8px;border-radius:12px;font-weight:600">${ic(i)}${t}</a>`).join('')}</nav>
    <div class="col gap-s" style="margin-top:14px"><a class="btn pri lg block" ${go('placement')}>تعیین سطح رایگان</a><a class="btn sec lg block" ${go('login')}>ورود به حساب</a></div>
  </div></div>`;
}
/* announcement bar above the public header (admin-managed: text, link, colours, height, schedule) */
const ABAR = { fa: 'ثبت‌نام ترم زمستان ۱۴۰۵ آغاز شد · تعیین سطح رایگان است', link: 'placement', bg: '#0B2340', fg: '#FFFFFF', h: 40 };
const abar = (b = ABAR, wf = 'Announcement bar · admin text, link, colours & schedule; scrolls away') => `<div class="abar" style="--abar-h:${b.h}px;background-color:${b.bg};color:${b.fg}${b.img ? `;background-image:linear-gradient(90deg,rgba(11,35,64,.82),rgba(14,122,112,.62)),repeating-linear-gradient(45deg,rgba(255,255,255,.08) 0 12px,transparent 12px 24px)` : ''}"${wf ? ` data-wf="${wf}"` : ''}><span>${b.fa}</span>${b.link ? `<a class="go" ${go(b.link)}>اطلاعات بیشتر${ic('arrowL', 's')}</a>` : ''}</div>`;
function pub(active, body, o = {}) {
  return `<div class="app pub"><div class="pscroll" data-scroll="pub">${o.bar ? abar() : ''}${pubTop(active)}<main id="main">${body}</main>${o.nofoot ? '' : pubFoot()}</div>${o.mcta ? `<div class="mcta m-only" data-wf="Mobile sticky CTA">${o.mcta}</div>` : ''}${pubMenu()}${o.over || ''}</div>`;
}

/* ---------- dashboard shell ---------- */
const NAV = {
  student: [[null, [['dash-student', 'خانه', 'home'], ['calendar', 'تقویم', 'cal'], ['homework', 'تکالیف', 'inbox', 2], ['learn', 'مسیر یادگیری', 'route'], ['placement-test', 'آزمون تعیین سطح', 'target'], ['library', 'کتابخانه', 'folder'], ['grammar', 'گرامر', 'note'], ['invoices', 'فاکتورها', 'receipt', 1]]]],
  teacher: [[null, [['dash-teacher', 'کلاس‌های من', 'home'], ['calendar', 'تقویم', 'cal']]], ['کلاس B1-پاییز-۰۲', [['modules', 'ماژول‌ها', 'route'], ['assignments', 'تکالیف', 'inbox', 5], ['quizzes', 'آزمون‌ها', 'quiz'], ['gradebook', 'دفتر نمره', 'chart'], ['attendance', 'حضور و غیاب', 'checkC']]], ['منابع', [['question-bank', 'بانک سؤال', 'layers'], ['grammar-admin', 'گرامر', 'note'], ['library-admin', 'کتابخانه', 'folder']]]],
  staff: [
    ['عملیات', [['dash-staff', 'نمای کلی', 'home'], ['director', 'نمای مدیر', 'chart', 0, 'dir'], ['users', 'کاربران', 'users'], ['classes', 'کلاس‌ها', 'grid'], ['calendar', 'تقویم', 'cal'], ['terms', 'ترم‌ها', 'flag'], ['programs', 'کاتالوگ دوره‌ها', 'layers'], ['schedules', 'برنامهٔ هفتگی', 'clock']]],
    ['مالی', [['fees', 'شهریه', 'card'], ['debtors', 'بدهکاران', 'alert', 12], ['revenue', 'درآمد ترم', 'trend', 0, 'dir']]],
    ['تدریس', [['library-admin', 'کتابخانه', 'folder'], ['grammar-admin', 'گرامر', 'note'], ['admit', 'پذیرش از تعیین سطح', 'target'], ['question-bank', 'بانک سؤال', 'quiz']]],
    ['سایت عمومی', [['placement-requests', 'درخواست‌های تعیین سطح', 'phone', 5], ['contact-requests', 'درخواست‌های تماس', 'mail', 4], ['reviews', 'نظرات', 'star', 3], ['faqs-admin', 'پرسش‌های پرتکرار', 'faq'], ['announcement-bar', 'نوار اعلان', 'megaphone'], ['teacher-profiles', 'صفحهٔ اساتید', 'user'], ['course-pages', 'صفحهٔ دوره‌ها', 'file'], ['theme-settings', 'تم سایت', 'palette', 0, 'dir']]],
    ['ابزار', [['audit', 'حسابرسی', 'hist', 0, 'dir'], ['backup', 'بک‌آپ و بازیابی', 'db', 0, 'dir']]]
  ],
  dev: [['ابزار فنی', [['session-quality', 'کیفیت جلسه', 'signal'], ['features', 'پرچم‌ها و تنظیمات', 'toggle'], ['backup', 'بک‌آپ و بازیابی', 'db']]]]
};
const TABS = {
  student: [['dash-student', 'خانه', 'home'], ['calendar', 'تقویم', 'cal'], ['homework', 'تکالیف', 'inbox'], ['learn', 'یادگیری', 'route']],
  teacher: [['dash-teacher', 'کلاس‌ها', 'home'], ['calendar', 'تقویم', 'cal'], ['assignments', 'تکالیف', 'inbox'], ['gradebook', 'نمره‌ها', 'chart']],
  staff: [['dash-staff', 'خانه', 'home'], ['classes', 'کلاس‌ها', 'grid'], ['users', 'کاربران', 'users'], ['debtors', 'مالی', 'card']],
  dev: [['session-quality', 'کیفیت', 'signal'], ['features', 'پرچم‌ها', 'toggle'], ['home', 'سایت', 'globe'], ['login', 'خروج', 'logout']]
};
function navFor(role) {
  const key = role === 'director' ? 'staff' : role;
  return (NAV[key] || NAV.staff).map(([g, items]) => [g, items.filter(it => it[4] !== 'dir' || role === 'director')]);
}
function dash(role, active, body, o = {}) {
  const who = D.people[role] || D.people.staff;
  const groups = navFor(role);
  const link = ([id, t, i, n]) => `<a ${go(id)} class="s-i${active === id ? ' on' : ''}${n ? ' dot' : ''}" title="${t}"${active === id ? ' aria-current="page"' : ''}>${ic(i)}<span class="lx">${t}</span>${n ? `<span class="cnt">${fa(n)}</span>` : ''}</a>`;
  const nav = groups.map(([g, items], gi) => `${g ? `<div class="s-g">${g}</div>${gi ? '<div class="s-gsep" aria-hidden="true"></div>' : ''}` : ''}${items.map(link).join('')}`).join('');
  const tk = role === 'director' ? 'staff' : role;
  const tb = (TABS[tk] || TABS.staff).map(([id, t, i]) => `<a ${go(id)} class="${active === id ? 'on' : ''}">${ic(i)}${t}</a>`).join('') + `<button type="button" ${setA('more=1')}>${ic('menu')}بیشتر</button>`;
  const mt = o.back ? `<a class="btn ghost sm ic" ${go(o.back)} aria-label="بازگشت">${ic('arrowR')}</a><span>${o.mtitle || ''}</span>` : `<span class="logo"><span class="mk" style="width:32px;height:32px;font-size:17px">t</span></span><span>${o.mtitle || ''}</span>`;
  const more = ui('more') === '1' ? `<div class="ov" role="dialog" aria-label="همهٔ بخش‌ها"><div class="scrim" ${setA('more=')}></div><div class="sheet"><div class="row between"><div class="h3">همهٔ بخش‌ها</div><button type="button" class="btn ghost sm ic" ${setA('more=')} aria-label="بستن">${ic('x')}</button></div>${groups.map(([g, items]) => `${g ? `<div class="xs faint m6" style="margin:14px 4px 6px">${g}</div>` : ''}<div class="g" style="--cm:3;gap:8px">${items.map(([id, t, i, n]) => `<a ${go(id)} class="col gap-xs" style="align-items:center;text-align:center;padding:12px 6px;border-radius:14px;background:${active === id ? 'var(--teal-1)' : 'var(--paper)'};font-size:12.5px;font-weight:600;position:relative">${ic(i)}${t}${n ? `<span class="pill bad" style="position:absolute;top:6px;inset-inline-end:6px;height:18px;padding-inline:6px">${fa(n)}</span>` : ''}</a>`).join('')}</div>`).join('')}<div class="row" style="margin-top:16px;padding:12px;border-radius:14px;background:var(--paper)">${av(who.n)}<div class="grow"><div class="m6 sm">${who.n}</div><div class="xs mut">${who.r}</div></div><a class="btn sec sm" ${go('password')}>${ic('key', 's')}رمز</a><a class="btn bad-o sm" ${go('login')}>خروج</a></div></div></div>` : '';
  const bell = ui('bell') === '1' ? `<div class="ov" role="dialog" aria-label="اعلان‌ها" style="z-index:61"><div class="scrim" style="background:transparent" ${setA('bell=')}></div><div class="card raise" style="position:absolute;top:66px;inset-inline-end:20px;width:min(380px,calc(100% - 24px));padding:0;box-shadow:var(--sh-l)"><div class="row between" style="padding:14px 16px;border-bottom:1px solid var(--line-2)"><b class="h4">اعلان‌ها</b><button type="button" class="lnk sm">همه را خواندم</button></div>${[['live', 'کلاس B1-پاییز-۰۲ شروع شد', 'استاد جلسهٔ زنده را باز کرد · همین حالا'], ['inbox', 'تکلیف «Writing: My last holiday» نمره گرفت', '۱۷ از ۲۰ · ۲ ساعت پیش'], ['flag', 'یک جای خالی در Speaking Club', 'تا ۴۸ ساعت فرصت پذیرش دارید · دیروز']].map(([i, t, s], k) => `<a class="row top" style="padding:12px 16px;border-bottom:1px solid var(--line-2);${k === 0 ? 'background:var(--teal-0)' : ''}"><span class="ico ${i === 'live' ? 'bad' : ''}">${ic(i === 'live' ? 'video' : i, 's')}</span><span class="col gap-xs grow"><b class="sm">${t}</b><span class="xs mut">${s}</span></span></a>`).join('')}<div style="padding:10px 16px" class="sm"><a class="lnk">همهٔ اعلان‌ها</a></div></div></div>` : '';
  return `<div class="app dash">
    <aside class="side" data-wf="Sidebar · grouped by job; icon rail on tablet">
      <div class="s-brand">${logo(who.ctx)}</div>
      <nav aria-label="ناوبری داشبورد">${nav}</nav>
      <div class="s-user">${av(who.n)}<div class="col gap-xs grow lx" style="gap:0"><b class="sm">${who.n}</b><span class="xs mut">${who.r}</span></div><a class="btn ghost sm ic lx" ${go('login')} aria-label="خروج">${ic('logout', 'flip')}</a></div>
    </aside>
    <div class="dmain">
      <header class="dtop" data-wf="Top bar · search, language, notifications">
        <div class="mtitle">${mt}</div>
        ${search('جستجو در کلاس‌ها، زبان‌آموزان، فاکتورها…')}
        <span class="kbd dt-x d-only">Ctrl K</span>
        <div class="row gap-xs ms-auto">
          <button type="button" class="langsw dt-x">${ic('globe', 's')}EN</button>
          <button type="button" class="btn ghost ic bell" ${setA('bell=' + (ui('bell') === '1' ? '' : '1'))} aria-label="اعلان‌ها، ۳ مورد جدید">${ic('bell')}</button>
          <span class="row gap-s d-only" style="padding-inline-start:8px">${av(who.n, 's')}<span class="sm m6">${who.n}</span></span>
          <span class="tm-only">${av(who.n, 's')}</span>
        </div>
      </header>
      <div class="dbody" data-scroll="dash"><div class="inner" id="main">${body}</div></div>
    </div>
    <nav class="tabbar" aria-label="ناوبری پایین" data-wf="Bottom tabs (phone) · 4 jobs + More">${tb}</nav>
    ${more}${bell}${o.over || ''}
  </div>`;
}

/* class workspace header shared by teacher/staff class pages */
function classHead(active, role = 'teacher') {
  const c = D.cls;
  const t = [['modules', 'ماژول‌ها'], ['assignments', 'تکالیف'], ['quizzes', 'آزمون‌ها'], ['gradebook', 'دفتر نمره'], ['attendance-report', 'حضور و غیاب'], ['enrollments', 'ثبت‌نام‌ها']];
  return `<section class="card chead" data-wf="Class workspace header · same tabs on every class page">
    <div class="ch-top">${lvl(c.l, 'l')}<div class="col gap-xs grow" style="gap:0;min-width:200px"><div class="h3">${c.name}</div><div class="sm mut">${c.code} · ${c.t} · ${c.when}</div></div>
    <div class="col gap-xs" style="min-width:150px"><div class="row between xs mut"><span>ظرفیت</span><b class="num" style="color:var(--ink)">${fa(c.n)} از ${fa(c.cap)}</b></div>${bar(80)}</div>
    <a class="btn pri" ${go(role === 'teacher' ? 'prejoin' : 'enrollments')}>${role === 'teacher' ? ic('video') + 'شروع جلسهٔ زنده' : ic('plus') + 'ثبت‌نام زبان‌آموز'}</a></div>
    <nav class="tabs" aria-label="بخش‌های کلاس">${t.map(([id, x]) => `<a ${go(id)} class="${id === active ? 'on' : ''}">${x}</a>`).join('')}</nav></section>`;
}

/* simple to-scale vertical bar chart: series [{l, v, v2?}] */
function cols(series, max, o = {}) {
  const h = o.h || 180;
  const ticks = o.ticks || [0, max / 2, max];
  return `<div class="col gap-s" role="img" aria-label="${o.label || 'نمودار'}"><div style="display:grid;grid-template-columns:auto minmax(0,1fr);gap:10px"><div style="position:relative;height:${h}px;width:44px" class="xs faint">${ticks.map(t => `<span style="position:absolute;inset-inline-end:0;bottom:${(t / max) * h - 8}px">${o.fmt ? o.fmt(t) : fa(t)}</span>`).join('')}</div>
  <div style="position:relative;height:${h}px;display:flex;align-items:flex-end;gap:${o.gap || 14}px;border-bottom:1px solid var(--line);background:linear-gradient(var(--line-2) 1px,transparent 1px) 0 0/100% ${h / 2}px">${series.map(s => `<div style="flex:1;display:flex;flex-direction:column;justify-content:flex-end;height:100%;min-width:0" title="${s.l}"><div style="height:${(s.v2 || 0) / max * 100}%;background:var(--line);border-radius:6px 6px 0 0"></div><div style="height:${s.v / max * 100}%;background:${s.c || 'var(--teal)'};border-radius:${s.v2 ? '0' : '6px 6px 0 0'}"></div></div>`).join('')}</div></div>
  <div style="display:grid;grid-template-columns:auto minmax(0,1fr);gap:10px"><span style="width:44px"></span><div style="display:flex;gap:${o.gap || 14}px">${series.map(s => `<span class="xs mut" style="flex:1;text-align:center;min-width:0;white-space:nowrap;overflow:hidden">${s.l}</span>`).join('')}</div></div></div>`;
}

/* miniature of the public site painted with a theme palette (theme gallery + editor).
   data-c tags each element with the colours it uses so the editor can outline them. */
function tpv(p, o = {}) {
  const v = `--tp:${p.pr};--ts:${p.se};--th:${p.hi};--tn:${p.ne};--tc:${p.su};--tm:${p.sm};--tb:${p.bo};--tt:${p.tx};--tx:${p.tm};--tok:${p.ok};--ter:${p.er};--twa:${p.wa};--tin:${p.in}`;
  const card = (l, t, w, s, tone) => `<div class="tp-card" data-c="surfaceColor borderColor"><span class="row between"><span class="tp-lv" data-c="infoColor">${l}</span><span class="tp-pill ${tone}" data-c="${tone === 'ok' ? 'successColor' : 'warningColor'}">${s}</span></span><b data-c="secondaryColor">${t}</b><span class="tp-mut" data-c="textMutedColor">${w}</span><span class="tp-bar" data-c="surfaceMutedColor"><i data-c="primaryColor"></i></span><span class="tp-link" data-c="primaryColor">جزئیات دوره${ic('arrowL', 's')}</span></div>`;
  return `<div class="tpv${o.m ? ' m' : ''}${o.thumb ? ' thumb' : ''}" style="${v}"${o.focus ? ` data-focus="${o.focus}"` : ''} aria-hidden="true">
    <div class="tp-top" data-c="surfaceColor borderColor"><span class="tp-logo"><i data-c="secondaryColor highlightColor">t</i><b data-c="secondaryColor">tobe</b></span><span class="tp-nav" data-c="textColor"><span>دوره‌ها</span><span>اساتید</span><span>برنامهٔ کلاس‌ها</span></span><span class="tp-btn" data-c="primaryColor">تعیین سطح رایگان</span>${o.m ? `<span class="tp-menu" data-c="textColor">${ic('menu', 's')}</span>` : ''}</div>
    <div class="tp-hero" data-c="surfaceColor"><span class="tp-eye" data-c="primaryColor">کلاس زندهٔ آنلاین</span><b class="tp-h" data-c="secondaryColor">زبان را در گروه‌های کوچک یاد بگیرید</b><span class="tp-lead" data-c="textMutedColor">کلاس‌های حداکثر ۱۰ نفره، با تعیین سطح رایگان</span><span class="row gap-xs"><span class="tp-btn" data-c="primaryColor">درخواست تعیین سطح</span><span class="tp-btn o" data-c="secondaryColor borderColor">دوره‌ها</span></span></div>
    <div class="tp-body" data-c="neutralColor">${card('B1', 'انگلیسی عمومی ۳', 'شنبه و دوشنبه · ۱۸:۰۰', '۲ جای خالی', 'ok')}${o.m ? '' : card('A2', 'انگلیسی عمومی ۲', 'یکشنبه و سه‌شنبه · ۱۰:۰۰', '۱ جای خالی', 'wa')}
      <div class="tp-note" data-c="infoColor">${ic('info', 's')}ثبت‌نام ترم زمستان آغاز شد</div>
      <div class="tp-alerts"><span class="tp-pill ok" data-c="successColor">پرداخت شد</span><span class="tp-pill er" data-c="errorColor">معوق</span><span class="tp-pill wa" data-c="warningColor">در انتظار</span><span class="tp-pill in" data-c="infoColor">اطلاع</span></div></div>
    <div class="tp-foot" data-c="secondaryColor"><span class="tp-dot" data-c="highlightColor"></span>tobe · کالج زبان<span class="ms-auto">© ۱۴۰۵</span></div>
  </div>`;
}
const swDots = (p, keys = ['pr', 'se', 'hi', 'ne']) => `<span class="row" style="gap:4px" aria-hidden="true">${keys.map(k => `<span class="swatch" style="background:${p[k]};box-shadow:0 0 0 1px rgba(11,35,64,.15) inset"></span>`).join('')}</span>`;

/* ================= viewer ================= */
const V = { route: 'overview', dev: 'desktop', mode: 'proto', orient: 'p', zoom: 'fit', notes: false, ui: {}, role: 'student' };
const DEV = { desktop: { w: 1440, h: 900, n: 'Desktop' }, tablet: { w: 834, h: 1112, n: 'Tablet' }, mobile: { w: 390, h: 844, n: 'Mobile' } };
const dims = d => d === 'tablet' && V.orient === 'l' ? { w: 1112, h: 834, n: 'Tablet' } : DEV[d];
const $ = s => document.querySelector(s);
const store = { get(k) { try { return localStorage.getItem('tobe-proto-' + k); } catch (e) { return null; } }, set(k, v) { try { localStorage.setItem('tobe-proto-' + k, v); } catch (e) { } } };

function roleFor(p) { return p.role === 'any' ? (V.role || p.defRole || 'teacher') : p.role; }

function frame(d, p) {
  const { w, h, n } = dims(d);
  const pad = d === 'desktop' ? 0 : d === 'tablet' ? 16 : 12;
  const ub = d === 'desktop' ? 40 : 0;
  const ow = w + pad * 2, oh = h + pad * 2 + ub;
  const s = frame.scale[d];
  let html = '';
  try { html = p.render({ dev: d, role: roleFor(p) }); } catch (e) { html = `<div style="padding:40px;font-family:monospace;color:#b42318;direction:ltr">Render error in “${p.id}”: ${esc(e.message)}</div>`; console.error(e); }
  const url = d === 'desktop' ? `<div class="dev-url"><span style="flex:none;max-width:none;background:none;padding:0;gap:0"><i></i><i></i><i></i></span><span>tobe.ir${esc(p.path || '/')}</span><span style="flex:none;max-width:none;background:none;width:54px"></span></div>` : '';
  return `<figure class="dev dev-${d}"><div class="dev-box" style="width:${ow * s}px;height:${oh * s}px"><div class="dev-scale" style="width:${ow}px;height:${oh}px;transform:scale(${s})"><div class="dev-body" style="width:${ow}px;height:${oh}px">${url}<div class="scr-host" style="width:${w}px;height:${h}px"><div class="scr ${V.mode === 'wf' ? 'wf' : ''}" data-frame="${d}" lang="fa" dir="rtl">${html}</div></div></div></div></div><figcaption><b>${n}</b>${w} × ${h}${V.dev === 'all' ? '' : ` · ${Math.round(s * 100)}%`}</figcaption></figure>`;
}
frame.scale = {};

function computeScale(devs) {
  const st = $('#vStage');
  const SW = st.clientWidth - 48, SH = st.clientHeight - 84;
  const size = d => { const { w, h } = dims(d); const pad = d === 'desktop' ? 0 : d === 'tablet' ? 16 : 12; return { w: w + pad * 2, h: h + pad * 2 + (d === 'desktop' ? 40 : 0) }; };
  if (V.zoom === '100') { devs.forEach(d => frame.scale[d] = 1); return; }
  if (devs.length === 1) { const z = size(devs[0]); frame.scale[devs[0]] = Math.max(.2, Math.min(1, SW / z.w, SH / z.h)); return; }
  const tw = devs.reduce((a, d) => a + size(d).w, 0);
  const mh = Math.max(...devs.map(d => size(d).h));
  const s = Math.max(.18, Math.min(1, (SW - 40 * (devs.length - 1) - 4) / tw, SH / mh));
  devs.forEach(d => frame.scale[d] = s);
}

function keepScroll() {
  const m = {};
  document.querySelectorAll('.scr [data-scroll]').forEach(el => { m[el.closest('.scr').dataset.frame + ':' + el.dataset.scroll] = el.scrollTop; });
  return m;
}
function restoreScroll(m) {
  document.querySelectorAll('.scr [data-scroll]').forEach(el => { const k = el.closest('.scr').dataset.frame + ':' + el.dataset.scroll; if (m[k]) el.scrollTop = m[k]; });
}

function render(keep) {
  const p = P[V.route] || P[ORDER[0]];
  if (p.role && p.role !== 'any' && p.role !== 'public') V.role = p.role;
  const st = $('#vStage');
  const sc = keep ? keepScroll() : null;
  document.title = 'tobe Redesign Prototype';
  $('#vTitle').textContent = p.en + (p.fa ? ' · ' : '');
  $('#vPath').textContent = (p.fa ? p.fa + '  ' : '') + (p.path || '');
  $('#vPrev').disabled = ORDER.indexOf(p.id) <= 0;
  $('#vNext').disabled = ORDER.indexOf(p.id) >= ORDER.length - 1;
  document.querySelectorAll('#vDev button').forEach(b => b.setAttribute('aria-pressed', String(b.dataset.dev === V.dev)));
  document.querySelectorAll('#vMode button').forEach(b => b.setAttribute('aria-pressed', String(b.dataset.mode === V.mode)));
  document.querySelectorAll('#vZoom button').forEach(b => b.setAttribute('aria-pressed', String(b.dataset.zoom === V.zoom)));
  $('#vRot').disabled = !(V.dev === 'tablet' || V.dev === 'all');
  $('#vRot').setAttribute('aria-pressed', String(V.orient === 'l'));
  $('#vNotes').setAttribute('aria-pressed', String(V.notes));
  st.classList.toggle('zoom100', V.zoom === '100');
  if (p.kind === 'doc') {
    st.innerHTML = `<div class="vdoc">${p.render()}</div>`;
  } else {
    const devs = V.dev === 'all' ? ['desktop', 'tablet', 'mobile'] : [V.dev];
    computeScale(devs);
    st.innerHTML = `<div class="vframes">${devs.map(d => frame(d, p)).join('')}</div>`;
  }
  if (keep) restoreScroll(sc); else st.scrollTop = 0;
  renderIndex();
  renderNotes(p);
}

function renderIndex() {
  const q = (($('#vIdxQ') || {}).value || '').trim().toLowerCase();
  const idx = $('#vIdx');
  const items = GROUPS.map(g => {
    const ids = ORDER.filter(id => P[id].g === g && (!q || (P[id].en + ' ' + (P[id].fa || '') + ' ' + (P[id].path || '')).toLowerCase().includes(q)));
    if (!ids.length) return '';
    return `<h3>${g}</h3>` + ids.map(id => { const p = P[id]; return `<a href="#${id}"${id === V.route ? ' aria-current="page"' : ''}><span class="en">${p.en}</span><span class="fa">${p.fa || ''}</span><span class="pa">${p.path || ''}</span></a>`; }).join('');
  }).join('');
  if (!$('#vIdxQ')) idx.innerHTML = `<input class="vsearch" id="vIdxQ" type="search" placeholder="Filter ${ORDER.length} screens…" aria-label="Filter screens"><div id="vIdxL"></div>`;
  $('#vIdxL').innerHTML = items || '<p style="color:var(--v-muted);padding:8px">No match.</p>';
}

function renderNotes(p) {
  const el = $('#vNotesPane');
  el.hidden = !V.notes;
  if (!V.notes) return;
  const n = p.n || {};
  el.innerHTML = `<h2>${p.en}</h2><p class="fa">${p.fa || ''}</p>
    ${n.goal ? `<h4>Job of this page</h4><p>${n.goal}</p>` : ''}
    ${n.pts ? `<h4>Layout &amp; UX decisions</h4><ul>${n.pts.map(x => `<li>${x}</li>`).join('')}</ul>` : ''}
    ${n.add ? `<h4>New vs current build</h4><ul class="new">${n.add.map(x => `<li>${x}</li>`).join('')}</ul>` : ''}
    <div class="vtip">Click links and buttons inside the screen to move through the flow. <b>Wireframe</b> shows the same layout in greyscale with yellow annotation tags. <b>All 3</b> compares the breakpoints side by side; <b>Rotate</b> flips the tablet to landscape.</div>`;
}

function setRoute(id) { if (!P[id]) return; V.route = id; V.ui = {}; render(false); }

function boot() {
  V.dev = store.get('dev') || 'desktop';
  V.mode = store.get('mode') || 'proto';
  V.zoom = store.get('zoom') || 'fit';
  V.orient = store.get('orient') || 'p';
  V.notes = store.get('notes') === '1';
  const h = location.hash.slice(1);
  V.route = P[h] ? h : ORDER[0];
  window.addEventListener('hashchange', () => { const id = location.hash.slice(1); if (P[id] && id !== V.route) setRoute(id); $('#vIdx').classList.remove('open'); });
  $('#vDev').addEventListener('click', e => { const b = e.target.closest('button'); if (!b) return; V.dev = b.dataset.dev; store.set('dev', V.dev); render(true); });
  $('#vMode').addEventListener('click', e => { const b = e.target.closest('button'); if (!b) return; V.mode = b.dataset.mode; store.set('mode', V.mode); render(true); });
  $('#vZoom').addEventListener('click', e => { const b = e.target.closest('button'); if (!b) return; V.zoom = b.dataset.zoom; store.set('zoom', V.zoom); render(true); });
  $('#vRot').addEventListener('click', () => { V.orient = V.orient === 'l' ? 'p' : 'l'; store.set('orient', V.orient); render(true); });
  $('#vNotes').addEventListener('click', () => { V.notes = !V.notes; store.set('notes', V.notes ? '1' : '0'); renderNotes(P[V.route]); $('#vNotes').setAttribute('aria-pressed', String(V.notes)); });
  $('#vPrev').addEventListener('click', () => { const i = ORDER.indexOf(V.route); if (i > 0) location.hash = ORDER[i - 1]; });
  $('#vNext').addEventListener('click', () => { const i = ORDER.indexOf(V.route); if (i < ORDER.length - 1) location.hash = ORDER[i + 1]; });
  $('#vMenu').addEventListener('click', () => $('#vIdx').classList.toggle('open'));
  $('#vIdx').addEventListener('input', e => { if (e.target.id === 'vIdxQ') renderIndex(); });
  const stage = $('#vStage');
  stage.addEventListener('click', e => {
    const t = e.target.closest('[data-set]');
    if (t && stage.contains(t)) {
      e.preventDefault();
      t.dataset.set.split(';').forEach(pair => { const i = pair.indexOf('='); const k = pair.slice(0, i), v = pair.slice(i + 1); if (v.startsWith('!')) V.ui[k] = ui(k, v.slice(1)) === '1' ? '0' : '1'; else V.ui[k] = v; });
      render(true);
      return;
    }
    const a = e.target.closest('a:not([href])');
    if (a && stage.contains(a)) e.preventDefault();
  });
  stage.addEventListener('submit', e => e.preventDefault());
  let rt; window.addEventListener('resize', () => { clearTimeout(rt); rt = setTimeout(() => render(true), 120); });
  render(false);
}
